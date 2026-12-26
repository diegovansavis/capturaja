using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CapturaJa
{
    public class BlockUpdateForm : Form
    {
        private readonly string _url;
        private readonly string _newVersion;
        private Button _btn;
        private Label _lbl;
        private bool _working;

        public BlockUpdateForm(string url, string newVersion)
        {
            _url = url;
            _newVersion = newVersion;
            Text = "Atualização disponível";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ControlBox = false;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(440, 230);
            BackColor = Color.FromArgb(20, 20, 20);

            _lbl = new Label { Text = "Nova versão do CapturaJá disponível.\nAtualize para continuar.", ForeColor = Color.White, AutoSize = true, Location = new Point(20, 20), Font = new Font("Segoe UI", 12) };
            Controls.Add(_lbl);

            _btn = new Button { Text = "Atualizar agora", Location = new Point(20, 100), Size = new Size(400, 54), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(255, 215, 0), ForeColor = Color.Black, Font = new Font("Segoe UI", 14, FontStyle.Bold) };
            _btn.Click += async (s, e) => await UpdateAsync();
            Controls.Add(_btn);
        }

        private async Task UpdateAsync()
        {
            if (_working) return;
            _working = true;
            _btn.Enabled = false;
            _btn.Text = "Preparando...";
            try
            {
                string zip = Path.Combine(Path.GetTempPath(), "CapturaJa_update_" + Guid.NewGuid().ToString("N") + ".zip");
                string exdir = zip + "_ext";
                Directory.CreateDirectory(exdir);
                using (var wc = new WebClient())
                {
                    wc.Headers.Add("Cache-Control", "no-cache");
                    wc.DownloadFile(_url, zip);
                }
                System.IO.Compression.ZipFile.ExtractToDirectory(zip, exdir);
                string helper = Path.Combine(exdir, "update_helper.ps1");
                File.WriteAllText(helper, HelperScript);
                string result = Path.Combine(exdir, "update_result.txt");
                if (File.Exists(result)) File.Delete(result);
                var psi = new ProcessStartInfo("powershell", "-NoProfile -ExecutionPolicy Bypass -File \"" + helper + "\"") { UseShellExecute = true };
                Process.Start(psi);
                var sw = Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < 120000)
                {
                    await Task.Delay(500);
                    if (File.Exists(result))
                    {
                        string r = File.ReadAllText(result).Trim();
                        if (r.StartsWith("OK")) { Close(); return; }
                        throw new Exception(r.Replace("ERRO: ", ""));
                    }
                }
                throw new Exception("Tempo esgotado na atualização.");
            }
            catch (Exception ex)
            {
                Program.Log("Update failed: " + ex);
                _lbl.Text = "Falha ao atualizar:\n" + ex.Message + "\n\nTente novamente.";
                _btn.Text = "Tentar novamente";
                _btn.Enabled = true;
                _working = false;
            }
        }

        private static readonly string HelperScript = """
param($extract, $dest)
$ErrorActionPreference = "Stop"
try {
    $stage = Join-Path $dest "update_new"
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    New-Item -ItemType Directory -Path $stage | Out-Null
    Copy-Item (Join-Path $extract "CapturaJa.exe") $stage -Force
    Copy-Item (Join-Path $extract "ffmpeg.exe") $stage -Force -ErrorAction SilentlyContinue
    Copy-Item (Join-Path $extract "uninstall.ps1") $stage -Force -ErrorAction SilentlyContinue
    Copy-Item (Join-Path $extract "version.json") $stage -Force -ErrorAction SilentlyContinue
    Copy-Item (Join-Path $dest "CapturaJa.exe") (Join-Path $stage "old_backup.exe") -Force -ErrorAction SilentlyContinue
    Get-Process CapturaJa -ErrorAction SilentlyContinue | Stop-Process -Force
    Copy-Item (Join-Path $stage "CapturaJa.exe") (Join-Path $dest "CapturaJa.exe") -Force
    if (Test-Path (Join-Path $stage "ffmpeg.exe")) { Copy-Item (Join-Path $stage "ffmpeg.exe") (Join-Path $dest "ffmpeg.exe") -Force }
    if (Test-Path (Join-Path $stage "uninstall.ps1")) { Copy-Item (Join-Path $stage "uninstall.ps1") (Join-Path $dest "uninstall.ps1") -Force }
    if (Test-Path (Join-Path $stage "version.json")) { Copy-Item (Join-Path $stage "version.json") (Join-Path $dest "version.json") -Force }
    $vj = Get-Content (Join-Path $stage "version.json") -Raw | ConvertFrom-Json
    Set-Content (Join-Path $dest "version.txt") $vj.versionName -Encoding ASCII
    Start-Process (Join-Path $dest "CapturaJa.exe")
    Start-Sleep -Seconds 4
    $proc = Get-Process CapturaJa -ErrorAction SilentlyContinue
    if (-not $proc) {
        if (Test-Path (Join-Path $stage "old_backup.exe")) {
            Copy-Item (Join-Path $stage "old_backup.exe") (Join-Path $dest "CapturaJa.exe") -Force
            Start-Process (Join-Path $dest "CapturaJa.exe")
        }
        Set-Content (Join-Path $extract "update_result.txt") "ERRO: a nova versão não iniciou; versão anterior restaurada."
    } else {
        Set-Content (Join-Path $extract "update_result.txt") "OK"
    }
} catch {
    Set-Content (Join-Path $extract "update_result.txt") ("ERRO: " + $_)
}
""";
    }
}