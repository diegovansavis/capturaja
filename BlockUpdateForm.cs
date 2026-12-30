using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>
/// Atualização automática silenciosa: baixa e instala sozinho, sem clique,
/// mostra só o progresso e reabre o app no fim. Não tem botão "Depois".
/// </summary>
internal sealed class BlockUpdateForm : CardForm
{
    private const int MarginX = 24;
    private const int ContentW = 432;
    private readonly UpdateInfo _info;
    private readonly PillProgress _bar = new();
    private readonly Label _status;
    private readonly RoundButton _retry;
    private bool _working;

    public BlockUpdateForm(UpdateInfo info)
    {
        _info = info;
        Text = "Atualizando o CapturaJá";
        Icon = Program.AppIcon;
        CornerRadius = 22;
        ForceActivate = false; // não roubar o foco de quem está digitando

        bool hasNotes = info.Notes.Count > 0;
        int barY = hasNotes ? 198 : 88;
        int statusY = barY + 24;
        int retryY = statusY + 50;
        int clientH = retryY + 48 + 22;
        ClientSize = new Size(ContentW + MarginX * 2, clientH);

        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
        TopMost = true;

        string ver = $"{info.Version.Major}.{info.Version.Minor}.{info.Version.Build}";
        UiTheme.AddCardHeader(this, "Atualizando o CapturaJá",
            $"Versão {ver} — baixa e instala sozinho, sem precisar fazer nada", null);

        if (hasNotes)
        {
            // O que mudou nesta versão, numerado e resumido; rola se ficar maior que a área.
            var notes = new TextBox
            {
                Text = string.Join(Environment.NewLine, info.Notes),
                Multiline = true,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = UiTheme.BgDeep,
                ForeColor = Color.FromArgb(215, 223, 240),
                Font = new Font("Segoe UI", 9f),
                Location = new Point(MarginX, 70),
                Size = new Size(ContentW, 112),
                WordWrap = true,
                ScrollBars = ScrollBars.Vertical,
                TabStop = false
            };
            Controls.Add(notes);
        }

        _bar.Location = new Point(MarginX, barY);
        _bar.Size = new Size(ContentW, 12);
        _bar.BackColor = UiTheme.Bg;
        Controls.Add(_bar);

        _status = new Label
        {
            Text = "Preparando atualização...",
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = UiTheme.TextDim,
            AutoSize = false,
            Location = new Point(MarginX, statusY),
            Size = new Size(ContentW, 40),
            BackColor = Color.Transparent
        };
        Controls.Add(_status);

        _retry = UiTheme.PillButton("Tentar de novo", PillIcon.None, new Rectangle(MarginX, retryY, ContentW, 48),
            UiTheme.Gold, UiTheme.TextDark, centerContent: true);
        _retry.Visible = false;
        _retry.Click += async (_, _) => await RunUpdate();
        Controls.Add(_retry);

        Shown += async (_, _) => await RunUpdate();
    }

    private async Task RunUpdate()
    {
        if (_working) return;
        _working = true;
        _retry.Visible = false;
        _status.ForeColor = UiTheme.TextDim;
        _status.Text = "Baixando atualização...";
        _bar.Value = 0;
        // Marca a tentativa já no começo: se falhar, a verificação automática não fica repetindo em loop.
        string triedKey = UpdateService.CurrentVersionText + "->" + _info.Tag;
        UpdateService.MarkTried(triedKey);
        try
        {
            var progress = new Progress<(long Done, long Total)>(p =>
            {
                long total = p.Total > 0 ? p.Total : _info.TotalSize;
                int pct = total > 0 ? (int)Math.Clamp(p.Done * 100 / total, 0, 100) : 0;
                _bar.Value = pct;
                _status.Text = $"Baixando... {p.Done / 1048576} MB de {Math.Max(total, p.Done) / 1048576} MB ({pct}%)";
            });
            string setup = await UpdateService.DownloadAsync(_info, progress);
            _bar.Value = 100;
            _status.Text = "Instalando e reabrindo o app...";
            UpdateService.LaunchSilentInstall(setup);
            await Task.Delay(500);
            Application.Exit();
            Environment.Exit(0);
        }
        catch (Exception ex)
        {
            Program.LogError("Falha na atualização", ex);
            _status.ForeColor = Color.FromArgb(255, 130, 130);
            _status.Text = "Não consegui atualizar: " + ex.Message;
            _retry.Visible = true;
            _working = false;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Enquanto baixa/instala não fecha; se falhou, deixa fechar e tentar depois.
        if (_working && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            return;
        }
        base.OnFormClosing(e);
    }
}
