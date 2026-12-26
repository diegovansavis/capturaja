using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace CapturaJa;

internal enum OverlayMode { Area, Window }

/// <summary>
/// Véu escuro sobre todos os monitores para escolher área (arrastar)
/// ou janela (clicar). Esc ou botão direito cancela.
/// </summary>
internal sealed class SelectionOverlay : Form
{
    public OverlayMode Mode { get; }
    public Rectangle Result { get; private set; }

    private readonly Rectangle _virtualBounds;
    private Point _start;
    private Rectangle _rect;
    private bool _dragging;
    private Rectangle _hoverWindow;
    private readonly string _hint;

    private static readonly Color Gold = Color.FromArgb(245, 190, 60);
    private static readonly Color Dim = Color.FromArgb(20, 20, 24);

    public SelectionOverlay(OverlayMode mode)
    {
        Mode = mode;
        _virtualBounds = VirtualScreen();
        _hint = mode == OverlayMode.Area
            ? "Arraste para selecionar • Esc ou botão direito cancela"
            : "Clique na janela • Esc ou botão direito cancela";

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Location = _virtualBounds.Location;
        Size = _virtualBounds.Size;
        MinimumSize = _virtualBounds.Size;
        TopMost = true;
        ShowInTaskbar = false;
        BackColor = Dim;
        Opacity = 0.45;
        Cursor = mode == OverlayMode.Area ? Cursors.Cross : Cursors.Arrow;
        DoubleBuffered = true;

        MouseDown += OnMouseDown;
        MouseMove += OnMouseMove;
        MouseUp += OnMouseUp;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Cancel(); };
    }

    public static Rectangle VirtualScreen()
    {
        var r = new Rectangle(int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
        foreach (var s in Screen.AllScreens)
            r = Rectangle.Union(r, s.Bounds);
        if (r.Width <= 0) r = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
        return r;
    }

    private void OnMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right) { Cancel(); return; }
        if (e.Button != MouseButtons.Left) return;
        _start = Cursor.Position;
        if (Mode == OverlayMode.Area)
        {
            _dragging = true;
            _rect = Rectangle.Empty;
        }
        else
        {
            PickWindow(Cursor.Position);
        }
    }

    private void OnMouseMove(object? sender, MouseEventArgs e)
    {
        if (Mode == OverlayMode.Area && _dragging)
        {
            _rect = Norm(_start, Cursor.Position);
            Invalidate();
        }
        else if (Mode == OverlayMode.Window)
        {
            var w = WindowAt(Cursor.Position);
            if (w != _hoverWindow)
            {
                _hoverWindow = w;
                Invalidate();
            }
        }
    }

    private void OnMouseUp(object? sender, MouseEventArgs e)
    {
        if (Mode != OverlayMode.Area || e.Button != MouseButtons.Left || !_dragging) return;
        _dragging = false;
        _rect = Norm(_start, Cursor.Position);
        if (_rect.Width >= 4 && _rect.Height >= 4)
        {
            Result = _rect;
            DialogResult = DialogResult.OK;
            Close();
        }
        else
        {
            _rect = Rectangle.Empty;
            Invalidate();
        }
    }

    private void PickWindow(Point pt)
    {
        var rc = WindowAt(pt);
        if (rc.Width > 4 && rc.Height > 4)
        {
            Result = rc;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    private void Cancel()
    {
        DialogResult = DialogResult.Cancel;
        Close();
    }

    private static Rectangle Norm(Point a, Point b) => Rectangle.FromLTRB(
        Math.Min(a.X, b.X), Math.Min(a.Y, b.Y),
        Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        // Dica no topo central.
        using (var f = new Font("Segoe UI Semibold", 12f))
        {
            var size = g.MeasureString(_hint, f);
            var bg = new RectangleF((Width - size.Width) / 2 - 14, 14, size.Width + 28, size.Height + 12);
            using (var bb = new SolidBrush(Color.FromArgb(200, 15, 18, 26)))
                g.FillRectangle(bb, bg);
            using (var tb = new SolidBrush(Color.White))
                g.DrawString(_hint, f, tb, bg.X + 14, bg.Y + 6);
        }

        if (Mode == OverlayMode.Area)
        {
            PaintSelection(g, _rect);
        }
        else if (_hoverWindow.Width > 0)
        {
            PaintWindowHighlight(g, _hoverWindow);
        }
    }

    private void PaintSelection(Graphics g, Rectangle r)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        var local = new Rectangle(r.X - Left, r.Y - Top, r.Width, r.Height);
        // leve escurecido fora + borda dourada
        using (var pen = new Pen(Gold, 2f))
            g.DrawRectangle(pen, local.X, local.Y, local.Width - 1, local.Height - 1);
        using (var f = new Font("Segoe UI", 10f))
        {
            var txt = $"{r.Width} × {r.Height}";
            var sz = g.MeasureString(txt, f);
            var lx = Math.Min(local.Right - sz.Width - 6, local.X + local.Width - sz.Width - 6);
            var ly = local.Bottom - sz.Height - 6;
            if (ly < local.Y + 4) ly = local.Y + 4;
            using (var bb = new SolidBrush(Color.FromArgb(220, 15, 18, 26)))
                g.FillRectangle(bb, lx - 3, ly - 2, sz.Width + 6, sz.Height + 4);
            using (var tb = new SolidBrush(Gold))
                g.DrawString(txt, f, tb, lx, ly);
        }
    }

    private void PaintWindowHighlight(Graphics g, Rectangle wr)
    {
        var local = new Rectangle(wr.X - Left, wr.Y - Top, wr.Width, wr.Height);
        using (var pen = new Pen(Gold, 3f))
            g.DrawRectangle(pen, local.X + 1, local.Y + 1, local.Width - 2, local.Height - 2);
    }

    // ---------- detecção de janela sob o cursor ----------

    private static readonly HashSet<string> ShellClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
        "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow",
        "WindowsDashboard", "ForegroundStaging"
    };

    private static readonly uint MyPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

    public static Rectangle WindowAt(Point pt)
    {
        var best = Rectangle.Empty;
        Native.EnumWindows((h, _) =>
        {
            try
            {
                if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
                Native.GetWindowThreadProcessId(h, out var pid);
                if (pid == MyPid) return true;
                if (Native.DwmGetWindowAttribute(h, Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                    return true;
                var cls = ClassName(h);
                if (ShellClasses.Contains(cls)) return true;
                if (!Native.GetWindowRect(h, out var rc)) return true;
                var r = new Rectangle(rc.Left, rc.Top, rc.Width, rc.Height);
                if (r.Width < 20 || r.Height < 20) return true;
                // ponto dentro do retângulo (inset 4px nas bordas para não pegar borda fina)
                if (pt.X < r.Left + 4 || pt.X > r.Right - 4 || pt.Y < r.Top + 4 || pt.Y > r.Bottom - 4)
                    return true;
                // janela que contém o ponto: fica com a primeira (topmost) — EnumWindows já vem em Z-order.
                best = r;
                return false; // para a enumeração: achou a do topo
            }
            catch { return true; }
        }, IntPtr.Zero);
        return best;
    }

    private static string ClassName(IntPtr h)
    {
        var sb = new StringBuilder(256);
        GetClassName(h, sb, sb.Capacity);
        return sb.ToString();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
}
