using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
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
    private bool _recording;
    private readonly System.Windows.Forms.Timer _clock = new() { Interval = 1000 };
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
        _startBtn.Click += (_, _) => Start();
        Controls.Add(_startBtn);

        _stopBtn = UiTheme.PillButton("Parar", PillIcon.Stop, new Rectangle(MarginX + btnW + 12, 428, btnW, 54),
            UiTheme.Red, Color.White, centerContent: true);
        _stopBtn.Enabled = false;
        _stopBtn.Click += (_, _) => Stop();
        Controls.Add(_stopBtn);

        _clock.Tick += (_, _) =>
        {
            if (_recording) UpdateRecordingStatus();
        };

        FormClosing += (_, e) =>
        {
            if (_recording)
            {
                var r = MessageBox.Show(this, "A gravação está em andamento.\nParar e salvar o vídeo?",
                    Program.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) { e.Cancel = true; return; }
                e.Cancel = true;
                Stop();
                if (!IsDisposed) Close();
            }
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
        _info.Text = "● Gravando... " + (DateTime.Now - _started).ToString(@"mm\:ss") +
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

    private void Start()
    {
        var ff = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");
        if (!File.Exists(ff))
        {
            Program.LogError("ffmpeg.exe não encontrado em " + ff);
            MessageBox.Show("O gravador (ffmpeg.exe) não foi encontrado junto ao programa.\nReinstale o CapturaJá.", Program.AppName);
            return;
        }
        try
        {
            SaveSettings();
            Directory.CreateDirectory(Program.VideosDir);
            _outPath = Path.Combine(Program.VideosDir,
                "CapturaJa_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".mp4");

            var s = SelectedScreen();
            var b = s.Bounds;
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
            var args = "-y -hide_banner -loglevel error " + inputArgs +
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
            _ffmpeg.Exited += (_, _) =>
            {
                if (!_recording) return;
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (!_recording) return;
                        _recording = false;
                        _clock.Stop();
                        Cleanup();
                        FinishUi();
                        Program.LogError("ffmpeg encerrou sozinho durante a gravação.");
                        MessageBox.Show(this, "A gravação parou sozinha.\nVeja o log para detalhes.", Program.AppName);
                    }));
                }
                catch { }
            };
            _ffmpeg.Start();
            _ffmpeg.BeginErrorReadLine();
            _stdin = _ffmpeg.StandardInput;
            _recording = true;
            _started = DateTime.Now;
            SetOptionsEnabled(false);
            _startBtn.Enabled = false;
            _stopBtn.Enabled = true;
            _info.Font = new Font("Segoe UI Semibold", 11.5f);
            _info.ForeColor = Color.FromArgb(255, 118, 118);
            UpdateRecordingStatus();
            _clock.Start();
        }
        catch (Exception ex)
        {
            Program.LogError("Falha ao iniciar gravação", ex);
            MessageBox.Show("Não consegui iniciar a gravação:\n" + ex.Message, Program.AppName);
            Cleanup();
            FinishUi();
        }
    }

    private void Stop()
    {
        if (!_recording) return;
        _recording = false;
        _clock.Stop();
        _info.Font = new Font("Segoe UI", 10f);
        _info.ForeColor = UiTheme.TextDim;
        _info.Text = "Finalizando o vídeo...";
        try
        {
            // 'q' faz o ffmpeg finalizar o mp4 direito (moov atom).
            _stdin?.Write("q");
            _stdin?.Flush();
            if (_ffmpeg != null && !_ffmpeg.WaitForExit(15000))
            {
                try { _ffmpeg.Kill(entireProcessTree: true); } catch { }
                _ffmpeg.WaitForExit(3000);
            }
        }
        catch (Exception ex) { Program.LogError("Falha ao parar ffmpeg", ex); }
        Cleanup();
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

    private void ShowSaved()
    {
        if (_outPath == null || !File.Exists(_outPath) || new FileInfo(_outPath).Length < 1000)
        {
            Program.LogError("Gravação terminou sem arquivo de vídeo válido: " + (_outPath ?? "(sem caminho)"));
            MessageBox.Show("Nenhum vídeo foi salvo.", Program.AppName);
            return;
        }
        using var f = new CardForm
        {
            Text = "Gravação concluída - " + Program.AppName,
            Icon = Program.AppIcon,
            CornerRadius = 22,
            ClientSize = new Size(500, 232)
        };
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        f.Location = new Point(wa.X + (wa.Width - 500) / 2, wa.Y + (wa.Height - 232) / 2);
        UiTheme.AddCardHeader(f, "Gravação concluída", "Seu vídeo MP4 foi salvo", () => f.Close());

        f.Controls.Add(new Label
        {
            Text = "Arquivo salvo em:\n" + _outPath,
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = UiTheme.TextDim,
            Location = new Point(24, 82),
            Size = new Size(452, 44),
            BackColor = Color.Transparent
        });

        const int btnY = 140;
        const int btnH = 50;
        const int gap = 10;
        int wOpen = 184, wFolder = 148, wClose = 452 - 184 - 148 - gap * 2;
        var open = UiTheme.PillButton("Abrir vídeo", PillIcon.Play, new Rectangle(24, btnY, wOpen, btnH),
            UiTheme.Gold, UiTheme.TextDark, centerContent: true, fontSize: 10.5f);
        open.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo(_outPath) { UseShellExecute = true }); }
            catch (Exception ex) { Program.LogError("Erro ao abrir vídeo", ex); }
        };
        f.Controls.Add(open);

        var folder = UiTheme.PillButton("Abrir pasta", PillIcon.Folder, new Rectangle(24 + wOpen + gap, btnY, wFolder, btnH),
            UiTheme.BtnBg, Color.White, centerContent: true, fontSize: 10.5f);
        folder.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo(Program.VideosDir) { UseShellExecute = true }); }
            catch (Exception ex) { Program.LogError("Erro ao abrir pasta de vídeos", ex); }
        };
        f.Controls.Add(folder);

        var done = UiTheme.PillButton("Fechar", PillIcon.Close, new Rectangle(24 + wOpen + gap + wFolder + gap, btnY, wClose, btnH),
            UiTheme.BtnBg, Color.White, centerContent: true, fontSize: 10.5f);
        done.Click += (_, _) => f.Close();
        f.Controls.Add(done);

        f.ShowDialog(this);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
