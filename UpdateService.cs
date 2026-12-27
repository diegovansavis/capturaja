using System;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace CapturaJa;

public sealed record UpdateInfo(Version Version, string Tag, string AssetName, string DownloadUrl, long Size, string? Sha256);

/// <summary>
/// Verifica releases do GitHub diegovansavis/capturaja e baixa o instalador novo.
/// Mesmo esquema do LimpaApp: release com asset CapturaJa-Setup-X.Y.Z.exe.
/// </summary>
public static class UpdateService
{
    private const string Repo = "diegovansavis/capturaja";
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8C4E1A2B-9D3F-4E5A-B7C6-1D2E3F4A5B6C}_is1";
    private const string AppId = "{8C4E1A2B-9D3F-4E5A-B7C6-1D2E3F4A5B6C}";

    private static Version Normalize(Version v) =>
        new(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));

    public static Version CurrentVersion { get; } = Normalize(Version.Parse(Program.AppVersion));

    public static string CurrentVersionText =>
        $"{CurrentVersion.Major}.{CurrentVersion.Minor}.{CurrentVersion.Build}";

    // Evita repetir a mesma tentativa de atualização quando o download/instalação falha.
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

            // Caminho principal: API do GitHub (traz tamanho e SHA256 do asset).
            try
            {
                http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                return await CheckViaApiAsync(http, ct);
            }
            catch (HttpRequestException)
            {
                // API bloqueada/limitada (403) ou sem internet: tenta o caminho público.
            }

            http.DefaultRequestHeaders.Accept.Clear();
            return await CheckViaRedirectAsync(http, ct);
        }
        catch (HttpRequestException)
        {
            // Sem internet, repo sem release ou limite do GitHub não é erro do app.
            return null;
        }
        catch (OperationCanceledException)
        {
            return null; // tempo esgotado na consulta silenciosa
        }
        catch (Exception ex)
        {
            Program.LogError("Verificação de atualização falhou", ex);
            return null;
        }
    }

    private static async Task<UpdateInfo?> CheckViaApiAsync(HttpClient http, CancellationToken ct)
    {
        string json = await http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest", ct);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.TryGetProperty("draft", out var draft) && draft.GetBoolean()) return null;
        if (root.TryGetProperty("prerelease", out var pre) && pre.GetBoolean()) return null;
        string tag = root.TryGetProperty("tag_name", out var tg) ? tg.GetString() ?? "" : "";
        if (!TryParseTag(tag, out var ver) || !IsNewer(ver)) return null;
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;

        string wantName = $"CapturaJa-Setup-{ver.Major}.{ver.Minor}.{ver.Build}.exe";
        JsonElement? best = null;
        foreach (var a in assets.EnumerateArray())
        {
            string name = a.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            if (!name.StartsWith("CapturaJa-Setup-", StringComparison.OrdinalIgnoreCase)
                || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
            if (string.Equals(name, wantName, StringComparison.OrdinalIgnoreCase)) { best = a; break; }
            best ??= a;
        }
        if (best == null) return null;
        var asset = best.Value;
        string url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? "" : "";
        string name2 = asset.TryGetProperty("name", out var n2) ? n2.GetString() ?? "" : "";
        if (url.Length == 0 || name2.Length == 0) return null;
        long size = asset.TryGetProperty("size", out var sz) && sz.TryGetInt64(out var s) ? s : 0;
        string? digest = asset.TryGetProperty("digest", out var dg) && dg.ValueKind == JsonValueKind.String ? dg.GetString() : null;
        string? sha = digest != null && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
            ? digest["sha256:".Length..] : null;
        return new UpdateInfo(ver, tag, name2, url, size, sha);
    }

    /// <summary>
    /// Caminho alternativo sem a API (não sofre limite de requisições do GitHub):
    /// descobre a última versão pelo redirecionamento de /releases/latest.
    /// </summary>
    private static async Task<UpdateInfo?> CheckViaRedirectAsync(HttpClient http, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://github.com/{Repo}/releases/latest");
        using var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!resp.IsSuccessStatusCode) return null;
        var finalUri = resp.RequestMessage?.RequestUri;
        string path = finalUri?.AbsolutePath ?? "";
        const string marker = "/releases/tag/";
        int idx = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return null; // não há release publicada
        string tag = Uri.UnescapeDataString(path[(idx + marker.Length)..].Trim('/'));
        if (!TryParseTag(tag, out var ver) || !IsNewer(ver)) return null;

        string wantName = $"CapturaJa-Setup-{ver.Major}.{ver.Minor}.{ver.Build}.exe";
        string url = $"https://github.com/{Repo}/releases/download/{Uri.EscapeDataString(tag)}/{wantName}";
        using var head = new HttpRequestMessage(HttpMethod.Head, url);
        using var headResp = await http.SendAsync(head, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!headResp.IsSuccessStatusCode) return null;

        long size = headResp.Content.Headers.ContentLength ?? 0;
        return new UpdateInfo(ver, tag, wantName, url, size, null);
    }

    public static async Task<string> DownloadAsync(UpdateInfo info,
        IProgress<(long Done, long Total)>? progress = null, CancellationToken ct = default)
    {
        string dir = Path.Combine(Path.GetTempPath(), "CapturaJaUpdate");
        Directory.CreateDirectory(dir);
        foreach (var old in Directory.GetFiles(dir)) { try { File.Delete(old); } catch { } }
        string dest = Path.Combine(dir, info.AssetName);

        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("CapturaJa-Updater");
        using (var resp = await http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? info.Size;
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true);
            byte[] buf = new byte[262144];
            long done = 0;
            int read;
            while ((read = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, read), ct);
                done += read;
                progress?.Report((done, total > 0 ? total : done));
            }
            if (info.Size > 0 && done != info.Size)
                throw new IOException($"tamanho recebido {done} diferente do esperado {info.Size}");
        }

        if (!string.IsNullOrWhiteSpace(info.Sha256))
        {
            string actual;
            await using (var fs = new FileStream(dest, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true))
                actual = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct));
            if (!string.Equals(actual, info.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(dest); } catch { }
                throw new InvalidDataException("SHA256 da atualização não confere");
            }
        }
        return dest;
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

    /// <summary>
    /// Agenda a instalação silenciosa do setup novo e a reabertura do app.
    /// O app atual já deve ter saído quando o .cmd rodar.
    /// </summary>
    public static void LaunchSilentInstall(string setupPath)
    {
        string dir = Path.GetDirectoryName(setupPath) ?? Path.GetTempPath();
        string batch = Path.Combine(dir, "capturaja-update.cmd");
        string relaunch = ResolveInstalledExe();
        string content =
            "@echo off\r\n" +
            "ping -n 3 127.0.0.1 >nul\r\n" +
            "start \"\" /wait \"%CAPTURAJA_SETUP%\" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS\r\n" +
            "start \"\" \"%CAPTURAJA_RELAUNCH%\"\r\n" +
            "del /f /q \"%CAPTURAJA_SETUP%\" >nul 2>&1\r\n" +
            "del /f /q \"%~f0\" >nul 2>&1\r\n";
        File.WriteAllText(batch, content, System.Text.Encoding.ASCII);
        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            Arguments = "/c \"" + batch + "\"",
            WorkingDirectory = dir,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.Environment["CAPTURAJA_SETUP"] = setupPath;
        psi.Environment["CAPTURAJA_RELAUNCH"] = relaunch;
        var p = System.Diagnostics.Process.Start(psi)
            ?? throw new InvalidOperationException("não foi possível iniciar o atualizador");
    }
}
