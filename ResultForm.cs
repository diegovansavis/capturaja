using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>
/// Janela de resultado da captura: pré-visualização + Copiar / Salvar / Fechar.
/// A imagem já vai copiada para a área de transferência ao abrir.
/// </summary>
internal sealed class ResultForm : CardForm
{
    private const int MarginX = 24;
    private readonly Bitmap _image;
    private readonly PictureBox _preview;
    private readonly Label _status;

    public ResultForm(Bitmap image)
    {
        _image = image;
        Text = "Captura pronta - " + Program.AppName;
        Icon = Program.AppIcon;
        CornerRadius = 22;

        // Tamanho proporcional à tela, mantendo a imagem inteira visível.
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        int maxW = Math.Max(472, Math.Min(wa.Width - 160, 900));
        int maxH = Math.Max(160, Math.Min(wa.Height - 330, 520));
        double scale = Math.Min(1.0, Math.Min((double)maxW / image.Width, (double)maxH / image.Height));
        int pw = Math.Max(40, (int)(image.Width * scale));
        int ph = Math.Max(30, (int)(image.Height * scale));
        int contentW = Math.Min(maxW, Math.Max(pw, 472));
        int clientW = contentW + MarginX * 2;

        const int top = 82;
        int statusY = top + ph + 12;
        int btnY = statusY + 32;
        const int btnH = 50;
        int clientH = btnY + btnH + 24;
        ClientSize = new Size(clientW, clientH);
        Location = new Point(wa.X + (wa.Width - clientW) / 2, wa.Y + (wa.Height - clientH) / 2);

        UiTheme.AddCardHeader(this, "Captura pronta", "Revise, copie ou salve a imagem", Close);

        _preview = new PictureBox
        {
            Image = image,
            SizeMode = PictureBoxSizeMode.Zoom,
            Location = new Point((clientW - pw) / 2, top),
            Size = new Size(pw, ph),
            BackColor = Color.FromArgb(12, 14, 20),
            Region = new Region(UiTheme.RoundedRect(new Rectangle(0, 0, pw, ph), 10))
        };
        Controls.Add(_preview);

        _status = new Label
        {
            Text = "Imagem copiada para a área de transferência.",
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = UiTheme.TextDim,
            AutoSize = false,
            AutoEllipsis = true,
            Location = new Point(MarginX, statusY),
            Size = new Size(contentW, 22),
            TextAlign = ContentAlignment.MiddleLeft
        };
        Controls.Add(_status);

        int usable = contentW - 24;
        int wSmall = (int)Math.Round(usable * 0.28);
        int wSave = usable - wSmall * 2;

        var copy = UiTheme.PillButton("Copiar", PillIcon.Copy,
            new Rectangle(MarginX, btnY, wSmall, btnH), UiTheme.BtnBg, Color.White, centerContent: true);
        copy.Click += (_, _) => CopyToClipboard();
        Controls.Add(copy);

        var save = UiTheme.PillButton("Salvar imagem", PillIcon.Save,
            new Rectangle(MarginX + wSmall + 12, btnY, wSave, btnH), UiTheme.Gold, UiTheme.TextDark, centerContent: true);
        save.Click += (_, _) => SaveImage();
        Controls.Add(save);

        var close = UiTheme.PillButton("Fechar", PillIcon.Close,
            new Rectangle(MarginX + wSmall + 12 + wSave + 12, btnY, wSmall, btnH), UiTheme.BtnBg, Color.White, centerContent: true);
        close.Click += (_, _) => Close();
        Controls.Add(close);

        Shown += (_, _) => CopyToClipboard(silent: true);
    }

    private void CopyToClipboard(bool silent = false)
    {
        try
        {
            Clipboard.SetImage(_image);
            if (!silent) _status.Text = "Copiado!";
        }
        catch (Exception ex)
        {
            Program.LogError("Falha ao copiar imagem", ex);
            _status.Text = "Não consegui copiar.";
        }
    }

    private void SaveImage()
    {
        try
        {
            Directory.CreateDirectory(Program.PicturesDir);
            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var def = Path.Combine(Program.PicturesDir, "CapturaJa_" + stamp + ".png");
            using var dlg = new SaveFileDialog
            {
                Title = "Salvar imagem",
                Filter = "Imagem PNG (*.png)|*.png|Imagem JPEG (*.jpg)|*.jpg",
                FileName = Path.GetFileName(def),
                InitialDirectory = Program.PicturesDir
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            var ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
            var format = ext == ".jpg" || ext == ".jpeg"
                ? System.Drawing.Imaging.ImageFormat.Jpeg
                : System.Drawing.Imaging.ImageFormat.Png;
            _image.Save(dlg.FileName, format);
            _status.Text = "Salvo em " + dlg.FileName;
        }
        catch (Exception ex)
        {
            Program.LogError("Falha ao salvar imagem", ex);
            _status.Text = "Falha ao salvar: " + ex.Message;
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        _preview.Image = null; // não dispõe o bitmap original (dono é CaptureFlow)
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        if (keyData == (Keys.Control | Keys.C)) { CopyToClipboard(); return true; }
        if (keyData == Keys.S) { SaveImage(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
