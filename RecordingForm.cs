using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>
/// Gravação de tela via ffmpeg (gdigrab → H.264/mp4).
/// Primeiro escolhe o monitor, depois grava até apertar Parar.
/// </summary>
internal sealed class RecordingForm : Form
{
    private static readonly Color Bg = Color.FromArgb(24, 30, 46);
    private static readonly Color BtnBg = Color.FromArgb(45, 54, 78);
    private static readonly Color Red = Color.FromArgb(214, 69, 69);

    private readonly ComboBox _monitors = new();
    private readonly Button _startBtn;
    private readonly Button _stopBtn;
    private readonly Label _info;
    private Process? _ffmpeg;
    private StreamWriter? _stdin;
    private string? _outPath;
    private bool _recording;
    private readonly System.Windows.Forms.Timer _clock = new() { Interval = 1000 };
    private DateTime _started;

    public RecordingForm()
    {
        Text = "Gravar tela";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Bg;
        ForeColor = Color.White;
        ClientSize = new Size(400, 220);

        var title = new Label
        {
            Text = "Gravar tela",
            Font = new Font("Segoe UI Semibold", 14f),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(20, 16)
        };
        Controls.Add(title);

        var lbl = new Label
        {
            Text = "Monitor:",
            Font = new Font("Segoe UI", 10f),
            ForeColor = Color.FromArgb(180, 190, 210),
            AutoSize = true,
            Location = new Point(20, 60)
        };
        Controls.Add(lbl);

        int i = 0;
        foreach (var s in Screen.AllScreens)
        {
            bool primary = s.Primary;
            _monitors.Items.Add($"Monitor {++i} ({s.Bounds.Width}×{s.Bounds.Height}){(primary ? " — principal" : "")}");
            if (primary) _monitors.SelectedIndex = _monitors.Items.Count - 1;
        }
        if (_monitors.SelectedIndex < 0 && _monitors.Items.Count > 0) _monitors.SelectedIndex = 0;
        _monitors.Location = new Point(90, 54);
        _monitors.Size = new Size(290, 26);
        _monitors.DropDownStyle = ComboBoxStyle.DropDownList;
        _monitors.BackColor = BtnBg;
        _monitors.ForeColor = Color.White;
        _monitors.FlatStyle = FlatStyle.Flat;
        Controls.Add(_monitors);

        _info = new Label
        {
            Text = "O vídeo MP4 fica salvo em:\n" + Program.VideosDir,
            Font = new Font("Segoe UI", 9f),
            ForeColor = Color.FromArgb(150, 160, 190),
            AutoSize = true,
            Location = new Point(20, 96),
            MaximumSize = new Size(360, 0)
        };
        Controls.Add(_info);

        _startBtn = MakeButton("Começar gravação", 20, 150, BtnBg, Color.White);
        _startBtn.Click += (_, _) => Start();
        Controls.Add(_startBtn);

        _stopBtn = MakeButton("Parar", 220, 150, Red, Color.White);
        _stopBtn.Enabled = false;
        _stopBtn.Click += (_, _) => Stop();
        Controls.Add(_stopBtn);

        _clock.Tick += (_, _) =>
        {
            if (_recording)
                _info.Text = "Gravando... " + (DateTime.Now - _started).ToString(@"mm\:ss") +
                    "\n" + Program.VideosDir;
        };

        FormClosing += (_, e) =>
        {
            if (_recording)
            {
                var r = MessageBox.Show("A gravação está em andamento.\nParar e salvar o vídeo?",
                    Program.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r == DialogResult.No) { e.Cancel = true; return; }
                Stop();
            }
        };
    }

    private static Button MakeButton(string text, int x, int y, Color back, Color fore)
    {
        var b = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(160, 46),
            FlatStyle = FlatStyle.Flat,
            BackColor = back,
            ForeColor = fore,
            Font = new Font("Segoe UI Semibold", 11f),
            Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(back, 0.12f);
        return b;
    }

    private Screen SelectedScreen()
    {
        var all = Screen.AllScreens;
        var idx = Math.Clamp(_monitors.SelectedIndex, 0, all.Length - 1);
        // Ordena igual à enumeração do combo (mesma ordem de Screen.AllScreens)
        return all[idx];
    }

