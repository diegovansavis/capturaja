using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapturaJa
{
    public class RecordingForm : Form
    {
        private Process proc;
        private string path;
        private StreamWriter stdin;
        private bool stopping;

        public RecordingForm(string ff, string outPath)
        {
            path = outPath;
            Text = "Gravando";
            Width = 340; Height = 150;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(30, 30, 30);

            var lbl = new Label { Text = "Gravando tela...", ForeColor = Color.White, AutoSize = true, Location = new Point(20, 20), Font = new Font("Segoe UI", 12) };
            Controls.Add(lbl);

            var btn = new Button { Text = "Parar gravação", Location = new Point(20, 70), Size = new Size(300, 42), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(220, 50, 50), ForeColor = Color.White, Font = new Font("Segoe UI", 11, FontStyle.Bold) };
            btn.Click += (s, e) => Stop();
            Controls.Add(btn);

            proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = ff,
                    Arguments = "-y -f gdigrab -i desktop -vcodec libx264 -pix_fmt yuv420p \"" + outPath + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true
                }
            };
            proc.Start();
            stdin = proc.StandardInput;
        }

        private void Stop()
        {
            if (stopping) return;
            stopping = true;
            try
            {
                if (stdin != null) { stdin.Write("q"); stdin.Flush(); }
                if (!proc.WaitForExit(15000))
                {
                    try { proc.Kill(); } catch { }
                    proc.WaitForExit(3000);
                }
            }
            catch { }
            ShowResult();
        }

        private void ShowResult()
        {
            try
            {
                if (File.Exists(path) && new FileInfo(path).Length > 1000)
                {
                    var f = new Form
                    {
                        Text = "Gravação concluída",
                        ClientSize = new Size(460, 170),
                        StartPosition = FormStartPosition.CenterScreen,
                        BackColor = Color.FromArgb(30, 30, 30),
                        ForeColor = Color.White
                    };
                    var lbl = new Label { Text = "Vídeo gravado:\n" + path, ForeColor = Color.White, Location = new Point(20, 20), MaximumSize = new Size(420, 0), Font = new Font("Segoe UI", 11) };
                    f.Controls.Add(lbl);
                    var btn = new Button { Text = "Ver vídeo", Location = new Point(20, 100), Size = new Size(200, 44), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(255, 215, 0), ForeColor = Color.Black, Font = new Font("Segoe UI", 12, FontStyle.Bold) };
                    btn.Click += (s, e) =>
                    {
                        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
                        catch (Exception ex) { MessageBox.Show("Não foi possível abrir o vídeo:\n" + ex.Message); }
                    };
                    f.Controls.Add(btn);
                    f.ShowDialog(this);
                }
                else
                {
                    MessageBox.Show("Nenhum vídeo salvo.", "CapturaJá");
                }
            }
            catch { }
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!stopping)
            {
                stopping = true;
                try
                {
                    if (stdin != null) { stdin.Write("q"); stdin.Flush(); }
                    if (!proc.WaitForExit(5000))
                    {
                        try { proc.Kill(); } catch { }
                    }
                }
                catch { }
            }
            base.OnFormClosing(e);
        }
    }
}