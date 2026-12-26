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
/// Ícone da bandeja + menu + interceptação global de Print Screen e Win+Shift+S.
/// </summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly NotifyIcon _tray;
    private readonly HotkeyHook _hook;
    private readonly System.Windows.Forms.Timer _updateTimer;
    private readonly System.Windows.Forms.Control _marshal = new();
    private bool _updateRunning;

    public TrayApp()
    {
        _marshal.CreateControl();
        _tray = new NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "CapturaJá",
            Visible = true
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Capturar tela", null, (_, _) => ShowOptions());
        menu.Items.Add("Gravar tela", null, (_, _) => StartRecording());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Abrir capturas", null, (_, _) => OpenFolder(Program.PicturesDir));
        menu.Items.Add("Abrir log", null, (_, _) => OpenLog());
        menu.Items.Add("Verificar atualização", null, (_, _) => CheckUpdate(true));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => Exit());
        _tray.ContextMenuStrip = menu;
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                CheckUpdate(false);
                ShowOptions();
            }
        };

        _hook = new HotkeyHook(_marshal, OnCaptureHotkey);
        _hook.Install();

        _updateTimer = new System.Windows.Forms.Timer { Interval = 15 * 60 * 1000 };
        _updateTimer.Tick += (_, _) => CheckUpdate(false);
        _updateTimer.Start();

        // Primeira verificação de atualização pouco depois de abrir.
        var start = new System.Windows.Forms.Timer { Interval = 8000 };
        start.Tick += (_, _) => { start.Stop(); start.Dispose(); CheckUpdate(false); };
        start.Start();

        Program.Log("CapturaJá " + Program.AppVersion + " iniciado.");
    }

    public void ShowOptions()
    {
        try
        {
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
            Program.Log("Erro ao abrir opções: " + ex);
            MessageBox.Show("Erro ao abrir as opções:\n" + ex.Message, Program.AppName);
        }
    }

    public void StartRecording()
    {
        try
        {
            using var f = new RecordingForm();
            f.ShowDialog();
        }
        catch (Exception ex)
        {
            Program.Log("Erro ao abrir gravação: " + ex);
            MessageBox.Show("Erro ao abrir a gravação:\n" + ex.Message, Program.AppName);
        }
    }

    private void OnCaptureHotkey()
    {
        try { ShowOptions(); }
        catch (Exception ex) { Program.Log("Erro no atalho de captura: " + ex); }
    }

    internal void CheckUpdate(bool manual)
    {
        if (_updateRunning) return;
        _updateRunning = true;
        Task.Run(async () =>
        {
            try
            {
                var info = await UpdateService.CheckAsync();
                if (info == null)
                {
                    if (manual)
                        Notify("CapturaJá está atualizado (" + Program.AppVersion + ").");
                    return;
                }
                ShowOnUi(() =>
                {
                    using var f = new BlockUpdateForm(info);
                    f.ShowDialog();
                });
            }
            catch (Exception ex)
            {
                Program.Log("Falha ao verificar atualização: " + ex.Message);
            }
            finally
            {
                _updateRunning = false;
            }
        });
    }

    private void ShowOnUi(Action action)
    {
        if (_marshal.InvokeRequired) _marshal.BeginInvoke(action);
        else action();
    }

    private void Notify(string text)
    {
        try { _tray.ShowBalloonTip(2500, Program.AppName, text, ToolTipIcon.Info); }
        catch { }
    }

    private void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
        }
        catch (Exception ex) { Program.Log("Erro ao abrir pasta: " + ex.Message); }
    }

    private void OpenLog()
    {
        try
        {
            if (!File.Exists(Program.LogPath)) File.WriteAllText(Program.LogPath, "");
            Process.Start(new ProcessStartInfo(Program.LogPath) { UseShellExecute = true });
        }
        catch (Exception ex) { Program.Log("Erro ao abrir log: " + ex.Message); }
    }

    private void Exit()
    {
        try
        {
            _updateTimer?.Stop();
            _hook?.Dispose();
            _tray.Visible = false;
            _tray.Dispose();
        }
        finally
        {
            Application.Exit();
        }
    }

    private static Icon LoadIcon()
    {
        // 1) arquivo app.ico ao lado do exe (instalador copia)
        try
        {
            var local = Path.Combine(AppContext.BaseDirectory, "app.ico");
            if (File.Exists(local)) return new Icon(local);
        }
        catch { }
        // 2) recurso embutido
        try
        {
            using var s = typeof(Program).Assembly.GetManifestResourceStream("CapturaJa.app.ico");
            if (s != null) return new Icon(s);
        }
        catch { }
        return SystemIcons.Application;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _updateTimer?.Dispose();
            _hook?.Dispose();
            _marshal?.Dispose();
            _tray?.Dispose();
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
            Program.Log("Falha ao instalar hook de teclado: " + Marshal.GetLastWin32Error());
        else
            Program.Log("Hook de teclado instalado (PrintScreen e Win+Shift+S).");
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
                Program.Log("Erro no hook de teclado: " + ex.Message);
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
            catch (Exception ex) { Program.Log("Erro ao disparar captura: " + ex); }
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
