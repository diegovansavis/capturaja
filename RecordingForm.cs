using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapturaJa
{
    public class RecordingForm : Form
    {
        private System.Diagnostics.Process proc;
        private string path;
        private System.IO.StreamWriter stdin;

        public RecordingForm(string ff, string outPath)
        {
            path = outPath;
            Text = "Gravando";
            Width = 320; Height = 140;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(30,30,30);

            var lbl = new Label { Text = "Gravando tela...", ForeColor = Color.White, AutoSize = true, Location = new Point(20, 20) };
            Controls.Add(lbl);

            var btn = new Button { Text = "Parar gravação", Location = new Point(20, 70), Size = new Size(280, 40), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(220,50,50), ForeColor = Color.White };
            btn.Click += (s,e) => Stop();
            Controls.Add(btn);

            proc = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = ff,
                    Arguments = "-f gdigrab -i desktop -vcodec libx264 -pix_fmt yuv420p \"" + outPath + "\"",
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
            try
            {
                if (stdin != null) { stdin.Write("q"); stdin.Flush(); }
                else if (proc != null && !proc.HasExited) proc.Kill();
                proc?.WaitForExit(5000);
            }
            catch { }
            if (File.Exists(path) && new FileInfo(path).Length > 1000)
                MessageBox.Show("Vídeo salvo em:\n" + path, "CapturaJá");
            else
                MessageBox.Show("Nenhum vídeo salvo.", "CapturaJá");
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try
            {
                if (stdin != null) { stdin.Write("q"); stdin.Flush(); }
                else if (proc != null && !proc.HasExited) proc.Kill();
            }
            catch { }
            base.OnFormClosing(e);
        }
    }
}
