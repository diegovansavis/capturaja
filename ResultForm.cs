using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>
/// Janela de resultado da captura: pré-visualização + Copiar / Salvar / Fechar.
/// A imagem já vai copiada para a área de transferência ao abrir.
/// </summary>
internal sealed class ResultForm : Form
{
    private static readonly Color Bg = Color.FromArgb(24, 30, 46);
    private static readonly Color BtnBg = Color.FromArgb(45, 54, 78);
    private static readonly Color Gold = Color.FromArgb(245, 190, 60);

    private readonly Bitmap _image;
    private readonly PictureBox _preview;
    private readonly Label _status;
    private Button? _saveBtn;

    public ResultForm(Bitmap image)
    {
        _image = image;
        Text = Program.AppName;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Bg;
        ForeColor = Color.White;

        // Tamanho proporcional à tela, mantendo a imagem inteira visível.
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        int maxW = Math.Min(wa.Width - 60, 980);
        int maxH = Math.Min(wa.Height - 160, 640);
        double scale = Math.Min(1.0, Math.Min((double)maxW / image.Width, (double)maxH / image.Height));
        int pw = Math.Max(80, (int)(image.Width * scale));
        int ph = Math.Max(60, (int)(image.Height * scale));
        ClientSize = new Size(Math.Max(pw, 360) + 24, ph + 130);

        _preview = new PictureBox
        {
            Image = image,
            SizeMode = PictureBoxSizeMode.Zoom,
            Location = new Point(12, 12),
            Size = new Size(pw, ph),
            BackColor = Color.FromArgb(12, 14, 20)
        };
        Controls.Add(_preview);

        _status = new Label
        {
            Text = "",
            Font = new Font("Segoe UI", 9f),
            ForeColor = Color.FromArgb(150, 160, 190),
            AutoSize = true,
            Location = new Point(16, ph + 22)
        };
        Controls.Add(_status);

        int y = ph + 52;
        var copy = MakeButton("Copiar", 16, y, BtnBg);
        copy.Click += (_, _) => CopyToClipboard();
        Controls.Add(copy);

        _saveBtn = MakeButton("Salvar imagem", 16 + 150, y, Gold);
        _saveBtn.ForeColor = Color.FromArgb(20, 20, 20);
        _saveBtn.Click += (_, _) => SaveImage();
        Controls.Add(_saveBtn);

        var close = MakeButton("Fechar", ClientSize.Width - 16 - 110, y, BtnBg);
        close.Click += (_, _) => Close();
        Controls.Add(close);

        Shown += (_, _) => CopyToClipboard(silent: true);
    }

    private Button MakeButton(string text, int x, int y, Color back)
    {
        var b = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(134, 44),
            FlatStyle = FlatStyle.Flat,
            BackColor = back,
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 10.5f),
            Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(back, 0.12f);
        return b;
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
            Program.Log("Falha ao copiar imagem: " + ex.Message);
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
            Program.Log("Imagem salva: " + dlg.FileName);
        }
        catch (Exception ex)
        {
            Program.Log("Falha ao salvar imagem: " + ex);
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