    private void Start()
    {
        var ff = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");
        if (!File.Exists(ff))
        {
            Program.Log("ffmpeg.exe não encontrado em " + ff);
            MessageBox.Show("O gravador (ffmpeg.exe) não foi encontrado junto ao programa.\nReinstale o CapturaJá.", Program.AppName);
            return;
        }
        try
        {
            Directory.CreateDirectory(Program.VideosDir);
            _outPath = Path.Combine(Program.VideosDir,
                "CapturaJa_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".mp4");

            var s = SelectedScreen();
            var b = s.Bounds;
            // gdigrab: desktop é a tela virtual inteira; offset + tamanho isolam o monitor.
            var args = "-y -hide_banner -loglevel error " +
                $"-f gdigrab -framerate 30 -offset_x {b.X} -offset_y {b.Y} " +
                $"-video_size {b.Width}x{b.Height} -draw_mouse 1 -i desktop " +
                $"-c:v libx264 -preset ultrafast -crf 23 -pix_fmt yuv420p -movflags +faststart " +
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
                if (!string.IsNullOrWhiteSpace(e.Data)) Program.Log("ffmpeg: " + e.Data);
            };
            _ffmpeg.Exited += (_, _) =>
            {
                if (_recording)
                    BeginInvoke(new Action(() =>
                    {
                        _recording = false;
                        _clock.Stop();
                        FinishUi();
                        Program.Log("ffmpeg encerrou sozinho durante a gravação.");
                        MessageBox.Show("A gravação parou sozinha.\nVeja o log para detalhes.", Program.AppName);
                    }));
            };
            _ffmpeg.Start();
            _ffmpeg.BeginErrorReadLine();
            _stdin = _ffmpeg.StandardInput;
            _recording = true;
            _started = DateTime.Now;
            _monitors.Enabled = false;
            _startBtn.Enabled = false;
            _stopBtn.Enabled = true;
            _clock.Start();
            Program.Log("Gravação iniciada: " + _outPath);
        }
        catch (Exception ex)
        {
            Program.Log("Falha ao iniciar gravação: " + ex);
            MessageBox.Show("Não consegui iniciar a gravação:\n" + ex.Message, Program.AppName);
            Cleanup();
        }
    }

    private void Stop()
    {
        if (!_recording) return;
        _recording = false;
        _clock.Stop();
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
        catch (Exception ex) { Program.Log("Falha ao parar ffmpeg: " + ex.Message); }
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
        _monitors.Enabled = true;
        _startBtn.Enabled = true;
        _stopBtn.Enabled = false;
        _info.Text = "O vídeo MP4 fica salvo em:\n" + Program.VideosDir;
    }

    private void ShowSaved()
    {
        if (_outPath == null || !File.Exists(_outPath) || new FileInfo(_outPath).Length < 1000)
        {
            MessageBox.Show("Nenhum vídeo foi salvo.", Program.AppName);
            return;
        }
        var f = new Form
        {
            Text = "Gravação concluída",
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterScreen,
            TopMost = true,
            BackColor = Bg,
            ForeColor = Color.White,
            ClientSize = new Size(460, 215)
        };
        f.Controls.Add(new Label
        {
            Text = "Vídeo salvo em:\n" + _outPath,
            Font = new Font("Segoe UI", 10f),
            ForeColor = Color.White,
            Location = new Point(20, 18),
            MaximumSize = new Size(420, 0)
        });
        var open = MakeButton("Abrir vídeo", 20, 100, BtnBg, Color.White);
        open.Size = new Size(200, 44);
        open.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo(_outPath!) { UseShellExecute = true }); }
            catch (Exception ex) { Program.Log("Erro ao abrir vídeo: " + ex.Message); }
        };
        f.Controls.Add(open);
        var folder = MakeButton("Abrir pasta", 230, 100, BtnBg, Color.White);
        folder.Size = new Size(200, 44);
        folder.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo(Program.VideosDir) { UseShellExecute = true }); }
            catch { }
        };
        f.Controls.Add(folder);
        var done = MakeButton("Fechar", 20, 152, BtnBg, Color.White);
        done.Size = new Size(410, 44);
        done.Click += (_, _) => f.Close();
        f.Controls.Add(done);
        f.ShowDialog(this);
    }
}
