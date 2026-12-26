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
            TopMost = true;
            BackColor = Color.Black;
            Cursor = Cursors.Cross;
            // cobre todos os monitores
            var all = Screen.AllScreens.Aggregate(new Rectangle(), (a, s) => Rectangle.Union(a, s.Bounds));
            StartPosition = FormStartPosition.Manual;
            Location = new Point(all.X, all.Y);
            Size = all.Size;
            MinimumSize = all.Size;

            MouseDown += (s,e) => { if (e.Button == MouseButtons.Left) { start = e.Location; dragging = true; } };
            MouseMove += (s,e) => { if (dragging) { rect = new Rectangle(Math.Min(start.X,e.X), Math.Min(start.Y,e.Y), Math.Abs(start.X-e.X), Math.Abs(start.Y-e.Y)); Invalidate(); } };
            MouseUp += (s,e) => { if (e.Button == MouseButtons.Left) { dragging = false; if (rect.Width > 0 && rect.Height > 0) { SelectedRect = rect; DialogResult = DialogResult.OK; } else { DialogResult = DialogResult.Cancel; } Close(); } };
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
