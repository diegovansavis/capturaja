using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace CapturaJa;

public sealed record ManifestFile(string Name, long Size, string Sha256, string Url);

public sealed record UpdateInfo(Version Version, string Tag, string ExeName, IReadOnlyList<ManifestFile> Files, long TotalSize);

/// <summary>
/// Verifica releases do GitHub diegovansavis/capturaja e baixa apenas os arquivos
/// novos ou alterados (tamanho + SHA-256) com base em manifest.json.
/// </summary>
public static class UpdateService
{
    private const string Repo = "diegovansavis/capturaja";
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8C4E1A2B-9D3F-4E5A-B7C6-1D2E3F4A5B6C}_is1";

    private static Version Normalize(Version v) =>
        new(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));

    public static Version CurrentVersion { get; } = Normalize(Version.Parse(Program.AppVersion));

    public static string CurrentVersionText =>
        $"{CurrentVersion.Major}.{CurrentVersion.Minor}.{CurrentVersion.Build}";

    private static readonly string MarkerPath = Path.Combine(Program.DataDir, "update-tried.txt");
    private static readonly TimeSpan RetryWindow = TimeSpan.FromHours(6);

    public static bool WasTriedRecently(string key)
    {
        try
        {
            string[] parts = File.ReadAllText(MarkerPath).Trim().Split('|');
            return parts.Length == 2 && parts[0] == key
                && DateTime.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind, out var when)
                && DateTime.UtcNow - when.ToUniversalTime() < RetryWindow;
        }
        catch { return false; }
    }

    public static void MarkTried(string key)
    {
        try
        {
            Directory.CreateDirectory(Program.DataDir);
            File.WriteAllText(MarkerPath,
                key + "|" + DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture));
        }
        catch { }
    }

    private static bool TryParseTag(string tag, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        string t = (tag ?? "").Trim().TrimStart('v', 'V');
        int dash = t.IndexOfAny(new[] { '-', '+' });
        if (dash >= 0) t = t[..dash];
        if (!Version.TryParse(t, out var v)) return false;
        version = Normalize(v);
        return true;
    }

    private static bool IsNewer(Version candidate) => candidate > CurrentVersion;

    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("CapturaJa-Updater");

            string? manifestUrl = null;
            Version? ver = null;
            string tag = "";

            try
            {
                http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                string json = await http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest", ct);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                if (root.TryGetProperty("draft", out var draft) && draft.GetBoolean()) return null;
                if (root.TryGetProperty("prerelease", out var pre) && pre.GetBoolean()) return null;
                tag = root.TryGetProperty("tag_name", out var tg) ? tg.GetString() ?? "" : "";
                if (!TryParseTag(tag, out var v) || !IsNewer(v)) return null;
                ver = v;
                if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                {
                    foreach (var a in assets.EnumerateArray())
                    {
                        string name = a.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                        if (string.Equals(name, "manifest.json", StringComparison.OrdinalIgnoreCase))
                        {
                            manifestUrl = a.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                            break;
                        }
                    }
                }
            }
            catch (HttpRequestException)
            {
                http.DefaultRequestHeaders.Accept.Clear();
                using var req = new HttpRequestMessage(HttpMethod.Get, $"https://github.com/{Repo}/releases/latest");
                using var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!resp.IsSuccessStatusCode) return null;
                string path = resp.RequestMessage?.RequestUri?.AbsolutePath ?? "";
                const string marker = "/releases/tag/";
                int idx = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (idx < 0) return null;
                tag = Uri.UnescapeDataString(path[(idx + marker.Length)..].Trim('/'));
                if (!TryParseTag(tag, out var v) || !IsNewer(v)) return null;
                ver = v;
                manifestUrl = $"https://github.com/{Repo}/releases/download/{Uri.EscapeDataString(tag)}/manifest.json";
            }

            if (ver == null || string.IsNullOrWhiteSpace(manifestUrl)) return null;

            string mJson = await http.GetStringAsync(manifestUrl, ct);
            using var mDoc = JsonDocument.Parse(mJson);
            var mRoot = mDoc.RootElement;
            string exeName = mRoot.TryGetProperty("exe", out var ex) && ex.ValueKind == JsonValueKind.String
                ? ex.GetString() ?? "CapturaJa.exe"
                : "CapturaJa.exe";
            if (!mRoot.TryGetProperty("files", out var filesEl) || filesEl.ValueKind != JsonValueKind.Array)
                return null;

            var list = new List<ManifestFile>();
            long totalSize = 0;
            foreach (var f in filesEl.EnumerateArray())
            {
                string name = f.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                long size = f.TryGetProperty("size", out var sz) && sz.TryGetInt64(out var s) ? s : 0;
                string sha = f.TryGetProperty("sha256", out var sh) ? sh.GetString() ?? "" : "";
                string url = f.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "";
                if (name.Length == 0 || size <= 0 || sha.Length != 64 || url.Length == 0) continue;
                list.Add(new ManifestFile(name, size, sha, url));
                totalSize += size;
            }
            if (list.Count == 0) return null;
            return new UpdateInfo(ver, tag, exeName, list, totalSize);
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            Program.LogError("Verificação de atualização falhou", ex);
            return null;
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

        long doneAll = 0;
        byte[] buf = new byte[262144];
        foreach (var f in toDownload)
        {
            string dest = Path.Combine(stagingDir, f.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            using (var resp = await http.GetAsync(f.Url, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                resp.EnsureSuccessStatusCode();
                await using var src = await resp.Content.ReadAsStreamAsync(ct);
                await using var dst = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true);
                int read;
                while ((read = await src.ReadAsync(buf, ct)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, read), ct);
                    doneAll += read;
                    progress?.Report((doneAll, bytesToDownload > 0 ? bytesToDownload : doneAll));
                }
            }
            var fi = new FileInfo(dest);
            string actual;
            await using (var fs = new FileStream(dest, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true))
                actual = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct));
            if (fi.Length != f.Size || !string.Equals(actual, f.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                try { Directory.Delete(stagingDir, true); } catch { }
                throw new InvalidDataException($"Integridade do arquivo {f.Name} não confere");
            }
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
        string content =
            "@echo off\r\n" +
            "ping -n 3 127.0.0.1 >nul\r\n" +
            "xcopy /Y /I /E \"%CAPTURAJA_STAGE%\\*\" \"%CAPTURAJA_APP%\\\" >nul\r\n" +
            "rmdir /S /Q \"%CAPTURAJA_STAGE%\" >nul 2>&1\r\n" +
            "start \"\" \"%CAPTURAJA_RELAUNCH%\"\r\n" +
            "del /f /q \"%~f0\" >nul 2>&1\r\n";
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
