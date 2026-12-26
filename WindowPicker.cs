using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CapturaJa
{
    public class WindowPicker : Form
    {
        public Rectangle WindowRect;
        private int hwnd;
        private bool picking;

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder text, int max);

        struct RECT { public int left, top, right, bottom; }

        public WindowPicker()
        {
            Text = "Escolha a janela";
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            TopMost = true;
            BackColor = Color.Black;
            Opacity = 0.3;
            Cursor = Cursors.Cross;

            // Dica
            var tip = new Label { Text = "Clique na janela que deseja capturar", ForeColor = Color.White, AutoSize = true, Location = new Point(20, 20), Font = new Font("Segoe UI", 12) };
            Controls.Add(tip);

            MouseClick += (s,e) =>
            {
                // captura a janela ativa
                IntPtr fh = GetForegroundWindow();
                if (fh != IntPtr.Zero)
                {
                    GetWindowRect(fh, out RECT rc);
                    WindowRect = new Rectangle(rc.left, rc.top, rc.right - rc.left, rc.bottom - rc.top);
                    if (WindowRect.Width > 0 && WindowRect.Height > 0)
                    {
                        DialogResult = DialogResult.OK;
                        Close();
                    }
                }
            };
            KeyDown += (s,e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };
        }
    }
}
