using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>
/// Gravação de tela via ffmpeg (gdigrab → filtro de escala → H.264/mp4).
/// Escolhe monitor, resolução, quadros por segundo e qualidade, grava até
/// apertar Parar e mostra o cartão de concluído.
/// </summary>
internal sealed class RecordingForm : CardForm
{
    private const int MarginX = 24;
    private const int ContentW = 456;
    private const string QualityLeve = "leve";
    private const string QualityEquilibrada = "equilibrada";
    private const string QualityAlta = "alta";

    private readonly ComboBox _monitors = new();
    private readonly Button _startBtn;
    private readonly Button _stopBtn;
    private readonly Label _info;
    private readonly Label _estimate;
    private readonly List<RoundButton> _resButtons = new();
    private readonly List<RoundButton> _fpsButtons = new();
    private readonly List<RoundButton> _qualityButtons = new();

    private int _resolution = 720;
    private int _fps = 30;
    private string _quality = QualityEquilibrada;

    private Process? _ffmpeg;
    private StreamWriter? _stdin;
    private string? _outPath;
    private int? _ffmpegExitCode;
    private bool _recording;
    private bool _stopping;
    private bool _starting;
    private RecordingControlForm? _control;
    private readonly System.Windows.Forms.Timer _clock = new() { Interval = 1000 };
    private readonly System.Windows.Forms.Timer _statusReset = new() { Interval = 4000 };
    private DateTime _started;

    public RecordingForm()
    {
        LoadSettings();

        Text = "Gravar tela - " + Program.AppName;
        Icon = Program.AppIcon;
        CornerRadius = 22;
        ClientSize = new Size(504, 506);

        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);

        UiTheme.AddCardHeader(this, "Gravar tela", "Vídeo MP4 (H.264) salvo em Vídeos\\CapturaJa", Close);

        // O status fica acima do monitor para a lista aberta do monitor nunca tampar este texto.
        _info = new Label
        {
            Text = "Pronto para gravar.",
            Font = new Font("Segoe UI", 10f),
            ForeColor = UiTheme.TextDim,
            AutoSize = false,
            Location = new Point(MarginX, 72),
            Size = new Size(ContentW, 44),
            BackColor = Color.Transparent
        };
        Controls.Add(_info);

        AddCaption("Monitor", 120);
        int i = 0;
        foreach (var s in Screen.AllScreens)
        {
            bool primary = s.Primary;
            _monitors.Items.Add($"Monitor {++i} ({s.Bounds.Width}×{s.Bounds.Height}){(primary ? " — principal" : "")}");
            if (primary) _monitors.SelectedIndex = _monitors.Items.Count - 1;
        }
        if (_monitors.SelectedIndex < 0 && _monitors.Items.Count > 0) _monitors.SelectedIndex = 0;

