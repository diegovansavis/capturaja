using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>
/// Ícone da bandeja + menu + interceptação global de Print Screen e Win+Shift+S
/// + atualização reconhecida sozinha: checagem leve a cada 30 segundos direto
/// no manifesto da release, aviso na bandeja e item Atualizar agora no menu,
/// sem interromper captura/gravação em andamento e sem botão "Depois".
/// </summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly NotifyIcon _tray;
    private readonly HotkeyHook _hook;
    private readonly System.Windows.Forms.Timer _updateTimer;
    private readonly System.Windows.Forms.Timer _pendingTimer;
    private readonly System.Windows.Forms.Timer _startTimer;
    private readonly System.Windows.Forms.Control _marshal = new();
    private readonly ToolStripMenuItem _updateItem;
    private readonly ToolStripMenuItem _stopItem;
    private readonly ToolStripSeparator _stopSep;
    private readonly ToolStripMenuItem _captureItem;
    private readonly ToolStripMenuItem _recordItem;
    private readonly ToolStripMenuItem _exitItem;
    private RecordingForm? _activeRecording;
    private bool _updateRunning;
    private bool _updateDialogOpen;
    private UpdateInfo? _pendingUpdate;
    private string? _notifiedTag;
    private string? _lastGitHubLog;
    private bool _updateFailedNoticePending;
    private bool _suppressNextPendingNotify;

    internal static TrayApp? Current { get; private set; }

    public TrayApp(bool updateFailed = false)
    {
        Current = this;
        _updateFailedNoticePending = updateFailed;
        // Não repetir o balão de atualização logo depois do aviso de falha.
        _suppressNextPendingNotify = updateFailed;
        if (updateFailed)
            Program.LogError("Atualização não conseguiu substituir os arquivos após 10 tentativas; "
                + "versão anterior reaberta e arquivos baixados preservados.");
        // Força a criação do handle deste controle na thread da UI,
        // para o BeginInvoke funcionar quando o Task.Run terminar.
        _ = _marshal.Handle;
        _tray = new NotifyIcon
        {
            Icon = Program.AppIcon,
            Text = "CapturaJá",
            Visible = true
        };
        _tray.BalloonTipClicked += (_, _) => OpenUpdateDialog();

        var menu = new ContextMenuStrip();
        _updateItem = new ToolStripMenuItem("Atualizar agora", null, (_, _) => OpenUpdateDialog())
        {
            Visible = false
        };
        menu.Items.Add(_updateItem);
        _stopItem = new ToolStripMenuItem("Parar gravação", null, (_, _) => _activeRecording?.RequestStopFromExternal());
        _stopItem.Visible = false;
        menu.Items.Add(_stopItem);
        _stopSep = new ToolStripSeparator { Visible = false };
        menu.Items.Add(_stopSep);
        _captureItem = new ToolStripMenuItem("Capturar tela", null, (_, _) => ShowOptions());
        _recordItem = new ToolStripMenuItem("Gravar tela", null, (_, _) => StartRecording());
        menu.Items.Add(_captureItem);
        menu.Items.Add(_recordItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Abrir capturas", null, (_, _) => OpenFolder(Program.PicturesDir));
        menu.Items.Add("Abrir log", null, (_, _) => OpenLog());
        menu.Items.Add("Copiar log", null, (_, _) => CopyLog());
        menu.Items.Add("Verificar atualização", null, (_, _) => CheckUpdate(true));
        menu.Items.Add(new ToolStripSeparator());
        _exitItem = new ToolStripMenuItem("Sair", null, (_, _) => Exit());
        menu.Items.Add(_exitItem);
        _tray.ContextMenuStrip = menu;
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                // Durante a gravação o clique esquerdo não abre janela nenhuma em cima da tela.
                if (_activeRecording != null)
                {
                    _activeRecording.ShowStopControlAgain();
                    return;
                }
                CheckUpdate(false);
                ShowOptions();
            }
        };

        _hook = new HotkeyHook(_marshal, OnCaptureHotkey);
        _hook.Install();

        // Checagem frequente e leve: o manifesto tem poucos KB e não usa a API
        // do GitHub, então 30 segundos reconhece a versão nova quase na hora
        // sem pesar nem estourar limite de requisições.
        _updateTimer = new System.Windows.Forms.Timer { Interval = 30 * 1000 };
        _updateTimer.Tick += (_, _) => CheckUpdate(false);
        _updateTimer.Start();

        // Aviso de atualização pendente espera a captura/gravação terminar.
        _pendingTimer = new System.Windows.Forms.Timer { Interval = 3000 };
        _pendingTimer.Tick += (_, _) => NotifyPendingIfFree();
        _pendingTimer.Start();

        // Primeira verificação logo depois de abrir.
        // Fica em campo: se fosse variável local, o GC podia coletar o timer antes do primeiro tick.
        _startTimer = new System.Windows.Forms.Timer { Interval = 2000 };
        _startTimer.Tick += (_, _) =>
        {
            _startTimer.Stop();
            if (_updateFailedNoticePending)
            {
                _updateFailedNoticePending = false;
                Notify("Não consegui concluir a atualização. A versão anterior foi reaberta "
                    + "— tente de novo pelo menu da bandeja.", 8000);
            }
            CheckUpdate(false);
        };
        _startTimer.Start();
    }

    private static T? FindOpenForm<T>() where T : Form
    {
        foreach (Form open in Application.OpenForms)
            if (open is T found) return found;
        return null;
    }

    public void ShowOptions()
    {
        try
        {
            // Durante gravação ou atualização, nada abre por cima da tela.
            if (_activeRecording != null)
            {
                _activeRecording.ShowStopControlAgain();
                return;
            }
            if (_updateDialogOpen)
            {
                FindOpenForm<BlockUpdateForm>()?.Activate();
                return;
            }
            var recordingForm = FindOpenForm<RecordingForm>();
            if (recordingForm != null)
            {
                if (recordingForm.Visible) recordingForm.Activate();
                else Notify("Gravação em andamento.");
                return;
            }
            // Versão nova esperando: atualizar vem antes de capturar (sem Depois).
            if (_pendingUpdate != null)
            {
                OpenUpdateDialog();
                return;
            }
            // Se já tem opções aberta (Print Screen apertado de novo), só traz pra frente.
            foreach (Form open in Application.OpenForms)
                if (open is OptionsForm existing)
                {
                    existing.Activate();
                    return;
                }
            using var form = new OptionsForm();
            form.ShowDialog();
        }
        catch (Exception ex)
        {
            Program.LogError("Erro ao abrir opções", ex);
            MessageBox.Show("Erro ao abrir as opções:\n" + ex.Message, Program.AppName);
        }
    }

    public void StartRecording()
    {
        try
        {
            // Uma gravação por vez: ativa ou com a janela de gravação aberta, só traz pra frente.
            if (_activeRecording != null)
            {
                _activeRecording.ShowStopControlAgain();
                return;
            }
            var recordingForm = FindOpenForm<RecordingForm>();
            if (recordingForm != null)
            {
                if (recordingForm.Visible) recordingForm.Activate();
                else Notify("Gravação em andamento.");
                return;
            }
            if (_updateDialogOpen)
            {
                FindOpenForm<BlockUpdateForm>()?.Activate();
                return;
            }
            if (_pendingUpdate != null)
            {
                OpenUpdateDialog();
                return;
            }
            using var f = new RecordingForm();
            f.ShowDialog();
        }
        catch (Exception ex)
        {
            Program.LogError("Erro ao abrir gravação", ex);
            MessageBox.Show("Erro ao abrir a gravação:\n" + ex.Message, Program.AppName);
        }
    }

    private void OnCaptureHotkey()
    {
        try { ShowOptions(); }
        catch (Exception ex) { Program.LogError("Erro no atalho de captura", ex); }
    }

    internal void CheckUpdate(bool manual)
    {
        // Já sabe que tem versão nova: verificar na mão abre direto a atualização.
        if (manual && _pendingUpdate != null)
        {
            OpenUpdateDialog();
            return;
        }
        if (_updateRunning || _updateDialogOpen) return;
        _updateRunning = true;
        Task.Run(async () =>
        {
            try
            {
                var result = await UpdateService.CheckAsync();
                if (result.Status == UpdateCheckStatus.UpToDate)
                {
                    _lastGitHubLog = null;
                    ShowOnUi(() =>
                    {
                        _pendingUpdate = null;
                        _notifiedTag = null;
                        _suppressNextPendingNotify = false;
                        _updateItem.Visible = false;
                    });
                    if (manual)
                        Notify("CapturaJá está atualizado (" + Program.AppVersion + ").");
                    return;
                }
                if (result.Status == UpdateCheckStatus.Offline)
                {
                    // Sem internet: segue funcionando e tenta de novo sozinho em 30s.
                    if (manual)
                        Notify("Sem internet para verificar atualização. Vou tentar de novo sozinho.");
                    return;
                }
                if (result.Status == UpdateCheckStatus.GitHubError)
                {
                    // Log só de erro de verdade, uma vez por erro: resposta
                    // esperada do GitHub (403/404/429) e repetição não entram.
                    string detail = result.Detail ?? "";
                    bool expected = detail.Contains(" 403") || detail.Contains(" 404") || detail.Contains(" 429");
                    if (!expected && detail != _lastGitHubLog)
                    {
                        _lastGitHubLog = detail;
                        Program.LogError("GitHub recusou a verificação de atualização: " + detail);
                    }
                    if (manual)
                        Notify("Não consegui verificar atualização no GitHub agora. Vou tentar de novo sozinho.");
                    return;
                }
                var info = result.Info;
                if (info == null) return;
                _lastGitHubLog = null;
                ShowOnUi(() =>
                {
                    bool isNewTag = _pendingUpdate?.Tag != info.Tag;
                    _pendingUpdate = info;
                    _updateItem.Text = "Atualizar agora (versão "
                        + $"{info.Version.Major}.{info.Version.Minor}.{info.Version.Build})";
                    _updateItem.Visible = true;
                    if (manual)
                        OpenUpdateDialog();
                    else if (isNewTag)
                        NotifyPendingIfFree();
                });
            }
            catch (Exception ex)
            {
                Program.LogError("Falha ao verificar atualização", ex);
            }
            finally
            {
                _updateRunning = false;
            }
        });
    }

    /// <summary>
    /// Avisa na bandeja uma vez por versão, só quando não tem captura nem
    /// gravação em andamento. O item Atualizar agora fica no menu até atualizar.
    /// </summary>
    private void NotifyPendingIfFree()
    {
        if (_pendingUpdate == null || _updateDialogOpen) return;
        if (_notifiedTag == _pendingUpdate.Tag) return;
        if (_activeRecording != null) return;
        foreach (Form open in Application.OpenForms)
        {
            if (open.Visible && open is not BlockUpdateForm) return;
        }
        if (_suppressNextPendingNotify)
        {
            // Já avisou que a atualização falhou: não balonar de novo (sem loop).
            _suppressNextPendingNotify = false;
            _notifiedTag = _pendingUpdate.Tag;
            return;
        }
        _notifiedTag = _pendingUpdate.Tag;
        var v = _pendingUpdate.Version;
        Notify($"Versão {v.Major}.{v.Minor}.{v.Build} disponível. Clique aqui para atualizar.", 8000);
    }

    /// <summary>
    /// Abre a tela de atualização (notas numeradas + Atualizar agora), sem
    /// interromper seleção de área/janela nem gravação em andamento.
    /// </summary>
    private void OpenUpdateDialog()
    {
        if (_updateDialogOpen || _pendingUpdate == null) return;
        if (_activeRecording != null)
        {
            Notify("Atualização esperando a gravação terminar.");
            return;
        }
        foreach (Form open in Application.OpenForms)
        {
            if (open.Visible && (open is SelectionOverlay || open is RecordingForm))
            {
                Notify("Atualização esperando a captura terminar.");
                return;
            }
        }
        var info = _pendingUpdate;
        _updateDialogOpen = true;
        try
        {
            using var f = new BlockUpdateForm(info);
            f.ShowDialog();
        }
        catch (Exception ex)
        {
            Program.LogError("Falha ao abrir atualização", ex);
        }
        finally
        {
            _updateDialogOpen = false;
        }
    }

    private void ShowOnUi(Action action)
    {
        if (_marshal.InvokeRequired) _marshal.BeginInvoke(action);
        else action();
    }

    internal void BeginRecordingSession(RecordingForm form)
    {
        _activeRecording = form;
        _stopItem.Enabled = true;
        _stopItem.Visible = true;
        _stopSep.Visible = true;
        _captureItem.Enabled = false;
        _recordItem.Enabled = false;
        _exitItem.Enabled = false;
    }

    internal void BeginStopping()
    {
        _stopItem.Enabled = false;
    }

    internal void UpdateRecordingClock(TimeSpan elapsed)
    {
        string t = elapsed.TotalHours >= 1
            ? elapsed.ToString(@"hh\:mm\:ss")
            : elapsed.ToString(@"mm\:ss");
        try { _tray.Text = "CapturaJá — gravando " + t; } catch { }
    }

    internal void EndRecordingSession()
    {
        _activeRecording = null;
        _stopItem.Visible = false;
        _stopSep.Visible = false;
        _stopItem.Enabled = true;
        _captureItem.Enabled = true;
        _recordItem.Enabled = true;
        _exitItem.Enabled = true;
        try { _tray.Text = "CapturaJá"; } catch { }
        NotifyPendingIfFree();
    }

    internal void Notify(string text, int timeoutMs = 2500)
    {
        try { _tray.ShowBalloonTip(timeoutMs, Program.AppName, text, ToolTipIcon.Info); }
        catch { }
    }

    private void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
        }
        catch (Exception ex) { Program.LogError("Erro ao abrir pasta", ex); }
    }

    private void OpenLog()
    {
        try
        {
            if (File.Exists(Program.LogPath))
            {
                // Log antigo pode ter caminho pessoal: mascara no arquivo antes de abrir.
                string raw = File.ReadAllText(Program.LogPath);
                string masked = Program.MaskSensitivePaths(raw);
                if (masked != raw) File.WriteAllText(Program.LogPath, masked);
            }
            else
            {
                File.WriteAllText(Program.LogPath, Program.ReadLog() + Environment.NewLine);
            }
            Process.Start(new ProcessStartInfo(Program.LogPath) { UseShellExecute = true });
        }
        catch (Exception ex) { Program.LogError("Erro ao abrir log", ex); }
    }

    private void CopyLog()
    {
        try
        {
            Clipboard.SetText(Program.ReadLog());
            Notify("Log de erros copiado. Cole onde precisar.");
        }
        catch (Exception ex) { Program.LogError("Erro ao copiar log", ex); }
    }

    private void Exit()
    {
        if (_activeRecording != null) return; // não perde gravação em andamento
        try
        {
            _updateTimer?.Stop();
            _pendingTimer?.Stop();
            _startTimer?.Stop();
            _hook?.Dispose();
            _tray.Visible = false;
            _tray.Dispose();
        }
        finally
        {
            Application.Exit();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _updateTimer?.Dispose();
            _pendingTimer?.Dispose();
            _startTimer?.Dispose();
            _hook?.Dispose();
            _marshal?.Dispose();
            _tray?.Dispose();
            if (Current == this) Current = null;
        }
        base.Dispose(disposing);
    }
}

