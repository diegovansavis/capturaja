using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CapturaJa;

/// <summary>Fluxos de captura: área, janela e tela inteira.</summary>
internal static class CaptureFlow
{
    public static async void CaptureArea()
    {
        try
        {
            Rectangle r;
            using (var ov = new SelectionOverlay(OverlayMode.Area))
            {
                if (ov.ShowDialog() != DialogResult.OK) return;
                r = ov.Result;
            }
            await Task.Delay(180); // espera o véu sumir da tela
            var bmp = Capture(r);
            if (bmp != null) ShowResult(bmp);
        }
        catch (Exception ex) { Program.LogError("Erro na captura por área", ex); }
    }

    public static async void CaptureWindow()
    {
        try
        {
            Rectangle r;
            using (var ov = new SelectionOverlay(OverlayMode.Window))
            {
                if (ov.ShowDialog() != DialogResult.OK) return;
                r = ov.Result;
            }
            await Task.Delay(180);
            var bmp = Capture(r);
            if (bmp != null) ShowResult(bmp);
        }
        catch (Exception ex) { Program.LogError("Erro na captura de janela", ex); }
    }

    public static async void CaptureFull()
    {
        try
        {
            // A janela de opções já foi escondida (Hide): espera ela sumir da tela.
            await Task.Delay(180);
            var bounds = SelectionOverlay.VirtualScreen();
            var bmp = Capture(bounds);
            if (bmp != null) ShowResult(bmp);
        }
        catch (Exception ex) { Program.LogError("Erro na captura de tela inteira", ex); }
    }

    private static Bitmap? Capture(Rectangle r)
    {
        try
        {
            if (r.Width <= 0 || r.Height <= 0) return null;
            var bmp = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(r.X, r.Y, 0, 0, r.Size, CopyPixelOperation.SourceCopy);
            }
            return bmp;
        }
        catch (Exception ex)
        {
            Program.LogError("Falha ao capturar tela", ex);
            MessageBox.Show("Não consegui capturar a tela.\n" + ex.Message, Program.AppName);
            return null;
        }
    }

    private static void ShowResult(Bitmap bmp)
    {
        try
        {
            using var f = new ResultForm(bmp);
            f.ShowDialog();
        }
        catch (Exception ex)
        {
            Program.LogError("Falha ao mostrar resultado", ex);
            MessageBox.Show("Imagem capturada, mas a janela de resultado falhou:\n" + ex.Message, Program.AppName);
        }
        finally
        {
            bmp.Dispose();
        }
    }
}
