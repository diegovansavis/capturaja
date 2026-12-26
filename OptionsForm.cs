using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace CapturaJa
{
    public class OptionsForm : Form
    {
        public OptionsForm()
        {
            Text = "CapturaJá";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ClientSize = new Size(380, 300);
            BackColor = Color.FromArgb(30, 30, 30);
            ForeColor = Color.White;

            var title = new Label { Text = "O que capturar?", Font = new Font("Segoe UI", 14, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(20, 14) };
            Controls.Add(title);

            var btnArea = MakeBtn("Selecionar área", 20, 54);
            btnArea.Click += (s, e) => { Hide(); CaptureAreaFlow(); };
            Controls.Add(btnArea);

            var btnWin = MakeBtn("Selecionar janela", 20, 102);
            btnWin.Click += (s, e) => { Hide(); CaptureWindowFlow(); };
            Controls.Add(btnWin);

            var btnFull = MakeBtn("Tela inteira (todos os monitores)", 20, 150);
            btnFull.Click += (s, e) => { Hide(); CaptureFull(); };
            Controls.Add(btnFull);

            var btnRec = MakeBtn("Gravar tela", 20, 210);
            btnRec.BackColor = Color.FromArgb(220, 50, 50);
            btnRec.Click += (s, e) => { Hide(); StartRecording(); };
            Controls.Add(btnRec);
        }

        private Button MakeBtn(string text, int x, int y)
        {
            var b = new Button { Text = text, Location = new Point(x, y), Size = new Size(340, 42), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(60, 60, 60), ForeColor = Color.White, Font = new Font("Segoe UI", 11) };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private static void WaitOverlayGone(Form f, int ms = 1200)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                Application.DoEvents();
                if (f == null || f.IsDisposed || !f.Visible) break;
                Thread.Sleep(20);
            }
            Thread.Sleep(120);
        }

        public static void CaptureAreaFlow()
        {
            try
            {
                var sel = new SelectionForm();
                try
                {
                    if (sel.ShowDialog() == DialogResult.OK)
                    {
                        var r = sel.SelectedRect;
                        if (r.Width <= 0 || r.Height <= 0) { MessageBox.Show("Área inválida."); return; }
                        WaitOverlayGone(sel);
                        var bmp = new Bitmap(r.Width, r.Height);
                        using (var g = Graphics.FromImage(bmp))
                            g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                        FinishCapture(bmp);
                    }
                }
                finally
                {
                    sel?.Dispose();
                }
            }
            catch (Exception ex)
            {
                Program.Log(ex.ToString());
                MessageBox.Show("Erro na seleção:\n" + ex.Message);
            }
        }

        public static void CaptureWindowFlow()
        {
            try
            {
                var picker = new WindowPicker();
                try
                {
                    if (picker.ShowDialog() == DialogResult.OK)
                    {
                        var rc = picker.WindowRect;
                        WaitOverlayGone(picker);
                        var bmp = CaptureWindowRect(rc);
                        if (bmp != null) FinishCapture(bmp);
                    }
                }
                finally
                {
                    picker?.Dispose();
                }
            }
            catch (Exception ex)
            {
                Program.Log(ex.ToString());
                MessageBox.Show("Erro na janela:\n" + ex.Message);
            }
        }

        private static Bitmap CaptureWindowRect(Rectangle rc)
        {
            if (rc.Width <= 0 || rc.Height <= 0) return null;
            var bmp = new Bitmap(rc.Width, rc.Height);
            using (var g = Graphics.FromImage(bmp))
                g.CopyFromScreen(rc.Left, rc.Top, 0, 0, new Size(rc.Width, rc.Height));
            return bmp;
        }

        private static void CaptureFull()
        {
            try
            {
                var bounds = Screen.AllScreens.Aggregate(new Rectangle(), (a, s) => Rectangle.Union(a, s.Bounds));
                var bmp = new Bitmap(bounds.Width, bounds.Height);
                using (var g = Graphics.FromImage(bmp))
                    g.CopyFromScreen(bounds.X, bounds.Y, 0, 0, new Size(bounds.Width, bounds.Height));
                FinishCapture(bmp);
            }
            catch (Exception ex)
            {
                Program.Log(ex.ToString());
                MessageBox.Show("Erro na captura:\n" + ex.Message);
            }
        }

        public static void FinishCapture(Bitmap bmp)
        {
            try
            {
                Clipboard.SetImage(bmp);
                var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "CapturaJa_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                bmp.Save(path, ImageFormat.Png);
                MessageBox.Show("Imagem copiada para a área de transferência e salva em:\n" + path, "CapturaJá");
            }
            catch (Exception ex)
            {
                Program.Log(ex.ToString());
                MessageBox.Show("Erro ao salvar:\n" + ex.Message);
            }
        }

        private void StartRecording()
        {
            try
            {
                string ff = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
                if (!File.Exists(ff)) { MessageBox.Show("ffmpeg.exe não encontrado junto ao app."); return; }
                string dir = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
                Directory.CreateDirectory(dir);
                string outPath = Path.Combine(dir, "CapturaJa_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".mp4");
                new RecordingForm(ff, outPath).ShowDialog();
            }
            catch (Exception ex)
            {
                Program.Log(ex.ToString());
                MessageBox.Show("Erro na gravação:\n" + ex.Message);
            }
        }
    }
}