using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace CapturaJa;

internal static class Program
{
    public const string AppName = "CapturaJá";
    public const string AppVersion = "2.0.3";
    public const int AppVersionCode = 2003;
    private const string MutexName = "CapturaJa_SingleInstance_2B7E4A1C";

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
    private static int Main()
    {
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
                Log("ERRO FATAL: " + e.ExceptionObject);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TrayApp());
        }
        catch (Exception ex)
        {
            Log("ERRO FATAL na inicialização: " + ex);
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
            if (!File.Exists(LogPath)) return "(log vazio)";
            var text = File.ReadAllText(LogPath);
            return text.Length == 0 ? "(log vazio)" : text;
        }
        catch (Exception ex)
        {
            return "Não consegui ler o log: " + ex.Message;
        }
    }

    public static void Log(string message)
    {
        try
        {
            var path = LogPath;
            // Mantém o log pequeno: acima de ~512 KB, renomeia o antigo.
            var fi = new FileInfo(path);
            if (fi.Exists && fi.Length > 512 * 1024)
            {
                var old = path + ".old";
                if (File.Exists(old)) File.Delete(old);
                File.Move(path, old);
            }
            File.AppendAllText(path,
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + message + Environment.NewLine);
        }
        catch { }
    }
}