        _monitors.Location = new Point(MarginX, 138);
        _monitors.Size = new Size(ContentW, 32);
        _monitors.Font = new Font("Segoe UI", 10f);
        _monitors.DropDownStyle = ComboBoxStyle.DropDownList;
        _monitors.DrawMode = DrawMode.OwnerDrawFixed;
        _monitors.ItemHeight = 24;
        _monitors.IntegralHeight = false;
        _monitors.DropDownHeight = Math.Min(220, Math.Max(_monitors.ItemHeight, _monitors.Items.Count * _monitors.ItemHeight + 6));
        _monitors.BackColor = Color.FromArgb(34, 42, 62);
        _monitors.ForeColor = Color.White;
        _monitors.FlatStyle = FlatStyle.Flat;
        _monitors.DrawItem += (_, e) =>
        {
            bool edit = (e.State & DrawItemState.ComboBoxEdit) != 0;
            bool selected = !edit && (e.State & DrawItemState.Selected) != 0;
            using var b = new SolidBrush(selected ? UiTheme.Mix(UiTheme.BtnBg, UiTheme.Gold, 0.28f) : Color.FromArgb(34, 42, 62));
            e.Graphics.FillRectangle(b, e.Bounds);
            if (e.Index >= 0)
            {
                TextRenderer.DrawText(e.Graphics, _monitors.Items[e.Index]?.ToString() ?? "",
                    _monitors.Font, new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height),
                    Color.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        };
        Controls.Add(_monitors);

        AddCaption("Resolução", 184);
        int resW = (ContentW - 12) / 2;
        AddOption(_resButtons, "720p · recomendado", new Rectangle(MarginX, 202, resW, 38),
            () => SetResolution(720), _resolution == 720);
        AddOption(_resButtons, "1080p", new Rectangle(MarginX + resW + 12, 202, resW, 38),
            () => SetResolution(1080), _resolution == 1080);

        AddCaption("Quadros por segundo", 254);
        AddOption(_fpsButtons, "30 fps", new Rectangle(MarginX, 272, resW, 38),
            () => SetFps(30), _fps == 30);
        AddOption(_fpsButtons, "60 fps", new Rectangle(MarginX + resW + 12, 272, resW, 38),
            () => SetFps(60), _fps == 60);

        AddCaption("Qualidade", 324);
        int qGap = 11;
        int qW = (ContentW - qGap * 2) / 3;
        AddOption(_qualityButtons, "Leve", new Rectangle(MarginX, 342, qW, 38),
            () => SetQuality(QualityLeve), _quality == QualityLeve);
        AddOption(_qualityButtons, "Equilibrada", new Rectangle(MarginX + qW + qGap, 342, qW, 38),
            () => SetQuality(QualityEquilibrada), _quality == QualityEquilibrada);
        AddOption(_qualityButtons, "Alta", new Rectangle(MarginX + (qW + qGap) * 2, 342, qW, 38),
            () => SetQuality(QualityAlta), _quality == QualityAlta);

        _estimate = new Label
        {
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = UiTheme.TextDim,
            AutoSize = false,
            Location = new Point(MarginX, 394),
            Size = new Size(ContentW, 24),
            BackColor = Color.Transparent
        };
        Controls.Add(_estimate);
        UpdateEstimate();

        int btnW = (ContentW - 12) / 2;
        _startBtn = UiTheme.PillButton("Começar gravação", PillIcon.Record, new Rectangle(MarginX, 428, btnW, 54),
            UiTheme.Gold, Color.FromArgb(16, 16, 16), centerContent: true);
        _startBtn.Click += async (_, _) => await StartAsync();
        Controls.Add(_startBtn);

        _stopBtn = UiTheme.PillButton("Parar", PillIcon.Stop, new Rectangle(MarginX + btnW + 12, 428, btnW, 54),
            UiTheme.Red, Color.White, centerContent: true);
        _stopBtn.Enabled = false;
        _stopBtn.Click += (_, _) => RequestStop();
        Controls.Add(_stopBtn);

        _clock.Tick += (_, _) =>
        {
            if (_recording) UpdateRecordingStatus();
        };

        _statusReset.Tick += (_, _) =>
        {
            _statusReset.Stop();
            if (_recording || _stopping || _starting) return;
            _info.Font = new Font("Segoe UI", 10f);
            _info.ForeColor = UiTheme.TextDim;
            _info.Text = "Pronto para gravar.";
        };

        FormClosing += (_, e) =>
        {
            // Durante a gravação a janela fica minimizada e fechar não pode parar nem perder o vídeo.
            // Só para quem clica de propósito em Parar (controle pequeno ou menu da bandeja).
            if (_recording || _stopping || _starting) e.Cancel = true;
        };
    }

    private void AddCaption(string text, int y)
    {
        Controls.Add(new Label
        {
            Text = text,
            Font = new Font("Segoe UI", 9f),
            ForeColor = UiTheme.TextDim,
            AutoSize = false,
            Location = new Point(MarginX, y),
            Size = new Size(ContentW, 16),
            BackColor = Color.Transparent
        });
    }

    private void AddOption(List<RoundButton> group, string text, Rectangle bounds, Action onClick, bool selected)
    {
        var b = UiTheme.PillButton(text, PillIcon.None, bounds, UiTheme.BtnBg, Color.White,
            centerContent: true, fontSize: 10.5f);
        StyleOption(b, selected);
        b.Click += (_, _) => onClick();
        group.Add(b);
        Controls.Add(b);
    }

