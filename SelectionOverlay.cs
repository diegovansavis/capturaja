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
/// ou janela (clicar). Dica em pílula e botão X para cancelar; Esc e
/// botão direito também cancelam.
/// </summary>
internal sealed class SelectionOverlay : Form
{
    public OverlayMode Mode { get; }
    public Rectangle Result { get; private set; }

    private readonly Rectangle _virtualBounds;
    private readonly string _hint;
    private readonly Font _hintFont = new("Segoe UI Semibold", 11f);
    private readonly Font _badgeFont = new("Segoe UI Semibold", 9.5f);
    private Point _start;
    private Rectangle _rect;
    private bool _dragging;
    private Rectangle _hoverWindow;
    private Rectangle _pillRect;
    private Rectangle _closeRect;
    private bool _closeHover;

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
        Opacity = 0.55;
        Cursor = mode == OverlayMode.Area ? Cursors.Cross : Cursors.Arrow;
        DoubleBuffered = true;
        KeyPreview = true;

        ComputeLayout();

        MouseDown += OnMouseDown;
        MouseMove += OnMouseMove;
        MouseUp += OnMouseUp;
        MouseLeave += (_, _) => { if (_closeHover) { _closeHover = false; Invalidate(); } };
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Cancel(); };
    }

    private void ComputeLayout()
    {
        int tw = TextRenderer.MeasureText(_hint, _hintFont, new Size(4000, 100),
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        const int pillH = 40;
        const int gap = 10;
        int pillW = tw + 40;
        int total = pillW + gap + pillH;
        int x = Math.Max(12, (Width - total) / 2);
        const int y = 18;
        _pillRect = new Rectangle(x, y, pillW, pillH);
        _closeRect = new Rectangle(x + pillW + gap, y, pillH, pillH);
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
        if (_closeRect.Contains(e.Location)) { Cancel(); return; }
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
        bool overClose = _closeRect.Contains(e.Location);
        if (overClose != _closeHover)
        {
            _closeHover = overClose;
            Invalidate();
        }

        if (Mode == OverlayMode.Area && _dragging)
        {
            _rect = Norm(_start, Cursor.Position);
            Cursor = Cursors.Cross;
            Invalidate();
        }
        else if (Mode == OverlayMode.Window)
        {
            Cursor = overClose ? Cursors.Hand : Cursors.Arrow;
            var w = WindowAt(Cursor.Position);
            if (w != _hoverWindow)
            {
                _hoverWindow = w;
                Invalidate();
            }
        }
        else
        {
            Cursor = overClose ? Cursors.Hand : Cursors.Cross;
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

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Cancel(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        if (Mode == OverlayMode.Area)
        {
            PaintSelection(g, _rect);
        }
        else if (_hoverWindow.Width > 0)
        {
            PaintWindowHighlight(g, _hoverWindow);
        }

        PaintTopBar(g);
    }

    private void PaintTopBar(Graphics g)
    {
        // Dica em pílula.
        using (var path = UiTheme.RoundedRect(_pillRect, _pillRect.Height / 2))
        using (var fill = new SolidBrush(Color.FromArgb(240, 15, 18, 26)))
        using (var border = new Pen(Color.FromArgb(110, 245, 190, 60), 1f))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }
        TextRenderer.DrawText(g, _hint, _hintFont, _pillRect, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
            | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

        // Botão X (fechar/cancelar).
        using (var path = UiTheme.RoundedRect(_closeRect, _closeRect.Height / 2))
        using (var fill = new SolidBrush(_closeHover ? UiTheme.Red : Color.FromArgb(240, 26, 32, 46)))
        using (var border = new Pen(_closeHover ? Gold : UiTheme.Border, 1.2f))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }
        var iconRect = new RectangleF(_closeRect.X + 10, _closeRect.Y + 10, _closeRect.Width - 20, _closeRect.Height - 20);
        UiTheme.DrawIcon(g, PillIcon.Close, iconRect, _closeHover ? Color.White : Color.FromArgb(225, 230, 242));
    }

    private void PaintSelection(Graphics g, Rectangle r)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        var local = new Rectangle(r.X - Left, r.Y - Top, r.Width, r.Height);
        using (var tint = new SolidBrush(Color.FromArgb(24, 245, 190, 60)))
            g.FillRectangle(tint, local);
        using (var shadow = new Pen(Color.FromArgb(140, 10, 12, 18), 5f))
            g.DrawRectangle(shadow, local.X - 1, local.Y - 1, local.Width + 1, local.Height + 1);
        using (var pen = new Pen(Gold, 2f))
            g.DrawRectangle(pen, local.X, local.Y, local.Width - 1, local.Height - 1);
        PaintSizeBadge(g, $"{r.Width} × {r.Height}", local);
    }

    private void PaintSizeBadge(Graphics g, string txt, Rectangle local)
    {
        var sz = TextRenderer.MeasureText(g, txt, _badgeFont, new Size(2000, 100),
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        int bw = sz.Width + 20;
        int bh = 28;
        int bx = local.Right - bw - 8;
        int by = local.Bottom - bh - 8;
        if (bx < local.X + 4) bx = local.X + 4;
        if (by < local.Y + 4) by = local.Y + 4;
        var badge = new Rectangle(bx, by, bw, bh);
        using var path = UiTheme.RoundedRect(badge, bh / 2);
        using var fill = new SolidBrush(Color.FromArgb(235, 15, 18, 26));
        using var border = new Pen(Color.FromArgb(150, 245, 190, 60), 1f);
        g.FillPath(fill, path);
        g.DrawPath(border, path);
        TextRenderer.DrawText(g, txt, _badgeFont, badge, Gold,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
            | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }

    private void PaintWindowHighlight(Graphics g, Rectangle wr)
    {
        var local = new Rectangle(wr.X - Left, wr.Y - Top, wr.Width, wr.Height);
        using (var shadow = new Pen(Color.FromArgb(170, 10, 12, 18), 6f))
            g.DrawRectangle(shadow, local.X, local.Y, local.Width - 1, local.Height - 1);
        using (var pen = new Pen(Gold, 3f))
            g.DrawRectangle(pen, local.X + 1, local.Y + 1, local.Width - 3, local.Height - 3);
        var badgeLocal = new Rectangle(local.X + 6, local.Y + 6, Math.Max(local.Width - 12, 1), Math.Max(local.Height - 12, 1));
        PaintSizeBadge(g, $"{wr.Width} × {wr.Height}", badgeLocal);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hintFont.Dispose();
            _badgeFont.Dispose();
        }
        base.Dispose(disposing);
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
