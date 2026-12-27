using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>
/// Janela-cartão sem borda padrão: cantos arredondados, contorno fino,
/// sombra discreta e arraste pelo cabeçalho (ou fundo).
/// </summary>
internal class CardForm : Form
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 20;

    /// <summary>Ao abrir, traz o cartão para a frente e para o foco do teclado.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ForceActivate { get; set; } = true;

    public CardForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = UiTheme.Bg;
        ForeColor = Color.White;
        DoubleBuffered = true;
        Font = new Font("Segoe UI", 9.5f);
        AutoScaleMode = AutoScaleMode.None;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (ForceActivate) Native.ForceForeground(this);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW: sombra discreta
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        UiTheme.ApplyRoundedRegion(this, CornerRadius);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (IsHandleCreated && Width > 0 && Height > 0)
            UiTheme.ApplyRoundedRegion(this, CornerRadius);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(UiTheme.Border, 1f);
        using var path = UiTheme.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius);
        e.Graphics.DrawPath(pen, path);
    }

    /// <summary>Permite arrastar a janela segurando o controle informado.</summary>
    public void EnableDragFrom(params Control[] controls)
    {
        foreach (var c in controls)
        {
            c.MouseDown += (_, me) =>
            {
                if (me.Button == MouseButtons.Left) BeginDrag();
            };
        }
    }

    private void BeginDrag()
    {
        Native.ReleaseCapture();
        Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); // WM_NCLBUTTONDOWN, HTCAPTION
    }
}