    private static void StyleOption(RoundButton b, bool selected)
    {
        b.BackColor = selected ? UiTheme.Gold : UiTheme.BtnBg;
        b.ForeColor = selected ? Color.FromArgb(16, 16, 16) : Color.White;
        b.Invalidate();
    }

    private void SetResolution(int value)
    {
        _resolution = value;
        for (int i = 0; i < _resButtons.Count; i++)
            StyleOption(_resButtons[i], (i == 0 ? 720 : 1080) == _resolution);
        UpdateEstimate();
        SaveSettings();
    }

    private void SetFps(int value)
    {
        _fps = value;
        for (int i = 0; i < _fpsButtons.Count; i++)
            StyleOption(_fpsButtons[i], (i == 0 ? 30 : 60) == _fps);
        UpdateEstimate();
        SaveSettings();
    }

    private void SetQuality(string value)
    {
        _quality = value;
        string[] values = { QualityLeve, QualityEquilibrada, QualityAlta };
        for (int i = 0; i < _qualityButtons.Count; i++)
            StyleOption(_qualityButtons[i], values[i] == _quality);
        UpdateEstimate();
        SaveSettings();
    }

    private void UpdateEstimate()
    {
        // Estimativa aproximada para conteúdo de tela: Mbps médios a partir de 720p/30/Equilibrada.
        double mbps = 2.5;
        if (_fps == 60) mbps *= 1.65;
        if (_resolution == 1080) mbps *= 2.2;
        if (_quality == QualityLeve) mbps *= 0.55;
        else if (_quality == QualityAlta) mbps *= 1.9;
        double perMinute = mbps * 60 / 8;
        int shown = perMinute >= 100
            ? (int)(Math.Round(perMinute / 5.0) * 5)
            : (int)Math.Round(perMinute);
        _estimate.Text = "Tamanho estimado: ≈ " + shown + " MB por minuto";
    }

