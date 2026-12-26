using System;
using System.Drawing;
using System.Windows.Forms;

namespace CapturaJa
{
    public class SelectionForm : Form
    {
        public Rectangle SelectedRect;
        private Point start;
        private Rectangle rect;
        private bool dragging;

        public SelectionForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            TopMost = true;
            BackColor = Color.Black;
            Opacity = 0.3;
            Cursor = Cursors.Cross;
            MouseDown += (s,e) => { if (e.Button == MouseButtons.Left) { start = e.Location; dragging = true; } };
            MouseMove += (s,e) => { if (dragging) { rect = new Rectangle(Math.Min(start.X,e.X), Math.Min(start.Y,e.Y), Math.Abs(start.X-e.X), Math.Abs(start.Y-e.Y)); Invalidate(); } };
            MouseUp += (s,e) => { if (e.Button == MouseButtons.Left) { dragging = false; SelectedRect = rect; DialogResult = DialogResult.OK; Close(); } };
            KeyDown += (s,e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (rect.Width > 0 && rect.Height > 0)
            {
                using (var pen = new Pen(Color.Red, 2)) e.Graphics.DrawRectangle(pen, rect);
            }
        }
    }
}
