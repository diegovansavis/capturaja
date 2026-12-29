using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>Ícones vetoriais desenhados pelo próprio app (sem depender de fonte).</summary>
internal enum PillIcon
{
    None,
    Area,
    Window,
    Monitor,
    Record,
    Stop,
    Copy,
    Save,
    Close,
    Play,
    Folder,
    Trash
}

/// <summary>
/// Tema visual executivo do CapturaJá: cores, botão pílula, ícones e cartões arredondados.
/// Um acento por tela (dourado para ação, vermelho só para gravar/parar).
/// </summary>
internal static class UiTheme
{
    public static readonly Color Bg = Color.FromArgb(24, 30, 46);
    public static readonly Color BgDeep = Color.FromArgb(20, 24, 34);
    public static readonly Color BtnBg = Color.FromArgb(45, 54, 78);
    public static readonly Color CloseBg = Color.FromArgb(36, 44, 66);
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

    private static GraphicsPath RoundedRectF(float x, float y, float w, float h, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(w, h));
        var path = new GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Aplica cantos arredondados na janela (usar só em form sem borda/título).</summary>
    public static void ApplyRoundedRegion(Form f, int radius)
    {
        if (f.Width <= 0 || f.Height <= 0) return;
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

    /// <summary>Ícone vetorial simples, centralizado na área informada.</summary>
    public static void DrawIcon(Graphics g, PillIcon icon, RectangleF box, Color color)
    {
        if (icon == PillIcon.None) return;
        float s = Math.Min(box.Width, box.Height) / 20f;
        float ox = box.X + (box.Width - 20f * s) / 2f;
        float oy = box.Y + (box.Height - 20f * s) / 2f;
        float PX(float x) => ox + x * s;
        float PY(float y) => oy + y * s;

        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(color, Math.Max(1.5f, 1.9f * s))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        using var brush = new SolidBrush(color);

        switch (icon)
        {
            case PillIcon.Close:
                g.DrawLine(pen, PX(5.5f), PY(5.5f), PX(14.5f), PY(14.5f));
                g.DrawLine(pen, PX(14.5f), PY(5.5f), PX(5.5f), PY(14.5f));
                break;
            case PillIcon.Area:
                g.DrawLines(pen, new[] { new PointF(PX(3), PY(8)), new PointF(PX(3), PY(3)), new PointF(PX(8), PY(3)) });
                g.DrawLines(pen, new[] { new PointF(PX(12), PY(3)), new PointF(PX(17), PY(3)), new PointF(PX(17), PY(8)) });
                g.DrawLines(pen, new[] { new PointF(PX(17), PY(12)), new PointF(PX(17), PY(17)), new PointF(PX(12), PY(17)) });
                g.DrawLines(pen, new[] { new PointF(PX(8), PY(17)), new PointF(PX(3), PY(17)), new PointF(PX(3), PY(12)) });
                break;
            case PillIcon.Window:
                using (var p = RoundedRectF(PX(3), PY(4), 14 * s, 12 * s, 2.5f * s))
                    g.DrawPath(pen, p);
                g.DrawLine(pen, PX(3), PY(8), PX(17), PY(8));
                g.FillEllipse(brush, PX(5.2f), PY(5.5f), 1.7f * s, 1.7f * s);
                g.FillEllipse(brush, PX(7.8f), PY(5.5f), 1.7f * s, 1.7f * s);
                break;
            case PillIcon.Monitor:
                using (var p = RoundedRectF(PX(2.5f), PY(4), 15 * s, 10 * s, 2 * s))
                    g.DrawPath(pen, p);
                g.DrawLine(pen, PX(10), PY(14), PX(10), PY(16.5f));
                g.DrawLine(pen, PX(6.5f), PY(16.5f), PX(13.5f), PY(16.5f));
                break;
            case PillIcon.Record:
                g.FillEllipse(brush, PX(4.8f), PY(4.8f), 10.4f * s, 10.4f * s);
                break;
            case PillIcon.Stop:
                using (var p = RoundedRectF(PX(5.5f), PY(5.5f), 9 * s, 9 * s, 2 * s))
                    g.FillPath(brush, p);
                break;
            case PillIcon.Copy:
                using (var p = RoundedRectF(PX(7), PY(3.5f), 9.5f * s, 11 * s, 2 * s))
                    g.DrawPath(pen, p);
                using (var p = RoundedRectF(PX(3.5f), PY(6.5f), 9.5f * s, 11 * s, 2 * s))
                    g.DrawPath(pen, p);
                break;
            case PillIcon.Save:
                g.DrawLine(pen, PX(10), PY(3), PX(10), PY(12.5f));
                g.DrawLines(pen, new[] { new PointF(PX(6.5f), PY(9)), new PointF(PX(10), PY(12.5f)), new PointF(PX(13.5f), PY(9)) });
                g.DrawLines(pen, new[] { new PointF(PX(4), PY(13.5f)), new PointF(PX(4), PY(16.5f)), new PointF(PX(16), PY(16.5f)), new PointF(PX(16), PY(13.5f)) });
                break;
            case PillIcon.Play:
                g.FillPolygon(brush, new[] { new PointF(PX(6.5f), PY(4.5f)), new PointF(PX(15.5f), PY(10)), new PointF(PX(6.5f), PY(15.5f)) });
                break;
            case PillIcon.Folder:
                g.DrawLines(pen, new[]
                {
                    new PointF(PX(3), PY(16)), new PointF(PX(3), PY(5.5f)), new PointF(PX(8), PY(5.5f)),
                    new PointF(PX(10), PY(8)), new PointF(PX(17), PY(8)), new PointF(PX(17), PY(16)),
                    new PointF(PX(3), PY(16))
                });
                break;
            case PillIcon.Trash:
                g.DrawLine(pen, PX(4.5f), PY(6.5f), PX(15.5f), PY(6.5f));
                g.DrawLine(pen, PX(8f), PY(4f), PX(12f), PY(4f));
                g.DrawLines(pen, new[]
                {
                    new PointF(PX(6.5f), PY(6.5f)), new PointF(PX(7.4f), PY(16.5f)),
                    new PointF(PX(12.6f), PY(16.5f)), new PointF(PX(13.5f), PY(6.5f))
                });
                g.DrawLine(pen, PX(9f), PY(9.3f), PX(9.3f), PY(13.8f));
                g.DrawLine(pen, PX(11f), PY(9.3f), PX(10.7f), PY(13.8f));
                break;
        }
        g.Restore(state);
    }

    /// <summary>Cria um botão pílula já no padrão executivo.</summary>
    public static RoundButton PillButton(string text, PillIcon icon, Rectangle bounds,
        Color back, Color fore, bool centerContent = false, float fontSize = 11f)
    {
        return new RoundButton
        {
            Text = text,
            Icon = icon,
            IconSize = 20,
            CenterContent = centerContent,
            Location = bounds.Location,
            Size = bounds.Size,
            BackColor = back,
            ForeColor = fore,
            Font = new Font("Segoe UI Semibold", fontSize),
            AccessibleName = text
        };
    }

    /// <summary>
    /// Cabeçalho padrão dos cartões: ícone do app, título, subtítulo e botão X opcional.
    /// É arrastável junto com a janela.
    /// </summary>
    public static void AddCardHeader(Form form, string title, string subtitle, Action? onClose)
    {
        var icon = new PictureBox
        {
            Image = Program.AppIcon.ToBitmap(),
            SizeMode = PictureBoxSizeMode.Zoom,
            Location = new Point(24, 18),
            Size = new Size(36, 36),
            BackColor = Color.Transparent
        };
        var titleLbl = new Label
        {
            Text = title,
            Font = new Font("Segoe UI Semibold", 15.5f),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(72, 13),
            BackColor = Color.Transparent
        };
        var subLbl = new Label
        {
            Text = subtitle,
            Font = new Font("Segoe UI", 9f),
            ForeColor = TextDim,
            AutoSize = true,
            Location = new Point(73, 42),
            BackColor = Color.Transparent
        };
        form.Controls.Add(icon);
        form.Controls.Add(titleLbl);
        form.Controls.Add(subLbl);
        if (form is CardForm card)
        {
            card.EnableDragFrom(icon, titleLbl, subLbl);
            card.EnableDragFrom(form);
        }

        if (onClose != null)
        {
            var close = new RoundButton
            {
                Text = "",
                Icon = PillIcon.Close,
                IconSize = 15,
                CenterContent = true,
                Size = new Size(36, 36),
                Location = new Point(form.ClientSize.Width - 24 - 36 - (form.Width - form.ClientSize.Width), 16),
                BackColor = CloseBg,
                ForeColor = Color.FromArgb(215, 223, 240),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                AccessibleName = "Fechar"
            };
            close.Click += (_, _) => onClose();
            form.Controls.Add(close);
            var tip = new ToolTip();
            tip.SetToolTip(close, "Fechar (Esc)");
            form.FormClosed += (_, _) => tip.Dispose();
        }
    }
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

    /// <summary>Ícone vetorial opcional desenhado dentro do botão.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public PillIcon Icon { get; set; } = PillIcon.None;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int IconSize { get; set; } = 20;

    /// <summary>true centraliza ícone+texto; false alinha à esquerda com recuo.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool CenterContent { get; set; }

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

        var textSize = string.IsNullOrEmpty(Text)
            ? Size.Empty
            : TextRenderer.MeasureText(g, Text, Font, new Size(10000, 10000),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

        int iconSize = Icon != PillIcon.None ? IconSize : 0;
        int gap = iconSize > 0 && textSize.Width > 0 ? 10 : 0;
        int total = iconSize + gap + textSize.Width;
        int startX = CenterContent ? Math.Max(4, (Width - total) / 2) : 20;

        if (iconSize > 0)
        {
            int iconY = (Height - iconSize) / 2;
            UiTheme.DrawIcon(g, Icon, new RectangleF(startX, iconY, iconSize, iconSize), fore);
        }

        if (textSize.Width > 0)
        {
            int textX = startX + iconSize + gap;
            int rightPad = CenterContent ? 0 : 16;
            var textRect = new Rectangle(textX, 0, Math.Max(4, Width - textX - rightPad), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }
}

/// <summary>Barra de progresso em pílula, no visual do tema.</summary>
internal sealed class PillProgress : Control
{
    private int _value;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set
        {
            int v = Math.Clamp(value, 0, 100);
            if (v == _value) return;
            _value = v;
            Invalidate();
        }
    }

    public PillProgress()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = UiTheme.Bg;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);
        var track = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = UiTheme.RoundedRect(track, Height / 2))
        using (var b = new SolidBrush(Color.FromArgb(42, 50, 72)))
            g.FillPath(b, path);

        int w = Width * _value / 100;
        if (w > 0)
        {
            int fillW = Math.Max(Height, w);
            var fill = new Rectangle(0, 0, Math.Min(fillW, Width) - 1, Height - 1);
            using var path = UiTheme.RoundedRect(fill, Height / 2);
            using var b = new SolidBrush(UiTheme.Gold);
            g.FillPath(b, path);
        }
    }
}
