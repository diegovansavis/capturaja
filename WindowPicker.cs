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
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hWnd, uint gaFlags);

        const uint GA_ROOT = 2;

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int x; public int y; }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x00000080; // WS_EX_LAYERED
                return cp;
            }
        }

        public WindowPicker()
        {
            Text = "Escolha a janela";
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            TopMost = true;
            BackColor = Color.Black;
            Opacity = 0.25;
            ShowInTaskbar = false;
            Cursor = Cursors.Cross;

            var tip = new Label { Text = "Clique na janela que deseja capturar (Esc para cancelar)", ForeColor = Color.White, AutoSize = true, Location = new Point(20, 20), Font = new Font("Segoe UI", 12) };
            Controls.Add(tip);

            MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) Pick();
            };
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };
        }

        private void Pick()
        {
            var pt = new POINT { x = Cursor.Position.X, y = Cursor.Position.Y };
            Hide();
            Application.DoEvents();
            try
            {
                IntPtr hwnd = WindowFromPoint(pt);
                if (hwnd != IntPtr.Zero)
                    hwnd = GetAncestor(hwnd, GA_ROOT);
                if (hwnd != IntPtr.Zero && GetWindowRect(hwnd, out RECT rc))
                {
                    WindowRect = new Rectangle(rc.left, rc.top, rc.right - rc.left, rc.bottom - rc.top);
                }
            }
            finally
            {
                Show();
            }
            if (WindowRect.Width > 0 && WindowRect.Height > 0)
            {
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        }
    }
}