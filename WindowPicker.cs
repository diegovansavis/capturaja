using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CapturaJa
{
    public class WindowPicker : Form
    {
        public Rectangle WindowRect;

        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] static extern bool GetWindowRectEx(IntPtr hWnd, out RECT lpRect);

        struct RECT { public int left, top, right, bottom; }
        struct POINT { public int x, y; }

        public WindowPicker()
        {
            Text = "Escolha a janela";
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            TopMost = true;
            BackColor = Color.Black;
            Opacity = 0.25;
            Cursor = Cursors.Cross;
            var ex = CreateParams;
            ex.ExStyle |= 0x00000020 | 0x00000080; // WS_EX_TRANSPARENT | WS_EX_LAYERED
            CreateParams = ex;

            var tip = new Label { Text = "Clique na janela que deseja capturar (Esc para cancelar)", ForeColor = Color.White, AutoSize = true, Location = new Point(20, 20), Font = new Font("Segoe UI", 12) };
            Controls.Add(tip);

            MouseClick += (s, e) =>
            {
                var p = new POINT { x = Cursor.Position.X, y = Cursor.Position.Y };
                IntPtr hwnd = WindowFromPoint(p);
                if (hwnd != IntPtr.Zero)
                {
                    GetWindowRect(hwnd, out RECT rc);
                    WindowRect = new Rectangle(rc.left, rc.top, rc.right - rc.left, rc.bottom - rc.top);
                    if (WindowRect.Width > 0 && WindowRect.Height > 0)
                    {
                        DialogResult = DialogResult.OK;
                        Close();
                    }
                }
            };
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };
        }
    }
}