/// <summary>
/// Hook de teclado de baixo nível que substitui Print Screen e Win+Shift+S.
/// Roda na thread da UI (message loop do WinForms) — por isso a bandeja é o dono.
/// </summary>
internal sealed class HotkeyHook : IDisposable
{
    private readonly ISynchronizeInvoke _ui;
    private readonly Action _onCapture;
    private Native.LowLevelKeyboardProc? _proc;
    private IntPtr _hook = IntPtr.Zero;
    private bool _sEaten;      // 'S' do Win+Shift+S já engolido: engole o keyup também
    private bool _psEaten;

    public HotkeyHook(ISynchronizeInvoke ui, Action onCapture)
    {
        _ui = ui;
        _onCapture = onCapture;
    }

    public void Install()
    {
        _proc = Callback;
        _hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _proc, IntPtr.Zero, 0);
        if (_hook == IntPtr.Zero)
            Program.LogError("Falha ao instalar hook de teclado: " + Marshal.GetLastWin32Error());
    }

    private IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                int msg = wParam.ToInt32();
                bool down = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
                bool up = msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP;
                if (down || up)
                {
                    var kb = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
                    uint vk = kb.vkCode;

                    // Aceita teclas injetadas (SendInput/automação) — útil para teste e controle remoto.

                    if (vk == Native.VK_SNAPSHOT)
                    {
                        // Print Screen: engole a tecla inteira (down e repetição e up).
                        if (down && !_psEaten)
                        {
                            _psEaten = true;
                            Fire();
                        }
                        else if (up)
                        {
                            _psEaten = false;
                        }
                        return new IntPtr(1);
                    }

                    if (vk == Native.VK_S)
                    {
                        bool win = Native.IsKeyDown((int)Native.VK_LWIN) || Native.IsKeyDown((int)Native.VK_RWIN);
                        bool shift = Native.IsKeyDown((int)Native.VK_SHIFT);
                        bool ctrlOrAlt = Native.IsKeyDown((int)Native.VK_CONTROL) || Native.IsKeyDown((int)Native.VK_MENU);
                        if (down && win && shift && !ctrlOrAlt && !_sEaten)
                        {
                            _sEaten = true;
                            Fire();
                            return new IntPtr(1);
                        }
                        if (up && _sEaten)
                        {
                            _sEaten = false;
                            return new IntPtr(1);
                        }
                    }
                    else if (up)
                    {
                        // Se soltar Win/Shift antes do S, o combo não aconteceu: limpa flag.
                        if (_sEaten && !Native.IsKeyDown((int)Native.VK_S)) _sEaten = false;
                    }
                }
            }
            catch (Exception ex)
            {
                Program.LogError("Erro no hook de teclado", ex);
            }
        }
        return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private void Fire()
    {
        // O callback roda dentro do GetMessage da thread da UI; BeginInvoke evita reentrar no hook.
        _ui.BeginInvoke((Action)(() =>
        {
            try { _onCapture(); }
            catch (Exception ex) { Program.LogError("Erro ao disparar captura", ex); }
        }), null);
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            Native.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }
}
