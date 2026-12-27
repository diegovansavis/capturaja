using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>
/// Cartão flutuante com as 4 ações: área, janela, tela inteira e gravar.
/// Visual executivo: cartão arredondado, ícone sempre visível e botões pílula.
/// Abre no centro da tela do mouse; Esc ou clique fora fecha.
/// </summary>
internal sealed class OptionsForm : Form
{
    private const int CornerRadius = 18;

    public OptionsForm()
    {
        Text = Program.AppName;
        Icon = Program.AppIcon;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = UiTheme.Bg;
        ForeColor = Color.White;
        ClientSize = new Size(380, 356);

        // Centraliza na tela onde está o mouse.
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
        UiTheme.ApplyRoundedRegion(this, CornerRadius);

        var icon = new PictureBox
        {
            Image = Program.AppIcon.ToBitmap(),
            SizeMode = PictureBoxSizeMode.Zoom,
            Location = new Point(ClientSize.Width - 28 - 40, 20),
            Size = new Size(40, 40),
            BackColor = Color.Transparent
        };
        Controls.Add(icon);

        var title = new Label
        {
            Text = "O que capturar?",
            Font = new Font("Segoe UI Semibold", 16f),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(28, 22)
        };
        Controls.Add(title);

        var hint = new Label
        {
            Text = "Print Screen e Win+Shift+S abrem esta tela",
            Font = new Font("Segoe UI", 9f),
            ForeColor = UiTheme.TextDim,
            AutoSize = true,
            Location = new Point(28, 58)
        };
        Controls.Add(hint);

        AddButton("Selecionar área", 92, UiTheme.Gold, (_, _) => Run(() => CaptureFlow.CaptureArea()));
        AddButton("Selecionar janela", 154, UiTheme.BtnBg, (_, _) => Run(() => CaptureFlow.CaptureWindow()));
        AddButton("Tela inteira", 216, UiTheme.BtnBg, (_, _) => Run(CaptureFlow.CaptureFull));
        AddButton("Gravar tela", 278, UiTheme.Red, (_, _) => Run(() => new RecordingForm().ShowDialog()));
    }

    private void AddButton(string text, int y, Color back, EventHandler onClick)
    {
        var b = new RoundButton
        {
            Text = text,
            Location = new Point(28, y),
            Size = new Size(324, 50),
            BackColor = back,
            ForeColor = back == UiTheme.Gold ? UiTheme.TextDark : Color.White,
            Font = new Font("Segoe UI Semibold", 11.5f)
        };
        b.Click += (_, e) => { Hide(); onClick(this, e); Close(); };
        Controls.Add(b);
    }

    private void Run(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            Program.Log("Erro na ação das opções: " + ex);
            MessageBox.Show("Não deu para concluir:\n" + ex.Message, Program.AppName);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(UiTheme.Border, 1f);
        using var path = UiTheme.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius);
        e.Graphics.DrawPath(pen, path);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
