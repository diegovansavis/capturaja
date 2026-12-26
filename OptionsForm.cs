using System;
using System.Drawing;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>
/// Cartão flutuante com as 4 ações: área, janela, tela inteira e gravar.
/// Abre no centro da tela do mouse; Esc ou clique fora fecha.
/// </summary>
internal sealed class OptionsForm : Form
{
    private static readonly Color Bg = Color.FromArgb(24, 30, 46);
    private static readonly Color BtnBg = Color.FromArgb(45, 54, 78);
    private static readonly Color Gold = Color.FromArgb(245, 190, 60);
    private static readonly Color Red = Color.FromArgb(214, 69, 69);

    public OptionsForm()
    {
        Text = Program.AppName;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Bg;
        ForeColor = Color.White;
        ClientSize = new Size(360, 340);

        // Centraliza na tela onde está o mouse.
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);

        Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(70, 84, 120), 1);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };

        var title = new Label
        {
            Text = "O que capturar?",
            Font = new Font("Segoe UI Semibold", 15f),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(24, 18)
        };
        Controls.Add(title);

        var hint = new Label
        {
            Text = "Print Screen e Win+Shift+S abrem esta tela",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Color.FromArgb(150, 160, 190),
            AutoSize = true,
            Location = new Point(24, 52)
        };
        Controls.Add(hint);

        AddButton("Selecionar área", 24, 84, Gold, (_, _) => Run(() => CaptureFlow.CaptureArea()));
        AddButton("Selecionar janela", 24, 138, BtnBg, (_, _) => Run(() => CaptureFlow.CaptureWindow()));
        AddButton("Tela inteira", 24, 192, BtnBg, (_, _) => Run(CaptureFlow.CaptureFull));
        AddButton("Gravar tela", 24, 252, Red, (_, _) => Run(() => new RecordingForm().ShowDialog()));
    }

    private void AddButton(string text, int x, int y, Color back, EventHandler onClick)
    {
        var b = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(312, 46),
            FlatStyle = FlatStyle.Flat,
            BackColor = back,
            ForeColor = back == Gold ? Color.FromArgb(20, 20, 20) : Color.White,
            Font = new Font("Segoe UI Semibold", 11f),
            Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(back, 0.12f);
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

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
