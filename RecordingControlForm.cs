using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>
/// Controle pequeno que fica na tela durante a gravação: mostra o tempo decorrido e o botão Parar.
/// A janela é excluída da captura (WDA_EXCLUDEFROMCAPTURE) quando o Windows suporta.
/// Fechar/ocultar este controle não para a gravação: só o botão Parar ou o menu da bandeja param.
/// </summary>
internal sealed class RecordingControlForm : CardForm
{
    private readonly Panel _dot;
    private readonly Label _time;
    private readonly RoundButton _stopBtn;
    private readonly RoundButton _hideBtn;

    /// <summary>Libera o fechamento de verdade (usado pelo gravador ao finalizar).</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool AllowClose { get; set; }

    public event Action? StopRequested;
    public event Action? HiddenByUser;

    public RecordingControlForm()
    {
        Text = "Controle de gravação - " + Program.AppName;
        Icon = Program.AppIcon;
        CornerRadius = 26;
        ClientSize = new Size(236, 52);
        ForceActivate = false;

        _dot = new Panel
        {
            Location = new Point(14, 21),
            Size = new Size(10, 10),
            BackColor = Color.Transparent
        };
        _dot.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var b = new SolidBrush(Color.FromArgb(255, 105, 105));
            e.Graphics.FillEllipse(b, 0, 0, 9, 9);
        };
        Controls.Add(_dot);

        _time = new Label
        {
            Text = "00:00",
            Font = new Font("Segoe UI Semibold", 11f),
            ForeColor = Color.White,
            AutoSize = false,
            Location = new Point(30, 0),
            Size = new Size(74, 52),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent
        };
        Controls.Add(_time);

        _stopBtn = UiTheme.PillButton("Parar", PillIcon.Stop, new Rectangle(108, 7, 88, 38),
            UiTheme.Red, Color.White, centerContent: true, fontSize: 10.5f);
        _stopBtn.IconSize = 16;
        _stopBtn.Click += (_, _) => StopRequested?.Invoke();
        Controls.Add(_stopBtn);

        _hideBtn = UiTheme.PillButton("", PillIcon.Close, new Rectangle(202, 12, 28, 28),
            UiTheme.CloseBg, Color.FromArgb(215, 223, 240), centerContent: true, fontSize: 9f);
        _hideBtn.IconSize = 13;
        _hideBtn.AccessibleName = "Ocultar controle";
        _hideBtn.Click += (_, _) => HideByUser();
        Controls.Add(_hideBtn);

        var tip = new ToolTip();
        tip.SetToolTip(_hideBtn, "Ocultar controle (a gravação continua)");
        FormClosed += (_, _) => tip.Dispose();

        EnableDragFrom(this, _dot, _time);
    }

    protected override bool ShowWithoutActivation => true;

    public void SetElapsed(TimeSpan elapsed)
    {
        string t = elapsed.TotalHours >= 1
            ? elapsed.ToString(@"hh\:mm\:ss")
            : elapsed.ToString(@"mm\:ss");
        if (_time.Text != t) _time.Text = t;
    }

    public void SetFinalizing()
    {
        _stopBtn.Enabled = false;
        _hideBtn.Enabled = false;
    }

    private void HideByUser()
    {
        Hide();
        HiddenByUser?.Invoke();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!AllowClose)
        {
            // Fechar o controle nunca para nem perde a gravação: só esconde.
            e.Cancel = true;
            if (e.CloseReason == CloseReason.UserClosing) HideByUser();
            return;
        }
        base.OnFormClosing(e);
    }
}
