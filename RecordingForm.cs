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

        public RecordingForm(string ff, string outPath)
        {
            path = outPath;
            Text = "Gravando";
            Width = 300; Height = 120;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(30,30,30);

            var lbl = new Label { Text = "Gravando tela...", ForeColor = Color.White, AutoSize = true, Location = new Point(20, 20) };
            Controls.Add(lbl);

            var btn = new Button { Text = "Parar gravação", Location = new Point(20, 60), Size = new Size(260, 40), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(220,50,50), ForeColor = Color.White };
            btn.Click += (s,e) => Stop();
            Controls.Add(btn);

            string args = "-f gdigrab -i desktop -vcodec libx264 -pix_fmt yuv420p \"" + outPath + "\"";
            proc = new System.Diagnostics.Process { StartInfo = new System.Diagnostics.ProcessStartInfo { FileName = ff, Arguments = args, UseShellExecute = false, CreateNoWindow = true } };
            proc.Start();
        }

        private void Stop()
        {
            try { if (proc != null && !proc.HasExited) proc.Kill(); } catch { }
            if (File.Exists(path) && new FileInfo(path).Length > 1000)
                MessageBox.Show("Vídeo salvo em:\n" + path, "CapturaJá");
            else
                MessageBox.Show("Nenhum vídeo salvo.", "CapturaJá");
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (proc != null && !proc.HasExited) { try { proc.Kill(); } catch { } }
            base.OnFormClosing(e);
        }
    }
}
