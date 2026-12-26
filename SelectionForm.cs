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
            ShowInTaskbar = false;
            BackColor = Color.Black;
            Opacity = 0.35; // deixa a tela aparecer por baixo
            Cursor = Cursors.Cross;

            var all = Screen.AllScreens.Aggregate(new Rectangle(), (a, s) => Rectangle.Union(a, s.Bounds));
            StartPosition = FormStartPosition.Manual;
            Location = new Point(all.X, all.Y);
            Size = all.Size;
            MinimumSize = all.Size;

            MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    start = Cursor.Position;
                    dragging = true;
                }
            };
            MouseMove += (s, e) =>
            {
                if (dragging)
                {
                    rect = RectBetween(start, Cursor.Position);
                    Invalidate();
                }
            };
            MouseUp += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    dragging = false;
                    rect = RectBetween(start, Cursor.Position);
                    if (rect.Width > 0 && rect.Height > 0)
                    {
                        SelectedRect = rect;
                        DialogResult = DialogResult.OK;
                    }
                    else
                    {
                        DialogResult = DialogResult.Cancel;
                    }
                    Close();
                }
            };
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };
        }

        private static Rectangle RectBetween(Point a, Point b)
        {
            return new Rectangle(
                Math.Min(a.X, b.X),
                Math.Min(a.Y, b.Y),
                Math.Abs(a.X - b.X),
                Math.Abs(a.Y - b.Y));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (rect.Width > 0 && rect.Height > 0)
            {
                var local = new Rectangle(rect.X - Location.X, rect.Y - Location.Y, rect.Width, rect.Height);
                using (var pen = new Pen(Color.Red, 2))
                    e.Graphics.DrawRectangle(pen, local);
            }
        }
    }
}