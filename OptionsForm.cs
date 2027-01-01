using System;
using System.Drawing;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>
/// Cartão flutuante com as 4 ações: área, janela, tela inteira e gravar.
/// Visual executivo: cartão arredondado, ícones, botões pílula e botão X.
/// Abre no centro da tela do mouse; Esc, X ou clique fora fecha.
/// </summary>
internal sealed class OptionsForm : CardForm
{
    private const int MarginX = 24;
    private const int ButtonW = 420 - MarginX * 2;

    public OptionsForm()
    {
        Text = Program.AppName;
        Icon = Program.AppIcon;
        CornerRadius = 22;
        ClientSize = new Size(420, 378);

        // Centraliza na tela onde está o mouse.
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);

        UiTheme.AddCardHeader(this, "O que capturar?", "Print Screen e Win+Shift+S abrem esta janela", Close);

        AddButton("Selecionar área", PillIcon.Area, 86, UiTheme.Gold, UiTheme.TextDark,
            () => CaptureFlow.CaptureArea());
        AddButton("Selecionar janela", PillIcon.Window, 156, UiTheme.BtnBg, Color.White,
            () => CaptureFlow.CaptureWindow());
        AddButton("Tela inteira", PillIcon.Monitor, 226, UiTheme.BtnBg, Color.White,
            () => CaptureFlow.CaptureFull());
        AddButton("Gravar tela", PillIcon.Record, 296, UiTheme.Red, Color.White,
            () =>
            {
                // Pela bandeja, para valer o bloqueio de gravação/atualização em andamento.
                if (TrayApp.Current != null) TrayApp.Current.StartRecording();
                else Program.LogError("Gravar tela sem bandeja ativa.");
            });
    }

    private void AddButton(string text, PillIcon icon, int y, Color back, Color fore, Action action)
    {
        var b = UiTheme.PillButton(text, icon, new Rectangle(MarginX, y, ButtonW, 58), back, fore);
        b.Click += (_, _) =>
        {
            Hide();
            Run(action);
            Close();
        };
        Controls.Add(b);
    }

    private void Run(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            Program.LogError("Erro na ação das opções", ex);
            MessageBox.Show("Não deu para concluir:\n" + ex.Message, Program.AppName);
        }
    }

    private bool _activated;

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        _activated = true;
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (_activated && Visible) Close();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
