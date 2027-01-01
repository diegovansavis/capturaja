using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace CapturaJa;

public sealed record ManifestFile(string Name, long Size, string Sha256, string Url);

public sealed record UpdateInfo(Version Version, string Tag, string ExeName,
    IReadOnlyList<ManifestFile> Files, long TotalSize, IReadOnlyList<string> Notes);

public enum UpdateCheckStatus { UpToDate, UpdateAvailable, Offline, GitHubError }

public sealed record UpdateCheckResult(UpdateCheckStatus Status, UpdateInfo? Info = null, string? Detail = null);

/// <summary>
/// Verifica a versão mais nova direto no manifest.json da release mais nova do
/// GitHub (diegovansavis/capturaja), sem usar a API do GitHub, cujo limite de
/// requisições bloquearia a checagem frequente. Baixa apenas os arquivos novos
/// ou alterados (tamanho + SHA-256), preservando o resto da instalação.
/// </summary>
public static class UpdateService
{
    private const string Repo = "diegovansavis/capturaja";
    private const string ManifestUrl = "https://github.com/" + Repo + "/releases/latest/download/manifest.json";
    private const string DownloadPrefix = "https://github.com/" + Repo + "/releases/download/";
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8C4E1A2B-9D3F-4E5A-B7C6-1D2E3F4A5B6C}_is1";

    private static Version Normalize(Version v) =>
        new(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));

    // Fonte única: a versão vem do próprio executável (Program.AppVersion).
    public static Version CurrentVersion { get; } = Normalize(Version.Parse(Program.AppVersion));

    public static string CurrentVersionText =>
        $"{CurrentVersion.Major}.{CurrentVersion.Minor}.{CurrentVersion.Build}";

    private static bool TryParseVersion(string text, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        string t = (text ?? "").Trim().TrimStart('v', 'V');
        int dash = t.IndexOfAny(new[] { '-', '+' });
        if (dash >= 0) t = t[..dash];
        if (!Version.TryParse(t, out var v)) return false;
        version = Normalize(v);
        return true;
    }

    private static bool IsOffline(HttpRequestException ex) => ex.StatusCode is null;

    private static UpdateCheckResult Offline(string detail) =>
        new(UpdateCheckStatus.Offline, null, detail);

    private static UpdateCheckResult GitHubError(string detail) =>
        new(UpdateCheckStatus.GitHubError, null, detail);

    /// <summary>Notas sempre numeradas, mesmo se o manifesto vier sem número.</summary>
    private static List<string> ParseNotes(IEnumerable<string?> rawLines)
    {
        var lines = new List<string>();
        foreach (string? raw in rawLines)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            foreach (string part in raw.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                string line = part.Trim();
                if (line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("* ", StringComparison.Ordinal))
                    line = line[2..].Trim();
                // Tira uma numeração que já veio pronta para renumerar sem duplicar.
                int i = 0;
                while (i < line.Length && char.IsDigit(line[i])) i++;
                if (i > 0 && i < line.Length && (line[i] == '.' || line[i] == ')'))
                    line = line[(i + 1)..].Trim();
                if (line.Length > 0) lines.Add(line);
            }
        }
        if (lines.Count > 12) lines = lines.GetRange(0, 12);
        return lines.Select((line, idx) => $"{idx + 1}. {line}").ToList();
    }

    public static async Task<UpdateCheckResult> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("CapturaJa-Updater");
            http.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };

            string mJson;
            try
            {
                mJson = await http.GetStringAsync(ManifestUrl, ct);
            }
            catch (HttpRequestException ex)
            {
                if (IsOffline(ex)) return Offline(ex.Message);
                return GitHubError($"O GitHub respondeu {(int)ex.StatusCode!} ao consultar a versão mais nova.");
            }

            using var mDoc = JsonDocument.Parse(mJson);
            var mRoot = mDoc.RootElement;

            string versionText = mRoot.TryGetProperty("version", out var verEl)
                && verEl.ValueKind == JsonValueKind.String
                ? verEl.GetString() ?? ""
                : "";
            if (!TryParseVersion(versionText, out var ver))
                return GitHubError("O manifesto de atualização do GitHub está sem versão válida.");
            if (ver <= CurrentVersion)
                return new(UpdateCheckStatus.UpToDate);

            string exeName = mRoot.TryGetProperty("exe", out var exeEl) && exeEl.ValueKind == JsonValueKind.String
                ? exeEl.GetString() ?? "CapturaJa.exe"
                : "CapturaJa.exe";
            if (!mRoot.TryGetProperty("files", out var filesEl) || filesEl.ValueKind != JsonValueKind.Array)
                return GitHubError("O manifesto de atualização do GitHub está inválido.");

            var list = new List<ManifestFile>();
            long totalSize = 0;
            foreach (var f in filesEl.EnumerateArray())
            {
                string name = f.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                long size = f.TryGetProperty("size", out var sz) && sz.TryGetInt64(out var s) ? s : 0;
                string sha = f.TryGetProperty("sha256", out var sh) ? sh.GetString() ?? "" : "";
                string url = f.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "";
                // Só arquivo simples da própria release: nada de caminho ou endereço estranho.
                if (name.Length == 0 || name != Path.GetFileName(name) || size <= 0
                    || sha.Length != 64 || !url.StartsWith(DownloadPrefix, StringComparison.Ordinal))
                    continue;
                list.Add(new ManifestFile(name, size, sha, url));
                totalSize += size;
            }
            if (list.Count == 0 || !list.Any(f => string.Equals(f.Name, exeName, StringComparison.OrdinalIgnoreCase)))
                return GitHubError("O manifesto de atualização do GitHub não tem arquivos válidos.");

            var rawNotes = new List<string?>();
            if (mRoot.TryGetProperty("notes", out var notesEl) && notesEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var n in notesEl.EnumerateArray())
                    if (n.ValueKind == JsonValueKind.String)
                        rawNotes.Add(n.GetString());
            }
            string tag = "v" + $"{ver.Major}.{ver.Minor}.{ver.Build}";
            return new(UpdateCheckStatus.UpdateAvailable,
                new UpdateInfo(ver, tag, exeName, list, totalSize, ParseNotes(rawNotes)));
        }
        catch (OperationCanceledException)
        {
            return Offline("Tempo esgotado ao falar com o GitHub.");
        }
        catch (HttpRequestException ex)
        {
            if (IsOffline(ex)) return Offline(ex.Message);
            return GitHubError($"O GitHub respondeu {(int)ex.StatusCode!} ao consultar a versão mais nova.");
        }
        catch (Exception ex)
        {
            // Quem chama decide o log, resumindo repetição: checagem frequente
            // não pode encher o log com o mesmo erro a cada 30 segundos.
            return GitHubError(ex.Message);
        }
    }

    private static async Task<bool> LocalFileMatchesAsync(string path, ManifestFile mf, CancellationToken ct)
    {
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists || fi.Length != mf.Size) return false;
            await using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
            string actual = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct));
            return string.Equals(actual, mf.Sha256, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    public static async Task<string> DownloadAsync(UpdateInfo info,
        IProgress<(long Done, long Total)>? progress = null, CancellationToken ct = default)
    {
        string appDir = Path.GetDirectoryName(ResolveInstalledExe()) ?? AppContext.BaseDirectory;
        var toDownload = new List<ManifestFile>();
        long bytesToDownload = 0;
        foreach (var f in info.Files)
        {
            string local = Path.Combine(appDir, f.Name);
            if (await LocalFileMatchesAsync(local, f, ct)) continue;
            toDownload.Add(f);
            bytesToDownload += f.Size;
        }

        string stagingDir = Path.Combine(Path.GetTempPath(), "CapturaJaUpdate", "staging");
        if (Directory.Exists(stagingDir))
        {
            try { Directory.Delete(stagingDir, true); } catch { }
        }
        Directory.CreateDirectory(stagingDir);

        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("CapturaJa-Updater");

        long doneBeforeFile = 0;
        byte[] buf = new byte[262144];
        foreach (var f in toDownload)
        {
            string dest = Path.Combine(stagingDir, f.Name);
            Exception? lastError = null;
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    long doneThisFile = 0;
                    using (var resp = await http.GetAsync(f.Url, HttpCompletionOption.ResponseHeadersRead, ct))
                    {
                        resp.EnsureSuccessStatusCode();
                        await using var src = await resp.Content.ReadAsStreamAsync(ct);
                        await using var dst = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true);
                        int read;
                        while ((read = await src.ReadAsync(buf, ct)) > 0)
                        {
                            await dst.WriteAsync(buf.AsMemory(0, read), ct);
                            doneThisFile += read;
                            progress?.Report((doneBeforeFile + doneThisFile,
                                bytesToDownload > 0 ? bytesToDownload : doneBeforeFile + doneThisFile));
                        }
                    }
                    var fi = new FileInfo(dest);
                    string actual;
                    await using (var fs = new FileStream(dest, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true))
                        actual = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct));
                    if (fi.Length != f.Size || !string.Equals(actual, f.Sha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"Integridade do arquivo {f.Name} não confere");
                    lastError = null;
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    lastError = ex;
                    if (attempt < 3)
                        await Task.Delay(TimeSpan.FromSeconds(attempt * 2), ct);
                }
            }
            if (lastError != null)
            {
                try { Directory.Delete(stagingDir, true); } catch { }
                throw lastError;
            }
            doneBeforeFile += f.Size;
            progress?.Report((doneBeforeFile, bytesToDownload > 0 ? bytesToDownload : doneBeforeFile));
        }

        return stagingDir;
    }

    public static string ResolveInstalledExe()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(UninstallKey)
                         ?? Registry.LocalMachine.OpenSubKey(UninstallKey);
            string loc = (key?.GetValue("InstallLocation") as string ?? "").Trim().Trim('"');
            if (loc.Length > 0)
            {
                string exe = Path.Combine(loc, "CapturaJa.exe");
                if (File.Exists(exe)) return exe;
            }
        }
        catch { }
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "CapturaJá", "CapturaJa.exe");
    }

    public static void LaunchSilentInstall(string stagingDir)
    {
        string relaunch = ResolveInstalledExe();
        string appDir = Path.GetDirectoryName(relaunch) ?? AppContext.BaseDirectory;
        string workDir = Path.GetDirectoryName(stagingDir) ?? Path.GetTempPath();
        string batch = Path.Combine(workDir, "capturaja-update.cmd");
        // Copia só os arquivos baixados (novos/alterados) por cima da instalação,
        // tentando de novo enquanto o executável antigo ainda estiver fechando.
        // Configurações, log e arquivos iguais (como o ffmpeg) não são tocados.
        // Se a cópia falhar 10 vezes: NÃO apaga o staging (fica para tentar de
        // novo) e reabre a versão antiga com --update-failed, para o app avisar
        // uma vez e registrar no log sem caminho pessoal (aqui só variáveis).
        string content =
            "@echo off\r\n" +
            "set /a tries=0\r\n" +
            ":copy\r\n" +
            "ping -n 2 127.0.0.1 >nul\r\n" +
            "xcopy /Y /I /E \"%CAPTURAJA_STAGE%\\*\" \"%CAPTURAJA_APP%\\\" >nul\r\n" +
            "if not errorlevel 1 goto done\r\n" +
            "set /a tries+=1\r\n" +
            "if %tries% lss 10 goto copy\r\n" +
            "goto failed\r\n" +
            ":done\r\n" +
            "rmdir /S /Q \"%CAPTURAJA_STAGE%\" >nul 2>&1\r\n" +
            "start \"\" \"%CAPTURAJA_RELAUNCH%\"\r\n" +
            "exit /b 0\r\n" +
            ":failed\r\n" +
            "rem staging preservado para nova tentativa\r\n" +
            "start \"\" \"%CAPTURAJA_RELAUNCH%\" --update-failed\r\n" +
            "exit /b 1\r\n";
        File.WriteAllText(batch, content, System.Text.Encoding.ASCII);
        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            Arguments = "/c \"" + batch + "\"",
            WorkingDirectory = workDir,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.Environment["CAPTURAJA_STAGE"] = stagingDir;
        psi.Environment["CAPTURAJA_APP"] = appDir;
        psi.Environment["CAPTURAJA_RELAUNCH"] = relaunch;
        _ = System.Diagnostics.Process.Start(psi)
            ?? throw new InvalidOperationException("não foi possível iniciar o atualizador");
    }
}
