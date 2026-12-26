using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>
/// Tela de bloqueio de atualização: sem "Depois", só "Atualizar agora".
/// Enquanto não atualizar, o app não libera o uso.
/// </summary>
internal sealed class BlockUpdateForm : Form
{
    private static readonly Color Bg = Color.FromArgb(20, 24, 34);
    private static readonly Color Gold = Color.FromArgb(245, 190, 60);

    private readonly UpdateInfo _info;
    private readonly Button _btn;
    private readonly Label _lbl;
    private readonly ProgressBar _bar;
    private bool _working;

    public BlockUpdateForm(UpdateInfo info)
    {
        _info = info;
        Text = "Atualização disponível";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ControlBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Bg;
        ForeColor = Color.White;
        ClientSize = new Size(460, 260);

        _lbl = new Label
        {
            Text = $"Chegou a versão {info.Version.Major}.{info.Version.Minor}.{info.Version.Build} do CapturaJá.\nAtualize para continuar usando.",
            Font = new Font("Segoe UI Semibold", 11.5f),
            ForeColor = Color.White,
            Location = new Point(24, 22),
            MaximumSize = new Size(412, 0)
        };
        Controls.Add(_lbl);

        _bar = new ProgressBar
        {
            Location = new Point(24, 96),
            Size = new Size(412, 10),
            Style = ProgressBarStyle.Continuous,
            Visible = false
        };
        Controls.Add(_bar);

        _btn = new Button
        {
            Text = "Atualizar agora",
            Location = new Point(24, 140),
            Size = new Size(412, 58),
            FlatStyle = FlatStyle.Flat,
            BackColor = Gold,
            ForeColor = Color.FromArgb(20, 20, 20),
            Font = new Font("Segoe UI Semibold", 15f),
            Cursor = Cursors.Hand
        };
        _btn.FlatAppearance.BorderSize = 0;
        _btn.FlatAppearance.MouseOverBackColor = ControlPaint.Light(Gold, 0.1f);
        _btn.Click += async (_, _) => await UpdateAsync();
        Controls.Add(_btn);
    }

    private async Task UpdateAsync()
    {
        if (_working) return;
        _working = true;
        _btn.Enabled = false;
        _btn.Text = "Baixando atualização...";
        _bar.Visible = true;
        string? setup = null;
        try
        {
            var progress = new Progress<(long Done, long Total)>(p =>
            {
                if (p.Total > 0)
                {
                    int pct = (int)Math.Min(100, p.Done * 100 / p.Total);
                    _bar.Value = Math.Min(100, pct);
                    _btn.Text = $"Baixando... {pct}%";
                }
            });
            setup = await UpdateService.DownloadAsync(_info, progress);
            _btn.Text = "Instalando...";
            Program.Log("Atualização baixada: " + setup);
            UpdateService.LaunchSilentInstall(setup);
            Program.Log("Atualizador agendado; app será fechado e reaberto.");
            // O instalador fecha este processo; se por algum motivo não fechar, sai mesmo assim.
            Application.Exit();
            Environment.Exit(0);
        }
        catch (Exception ex)
        {
            Program.Log("Falha na atualização: " + ex);
            _lbl.Text = "Não consegui atualizar:\n" + ex.Message + "\n\nVerifique a internet e tente de novo.";
            _btn.Text = "Tentar de novo";
            _btn.Enabled = true;
            _bar.Visible = false;
            _working = false;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Só fecha quando a atualização já foi disparada (_working fica true até o Exit).
        if (!_working && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true; // sem "Depois": bloqueia mesmo
            return;
        }
        base.OnFormClosing(e);
    }
}
