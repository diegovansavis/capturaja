using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>
/// Tema visual executivo do CapturaJá: cores, botão pílula e cantos arredondados.
/// Um acento por tela (dourado para ação, vermelho só para gravar/parar).
/// </summary>
internal static class UiTheme
{
    public static readonly Color Bg = Color.FromArgb(24, 30, 46);
    public static readonly Color BgDeep = Color.FromArgb(20, 24, 34);
    public static readonly Color BtnBg = Color.FromArgb(45, 54, 78);
    public static readonly Color Gold = Color.FromArgb(245, 190, 60);
    public static readonly Color Red = Color.FromArgb(214, 69, 69);
    public static readonly Color Border = Color.FromArgb(70, 84, 120);
    public static readonly Color TextDim = Color.FromArgb(150, 160, 190);
    public static readonly Color TextDark = Color.FromArgb(20, 20, 20);

    public static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        int d = Math.Max(2, radius * 2);
        if (d > r.Height) d = r.Height;
        if (d > r.Width) d = r.Width;
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Aplica cantos arredondados na janela (usar só em form sem borda/título).</summary>
    public static void ApplyRoundedRegion(Form f, int radius)
    {
        using var path = RoundedRect(new Rectangle(0, 0, f.Width, f.Height), radius);
        var old = f.Region;
        f.Region = new Region(path);
        old?.Dispose();
    }

    public static Color Mix(Color a, Color b, float t)
        => Color.FromArgb(a.A,
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
}

/// <summary>
/// Botão pílula (cantos totalmente arredondados) desenhado sozinho,
/// com resposta visível ao passar e ao pressionar. BackColor = cor de fundo.
/// </summary>
internal sealed class RoundButton : Button
{
    /// <summary>Raio do canto. -1 = pílula completa (altura/2).</summary>
    [DefaultValue(-1)]
    public int Radius { get; set; } = -1;

    private bool _hover;
    private bool _down;

    public RoundButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        UseVisualStyleBackColor = false;
        TabStop = false;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var parentBg = Parent?.BackColor ?? UiTheme.Bg;
        g.Clear(parentBg);

        int radius = Radius > 0 ? Radius : Height / 2;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = UiTheme.RoundedRect(rect, radius);

        Color fill = BackColor;
        if (!Enabled) fill = UiTheme.Mix(fill, parentBg, 0.55f);
        else if (_down) fill = UiTheme.Mix(fill, Color.Black, 0.20f);
        else if (_hover) fill = UiTheme.Mix(fill, Color.White, 0.14f);

        using (var b = new SolidBrush(fill)) g.FillPath(b, path);

        var fore = Enabled ? ForeColor : UiTheme.Mix(ForeColor, parentBg, 0.5f);
        TextRenderer.DrawText(g, Text, Font, rect, fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