    private static string SettingsPath => Path.Combine(Program.DataDir, "recording-settings.ini");

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return;
            foreach (var raw in File.ReadAllLines(SettingsPath))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                string key = raw[..eq].Trim().ToLowerInvariant();
                string val = raw[(eq + 1)..].Trim();
                if (key == "resolution" && int.TryParse(val, out int r) && (r == 720 || r == 1080))
                    _resolution = r;
                else if (key == "fps" && int.TryParse(val, out int f) && (f == 30 || f == 60))
                    _fps = f;
                else if (key == "quality" && (val == QualityLeve || val == QualityEquilibrada || val == QualityAlta))
                    _quality = val;
            }
        }
        catch (Exception ex)
        {
            Program.LogError("Falha ao ler preferências de gravação", ex);
        }
    }

    private void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(Program.DataDir);
            File.WriteAllText(SettingsPath,
                "resolution=" + _resolution + Environment.NewLine +
                "fps=" + _fps + Environment.NewLine +
                "quality=" + _quality + Environment.NewLine);
        }
        catch (Exception ex)
        {
            Program.LogError("Falha ao salvar preferências de gravação", ex);
        }
    }

    private Screen SelectedScreen()
    {
        var all = Screen.AllScreens;
        var idx = Math.Clamp(_monitors.SelectedIndex, 0, all.Length - 1);
        return all[idx];
    }

    private void UpdateRecordingStatus()
    {
        var elapsed = DateTime.Now - _started;
        _control?.SetElapsed(elapsed);
        TrayApp.Current?.UpdateRecordingClock(elapsed);
        _info.Text = "● Gravando... " + elapsed.ToString(@"mm\:ss") +
            "\nO vídeo será salvo em Vídeos\\CapturaJa";
    }

    private void SetOptionsEnabled(bool enabled)
    {
        _monitors.Enabled = enabled;
        foreach (var b in _resButtons) b.Enabled = enabled;
        foreach (var b in _fpsButtons) b.Enabled = enabled;
        foreach (var b in _qualityButtons) b.Enabled = enabled;
    }

    private static bool CanUseDdaGrab(string ff)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = ff,
                Arguments = "-hide_banner -loglevel error -f lavfi -i " +
                    "\"ddagrab=output_idx=0:framerate=60:draw_mouse=1\" " +
                    "-frames:v 1 -vf \"hwdownload,format=bgra\" -f null -",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            using var p = Process.Start(psi);
            if (p == null) return false;
            if (!p.WaitForExit(4000))
            {
                try { p.Kill(entireProcessTree: true); } catch { }
                return false;
            }
            return p.ExitCode == 0;
        }
        catch { return false; }
    }

    private string BuildVideoFilter()
    {
        int w = _resolution == 720 ? 1280 : 1920;
        int h = _resolution == 720 ? 720 : 1080;
        // Reduz/amplia mantendo a proporção (sem esticar nem cortar) e completa com preto até o tamanho exato.
        return $"scale={w}:{h}:force_original_aspect_ratio=decrease:force_divisible_by=2:flags=lanczos," +
               $"pad={w}:{h}:(ow-iw)/2:(oh-ih)/2:color=black,setsar=1,format=yuv420p";
    }

    private string BuildQualityArgs()
    {
        return _quality switch
        {
            QualityLeve => "-preset superfast -crf 28",
            QualityAlta => "-preset faster -crf 18",
            _ => "-preset veryfast -crf 23"
        };
    }

    private async Task StartAsync()
    {
        if (_recording || _stopping || _starting) return;
        var ff = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");
        if (!File.Exists(ff))
        {
            Program.LogError("ffmpeg.exe não encontrado junto ao programa.");
            MessageBox.Show("O gravador (ffmpeg.exe) não foi encontrado junto ao programa.\nReinstale o CapturaJá.", Program.AppName);
            return;
        }

        _starting = true;
        _ffmpegExitCode = null;
        _statusReset.Stop();
        bool started = false;
        try
        {
            SaveSettings();
            Directory.CreateDirectory(Program.VideosDir);
            // Nome único (milissegundos + trecho do GUID): nunca sobrescreve outro vídeo.
            _outPath = Path.Combine(Program.VideosDir,
                "CapturaJa_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")
                + "_" + Guid.NewGuid().ToString("N")[..8] + ".mp4");

            var s = SelectedScreen();
            var b = s.Bounds;

            _startBtn.Enabled = false;
            _info.Text = "Preparando a gravação...";

            // 1) Tira a janela Gravar tela da tela e espera ela sumir de verdade antes de capturar.
            await HideMainForRecordingAsync();

            // 2) Controle pequeno para parar, já excluído da captura (antes do ffmpeg começar).
            EnsureControl(s);

            // 60 fps: em um só monitor usa a captura rápida do Windows (DDA) para chegar aos 60 de verdade;
            // se não estiver disponível, volta para gdigrab. O resto continua com gdigrab.
            bool useDda = _fps == 60 && Screen.AllScreens.Length == 1 && CanUseDdaGrab(ff);
            string inputArgs;
            string filter = BuildVideoFilter();
            if (useDda)
            {
                inputArgs = $"-f lavfi -i \"ddagrab=output_idx=0:framerate={_fps}:draw_mouse=1\" ";
                filter = "hwdownload,format=bgra," + filter;
            }
            else
            {
                // gdigrab: desktop é a tela virtual inteira; offset + tamanho isolam o monitor.
                inputArgs = $"-f gdigrab -framerate {_fps} -offset_x {b.X} -offset_y {b.Y} " +
                    $"-video_size {b.Width}x{b.Height} -draw_mouse 1 -i desktop ";
            }
            // O filtro de escala roda antes do codificador, então o arquivo já sai em 720p ou 1080p.
            // -n: se o arquivo já existir, o ffmpeg para em vez de sobrescrever.
            var args = "-n -hide_banner -loglevel error " + inputArgs +
                $"-vf \"{filter}\" " +
                $"-c:v libx264 {BuildQualityArgs()} -pix_fmt yuv420p -movflags +faststart " +
                "\"" + _outPath + "\"";

            _ffmpeg = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = ff,
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardError = true
                },
                EnableRaisingEvents = true
            };
            _ffmpeg.ErrorDataReceived += (_, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Data)) Program.LogError("ffmpeg: " + e.Data);
            };
            _ffmpeg.Exited += (sender, _) =>
            {
                if (sender is Process exited)
                {
                    try { _ffmpegExitCode = exited.ExitCode; } catch { }
                }
                if (!_recording) return;
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (!_recording) return;
                        _recording = false;
                        _clock.Stop();
                        Cleanup();
                        CloseControl();
                        TrayApp.Current?.EndRecordingSession();
                        RestoreMainAfterRecording();
                        FinishUi();
                        Program.LogError("ffmpeg encerrou sozinho durante a gravação (código "
                            + (_ffmpegExitCode?.ToString() ?? "desconhecido") + ").");
                        MessageBox.Show(this, "A gravação parou sozinha.\nVeja o log para detalhes.", Program.AppName);
                    }));
                }
                catch { }
            };
            _ffmpeg.Start();
            _ffmpeg.BeginErrorReadLine();
            _stdin = _ffmpeg.StandardInput;
            _recording = true;
            _starting = false;
            _started = DateTime.Now;
            SetOptionsEnabled(false);
            _startBtn.Enabled = false;
            _stopBtn.Enabled = true;
            _info.Font = new Font("Segoe UI Semibold", 11.5f);
            _info.ForeColor = Color.FromArgb(255, 118, 118);
            UpdateRecordingStatus();
            _clock.Start();
            TrayApp.Current?.BeginRecordingSession(this);
            started = true;
        }
        catch (Exception ex)
        {
            Program.LogError("Falha ao iniciar gravação", ex);
            _starting = false;
            _recording = false;
            _clock.Stop();
            try { if (_ffmpeg != null && !_ffmpeg.HasExited) _ffmpeg.Kill(entireProcessTree: true); } catch { }
            Cleanup();
            CloseControl();
            TrayApp.Current?.EndRecordingSession();
            RestoreMainAfterRecording();
            FinishUi();
            MessageBox.Show(this, "Não consegui iniciar a gravação:\n" + ex.Message, Program.AppName);
        }
        finally
        {
            if (!started) _starting = false;
        }
    }

    /// <summary>Esconde de verdade a janela e só retorna quando ela sumiu (fora de qualquer quadro).</summary>
    private async Task HideMainForRecordingAsync()
    {
        // Esconder (em vez de minimizar) garante que nenhum resto da janela fique visível na tela.
        try { Hide(); } catch { }
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 1000)
        {
            if (IsDisposed) return;
            if (!Visible && !Native.IsWindowVisible(Handle)) break;
            await Task.Delay(20);
        }
        // Dá tempo do Windows recompor a tela sem a janela antes do primeiro quadro.
        await Task.Delay(300);
    }

    private void RestoreMainAfterRecording()
    {
        if (IsDisposed) return;
        try
        {
            if (!Visible) Show();
            if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
            BringToFront();
            Native.ForceForeground(this);
        }
        catch (Exception ex) { Program.LogError("Falha ao restaurar janela de gravação", ex); }
    }

    private static bool TryExcludeFromCapture(Form form)
    {
        try
        {
            // WDA_EXCLUDEFROMCAPTURE só existe do Windows 10 2004 (build 19041) em diante.
            if (Environment.OSVersion.Version.Build < 19041) return false;
            if (!form.IsHandleCreated) form.CreateControl();
            if (!Native.SetWindowDisplayAffinity(form.Handle, Native.WDA_EXCLUDEFROMCAPTURE)) return false;
            return Native.GetWindowDisplayAffinity(form.Handle, out uint affinity)
                && affinity == Native.WDA_EXCLUDEFROMCAPTURE;
        }
        catch { return false; }
    }

    private void EnsureControl(Screen screen)
    {
        var control = new RecordingControlForm();
        var wa = screen.WorkingArea;
        control.Location = new Point(wa.Right - control.Width - 16, wa.Bottom - control.Height - 16);
        control.StopRequested += RequestStop;
        control.HiddenByUser += () =>
            TrayApp.Current?.Notify("Controle oculto. A gravação continua — use o menu da bandeja para parar.");
        // Mostra ainda antes do ffmpeg começar; se o Windows não deixar excluir da captura,
        // fecha o controle e a gravação fica sem nenhuma janela em cima da tela (para pela bandeja).
        control.Show();
        if (TryExcludeFromCapture(control))
        {
            _control = control;
        }
        else
        {
            try { control.AllowClose = true; control.Close(); control.Dispose(); } catch { }
            _control = null;
        }
    }

    private void CloseControl()
    {
        var c = _control;
        _control = null;
        if (c == null) return;
        try { c.AllowClose = true; c.Close(); c.Dispose(); } catch { }
    }

    /// <summary>Só para a gravação quem clica de propósito em Parar (controle ou bandeja).</summary>
    private void RequestStop()
    {
        if (!_recording || _stopping) return;
        _stopping = true;
        _recording = false;
        _clock.Stop();
        _control?.SetFinalizing();
        TrayApp.Current?.BeginStopping();
        _ = FinishStopAsync();
    }

    internal void RequestStopFromExternal() => RequestStop();

    internal void ShowStopControlAgain()
    {
        if (_stopping) return;
        if (_control != null)
        {
            if (!_control.Visible) _control.Show();
            _control.BringToFront();
        }
        else if (_recording)
        {
            TrayApp.Current?.Notify("Gravação em andamento. Botão direito no ícone da bandeja > Parar gravação.");
        }
    }

    private async Task FinishStopAsync()
    {
        var ff = _ffmpeg;
        var stdin = _stdin;
        try
        {
            // Finaliza o mp4 primeiro ('q' fecha o moov atom) fora da thread da interface.
            await Task.Run(() =>
            {
                try { stdin?.Write("q"); stdin?.Flush(); } catch { }
                try
                {
                    if (ff != null && !ff.WaitForExit(15000))
                    {
                        try { ff.Kill(entireProcessTree: true); } catch { }
                        try { ff.WaitForExit(3000); } catch { }
                    }
                }
                catch (Exception ex) { Program.LogError("Falha ao parar ffmpeg", ex); }
            });
        }
        catch (Exception ex) { Program.LogError("Falha ao parar ffmpeg", ex); }

        // Guarda o código de saída: sucesso só com 0 (conferido no ShowSaved).
        try { if (ff != null && ff.HasExited) _ffmpegExitCode = ff.ExitCode; } catch { }
        Cleanup();
        CloseControl();
        TrayApp.Current?.EndRecordingSession();
        _stopping = false;
        if (IsDisposed) return;
        // Só depois do arquivo finalizado a janela volta e mostra o que foi gravado.
        RestoreMainAfterRecording();
        FinishUi();
        ShowSaved();
    }

    private void Cleanup()
    {
        try { _stdin?.Dispose(); } catch { }
        try { _ffmpeg?.Dispose(); } catch { }
        _stdin = null;
        _ffmpeg = null;
    }

    private void FinishUi()
    {
        if (IsDisposed) return;
        SetOptionsEnabled(true);
        _startBtn.Enabled = true;
        _stopBtn.Enabled = false;
        _info.Font = new Font("Segoe UI", 10f);
        _info.ForeColor = UiTheme.TextDim;
        _info.Text = "Pronto para gravar.";
    }

    /// <summary>
    /// Confere o MP4 de verdade: tamanho mínimo e caixas ftyp (primeira),
    /// moov e mdat inteiras dentro do arquivo. Só lê os cabeçalhos.
    /// </summary>
    private static bool IsValidMp4(string path, out string reason)
    {
        reason = "";
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists) { reason = "arquivo ausente"; return false; }
            if (fi.Length < 1000) { reason = "arquivo muito pequeno"; return false; }
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            long offset = 0;
            bool first = true, hasFtyp = false, hasMoov = false, hasMdat = false;
            byte[] header = new byte[16];
            while (offset < fs.Length)
            {
                if (fs.Length - offset < 8) { reason = "arquivo truncado"; return false; }
                fs.Position = offset;
                fs.ReadExactly(header, 0, 8);
                uint size32 = ((uint)header[0] << 24) | ((uint)header[1] << 16)
                    | ((uint)header[2] << 8) | header[3];
                string type = System.Text.Encoding.ASCII.GetString(header, 4, 4);
                long headerSize = 8;
                ulong boxSize;
                if (size32 == 1)
                {
                    if (fs.Length - offset < 16) { reason = "arquivo truncado"; return false; }
                    fs.ReadExactly(header, 8, 8);
                    boxSize = 0;
                    for (int i = 0; i < 8; i++) boxSize = (boxSize << 8) | header[8 + i];
                    headerSize = 16;
                }
                else if (size32 == 0)
                {
                    boxSize = (ulong)(fs.Length - offset);
                }
                else
                {
                    boxSize = size32;
                }
                if (boxSize < (ulong)headerSize || boxSize > (ulong)(fs.Length - offset))
                {
                    reason = "arquivo truncado ou corrompido";
                    return false;
                }
                if (first && type != "ftyp") { reason = "cabeçalho MP4 inválido"; return false; }
                if (type == "ftyp") hasFtyp = true;
                else if (type == "moov") hasMoov = true;
                else if (type == "mdat") hasMdat = true;
                first = false;
                offset += (long)boxSize;
            }
            if (!hasFtyp || !hasMoov || !hasMdat)
            {
                reason = "MP4 incompleto (sem ftyp, moov ou mdat)";
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            Program.LogError("Falha ao validar vídeo gravado", ex);
            reason = "não consegui validar o arquivo";
            return false;
        }
    }

    private void ShowSaved()
    {
        bool exists = _outPath != null && File.Exists(_outPath);
        string reason = "arquivo ausente";
        bool valid = _outPath != null && IsValidMp4(_outPath, out reason);
        // Sucesso só com ffmpeg saindo em 0 E MP4 válido; senão avisa e mantém o arquivo.
        if (_ffmpegExitCode != 0 || !valid)
        {
            string detail = valid ? "ffmpeg não terminou com sucesso" : reason;
            Program.LogError("Gravação terminou inválida (ffmpeg código "
                + (_ffmpegExitCode?.ToString() ?? "desconhecido") + "; " + detail
                + "); arquivo mantido.");
            MessageBox.Show(exists
                ? "A gravação não foi concluída corretamente e o vídeo pode estar corrompido.\n"
                    + "O arquivo foi mantido em Vídeos\\CapturaJa para você verificar."
                : "Nenhum vídeo foi salvo.", Program.AppName);
            return;
        }
        string path = _outPath!;
        bool discarded = false;
        using (var f = new CardForm
        {
            Text = "Gravação concluída - " + Program.AppName,
            Icon = Program.AppIcon,
            CornerRadius = 22,
            ClientSize = new Size(500, 284)
        })
        {
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            f.Location = new Point(wa.X + (wa.Width - 500) / 2, wa.Y + (wa.Height - 284) / 2);
            UiTheme.AddCardHeader(f, "Gravação concluída", "Seu vídeo MP4 foi salvo", () => f.Close());

            var status = new Label
            {
                Text = "Arquivo salvo em:\n" + path,
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = UiTheme.TextDim,
                AutoSize = false,
                Location = new Point(24, 78),
                Size = new Size(452, 64),
                BackColor = Color.Transparent
            };
            f.Controls.Add(status);

            // Grade 2x2: botões iguais, pílula, mesma letra e mesmo espaçamento.
            const int col1 = 24, col2 = 256, btnW = 220, btnH = 50;
            const int row1 = 148, row2 = 210;

            var open = UiTheme.PillButton("Abrir vídeo", PillIcon.Play, new Rectangle(col1, row1, btnW, btnH),
                UiTheme.Gold, UiTheme.TextDark, centerContent: true, fontSize: 10.5f);
            open.Click += (_, _) =>
            {
                try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
                catch (Exception ex) { Program.LogError("Erro ao abrir vídeo", ex); }
            };
            f.Controls.Add(open);

            var folder = UiTheme.PillButton("Abrir pasta", PillIcon.Folder, new Rectangle(col2, row1, btnW, btnH),
                UiTheme.BtnBg, Color.White, centerContent: true, fontSize: 10.5f);
            folder.Click += (_, _) =>
            {
                try { Process.Start(new ProcessStartInfo(Program.VideosDir) { UseShellExecute = true }); }
                catch (Exception ex) { Program.LogError("Erro ao abrir pasta de vídeos", ex); }
            };
            f.Controls.Add(folder);

            var discard = UiTheme.PillButton("Descartar vídeo", PillIcon.Trash, new Rectangle(col1, row2, btnW, btnH),
                UiTheme.Red, Color.White, centerContent: true, fontSize: 10.5f);
            discard.Click += (_, _) =>
            {
                if (!ConfirmDiscard(f, path)) return;
                string? error = null;
                try { File.Delete(path); }
                catch (Exception ex)
                {
                    error = ex.Message;
                    Program.LogError("Falha ao descartar vídeo", ex);
                }
                if (error == null && File.Exists(path))
                {
                    error = "o arquivo continua na pasta";
                    Program.LogError("Falha ao descartar vídeo: arquivo continua na pasta.");
                }
                if (error != null)
                {
                    // Sem fingir que descartou: avisa e mantém o cartão aberto com o arquivo salvo.
                    status.ForeColor = Color.FromArgb(255, 130, 130);
                    status.Text = "Não consegui descartar o vídeo.\nEle pode estar aberto em outro programa. O arquivo continua salvo em:\n" + path;
                    return;
                }
                discarded = true;
                f.Close();
            };
            f.Controls.Add(discard);

            var done = UiTheme.PillButton("Fechar", PillIcon.Close, new Rectangle(col2, row2, btnW, btnH),
                UiTheme.BtnBg, Color.White, centerContent: true, fontSize: 10.5f);
            done.Click += (_, _) => f.Close();
            f.Controls.Add(done);

            f.ShowDialog(this);
        }

        if (discarded)
        {
            _outPath = null;
            _info.Font = new Font("Segoe UI Semibold", 11f);
            _info.ForeColor = UiTheme.Gold;
            _info.Text = "Vídeo descartado.";
            _statusReset.Stop();
            _statusReset.Start();
        }
    }

    private static bool ConfirmDiscard(Form owner, string path)
    {
        using var f = new CardForm
        {
            Text = "Descartar vídeo? - " + Program.AppName,
            Icon = Program.AppIcon,
            CornerRadius = 22,
            ClientSize = new Size(500, 222)
        };
        var wa = Screen.FromControl(owner).WorkingArea;
        f.Location = new Point(wa.X + (wa.Width - 500) / 2, wa.Y + (wa.Height - 222) / 2);
        UiTheme.AddCardHeader(f, "Descartar vídeo?", "O arquivo será apagado. Não dá para recuperar.", () =>
        {
            f.DialogResult = DialogResult.Cancel;
            f.Close();
        });

        f.Controls.Add(new Label
        {
            Text = "Arquivo:\n" + path,
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = UiTheme.TextDim,
            AutoSize = false,
            Location = new Point(24, 80),
            Size = new Size(452, 56),
            BackColor = Color.Transparent
        });

        const int col1 = 24, col2 = 256, btnW = 220, btnH = 50, btnY = 148;
        var cancel = UiTheme.PillButton("Cancelar", PillIcon.Close, new Rectangle(col1, btnY, btnW, btnH),
            UiTheme.BtnBg, Color.White, centerContent: true, fontSize: 10.5f);
        cancel.Click += (_, _) => { f.DialogResult = DialogResult.Cancel; f.Close(); };
        f.Controls.Add(cancel);

        var confirm = UiTheme.PillButton("Sim, descartar", PillIcon.Trash, new Rectangle(col2, btnY, btnW, btnH),
            UiTheme.Red, Color.White, centerContent: true, fontSize: 10.5f);
        confirm.Click += (_, _) => { f.DialogResult = DialogResult.OK; f.Close(); };
        f.Controls.Add(confirm);

        f.KeyPreview = true;
        f.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                f.DialogResult = DialogResult.Cancel;
                f.Close();
            }
        };
        return f.ShowDialog(owner) == DialogResult.OK;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            if (!_recording && !_stopping && !_starting) Close();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
