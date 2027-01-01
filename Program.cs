using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace CapturaJa;

internal static class Program
{
    public const string AppName = "CapturaJá";

    // Fonte única da verdade: a versão vem do <Version> do CapturaJa.csproj,
    // gravada pelo SDK nos metadados do próprio executável. Nada de número fixo aqui.
    public static string AppVersion { get; } = ReadAppVersion();
    public static int AppVersionCode { get; } = CalculateVersionCode(AppVersion);
    private const string MutexName = "CapturaJa_SingleInstance_2B7E4A1C";

    private static string ReadAppVersion()
    {
        var asm = typeof(Program).Assembly;

        string? info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
        {
            int plus = info!.IndexOf('+');
            if (plus >= 0) info = info[..plus];
            if (Version.TryParse(info.Trim(), out var v))
                return $"{v.Major}.{v.Minor}.{Math.Max(v.Build, 0)}";
        }

        try
        {
            string? exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath))
            {
                var fv = FileVersionInfo.GetVersionInfo(exePath);
                if (Version.TryParse($"{fv.FileMajorPart}.{fv.FileMinorPart}.{fv.FileBuildPart}", out var f))
                    return $"{f.Major}.{f.Minor}.{Math.Max(f.Build, 0)}";
            }
        }
        catch { }

        return "0.0.0";
    }

    private static int CalculateVersionCode(string version)
    {
        if (!Version.TryParse(version, out var v)) return 0;
        return v.Major * 1000 + v.Minor * 100 + Math.Max(v.Build, 0);
    }

    private static Icon? _appIcon;

    /// <summary>Ícone do programa, sempre disponível para a bandeja e as janelas.</summary>
    public static Icon AppIcon => _appIcon ??= LoadAppIcon();

    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CapturaJa");
    public static string LogPath => Path.Combine(DataDir, "log.txt");
    public static string PicturesDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "CapturaJa");
    public static string VideosDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "CapturaJa");

    [STAThread]
    private static int Main(string[] args)
    {
        // Reaberto pelo atualizador quando a cópia falhou: avisa uma vez, sem loop.
        bool updateFailed = Array.Exists(args,
            a => string.Equals(a, "--update-failed", StringComparison.OrdinalIgnoreCase));
        bool created;
        using var mutex = new Mutex(true, MutexName, out created);
        if (!created)
        {
            // Já está aberto: só garante que a bandeja exista e sai.
            return 0;
        }

        try
        {
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(PicturesDir);
            Directory.CreateDirectory(VideosDir);
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                LogError("ERRO FATAL: " + e.ExceptionObject);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TrayApp(updateFailed));
        }
        catch (Exception ex)
        {
            LogError("ERRO FATAL na inicialização", ex);
            MessageBox.Show("Erro ao iniciar o CapturaJá:\n" + ex.Message, AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        return 0;
    }

    private static Icon LoadAppIcon()
    {
        // 1) app.ico ao lado do exe (o instalador copia)
        try
        {
            var local = Path.Combine(AppContext.BaseDirectory, "app.ico");
            if (File.Exists(local)) return new Icon(local);
        }
        catch { }
        // 2) ícone embutido no próprio .exe
        try
        {
            var ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (ico != null) return ico;
        }
        catch { }
        // 3) recurso embutido
        try
        {
            using var s = typeof(Program).Assembly.GetManifestResourceStream("CapturaJa.app.ico");
            if (s != null) return new Icon(s);
        }
        catch { }
        return SystemIcons.Application;
    }

    /// <summary>Lê o log de erros para copiar/compartilhar (nunca vazio).</summary>
    public static string ReadLog()
    {
        try
        {
            if (!File.Exists(LogPath)) return "(sem erros registrados)";
            var text = File.ReadAllText(LogPath);
            // Log antigo pode ter caminho pessoal: mascara ao ler/copiar.
            return string.IsNullOrWhiteSpace(text) ? "(sem erros registrados)" : MaskSensitivePaths(text);
        }
        catch (Exception ex)
        {
            return "Não consegui ler o log: " + MaskSensitivePaths(ex.Message);
        }
    }

    /// <summary>Log só de erros: uso normal do app não escreve nada aqui.</summary>
    public static void LogError(string message)
    {
        try
        {
            var path = LogPath;
            Directory.CreateDirectory(DataDir);
            // Mantém o log pequeno: acima de ~512 KB, renomeia o antigo.
            var fi = new FileInfo(path);
            if (fi.Exists && fi.Length > 512 * 1024)
            {
                var old = path + ".old";
                if (File.Exists(old)) File.Delete(old);
                File.Move(path, old);
            }
            File.AppendAllText(path,
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  "
                + MaskSensitivePaths(message) + Environment.NewLine);
        }
        catch { }
    }

    public static void LogError(string context, Exception ex)
        => LogError(context + ": " + ex);

    /// <summary>
    /// Mascara caminhos pessoais (perfil, AppData, Vídeos, Imagens, pasta do
    /// programa e temp) em qualquer texto de log: mensagem, exceção e saída do
    /// ffmpeg. Também cobre log antigo ou de outro perfil do Windows.
    /// </summary>
    public static string MaskSensitivePaths(string? text)
    {
        if (string.IsNullOrEmpty(text)) return text ?? "";
        string masked = text;
        var roots = new List<(string Root, string Token)>();
        void Add(string? root, string token)
        {
            if (!string.IsNullOrWhiteSpace(root))
                roots.Add((root.TrimEnd('\\', '/'), token));
        }
        Add(Path.GetTempPath(), "%TEMP%");
        Add(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "%LOCALAPPDATA%");
        Add(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "%APPDATA%");
        Add(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "%VIDEOS%");
        Add(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "%IMAGENS%");
        Add(AppContext.BaseDirectory, "%PROGRAMA%");
        Add(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "%USERPROFILE%");
        Add(Environment.GetEnvironmentVariable("USERPROFILE"), "%USERPROFILE%");
        Add(Environment.GetEnvironmentVariable("TEMP"), "%TEMP%");
        Add(Environment.GetEnvironmentVariable("TMP"), "%TEMP%");
        // Raiz mais longa primeiro: temp/AppData/Vídeos antes do perfil inteiro.
        roots.Sort((a, b) => b.Root.Length.CompareTo(a.Root.Length));
        foreach (var (root, token) in roots)
        {
            if (root.Length < 3) continue;
            // Só troca a raiz inteira (não um prefixo de outra pasta/usuário).
            string boundary = @"(?=[\\/]|\s|[""':;,\)\]]|$)";
            masked = Regex.Replace(masked, Regex.Escape(root) + boundary, token,
                RegexOptions.IgnoreCase);
            masked = Regex.Replace(masked, Regex.Escape(root.Replace('\\', '/')) + boundary, token,
                RegexOptions.IgnoreCase);
        }
        // Log antigo, outro perfil ou caminho vindo do ffmpeg.
        masked = Regex.Replace(masked,
            @"[A-Za-z]:[\\/]Users[\\/][^\\/\s""':;]+[\\/]AppData[\\/]Local[\\/]Temp",
            "%TEMP%", RegexOptions.IgnoreCase);
        masked = Regex.Replace(masked,
            @"[A-Za-z]:[\\/]Users[\\/][^\\/\s""':;]+[\\/]AppData[\\/]Roaming",
            "%APPDATA%", RegexOptions.IgnoreCase);
        masked = Regex.Replace(masked,
            @"[A-Za-z]:[\\/]Users[\\/][^\\/\s""':;]+[\\/]AppData[\\/]Local",
            "%LOCALAPPDATA%", RegexOptions.IgnoreCase);
        masked = Regex.Replace(masked,
            @"[A-Za-z]:[\\/]Users[\\/][^\\/\s""':;]+[\\/](?:Videos|Vídeos)",
            "%VIDEOS%", RegexOptions.IgnoreCase);
        masked = Regex.Replace(masked,
            @"[A-Za-z]:[\\/]Users[\\/][^\\/\s""':;]+[\\/](?:Pictures|Imagens)",
            "%IMAGENS%", RegexOptions.IgnoreCase);
        masked = Regex.Replace(masked,
            @"[A-Za-z]:[\\/]Users[\\/][^\\/\s""':;]+",
            "%USERPROFILE%", RegexOptions.IgnoreCase);
        masked = Regex.Replace(masked, @"[A-Za-z]:[\\/]Windows[\\/]Temp",
            "%TEMP%", RegexOptions.IgnoreCase);
        masked = Regex.Replace(masked,
            @"[A-Za-z]:[\\/]Program Files(?: \(x86\))?[\\/]CapturaJ[áa]",
            "%PROGRAMA%", RegexOptions.IgnoreCase);
        return masked;
    }
}
