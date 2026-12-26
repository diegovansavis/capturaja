using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace CapturaJa;

internal static class Program
{
    public const string AppName = "CapturaJá";
    public const string AppVersion = "2.0.1";
    public const int AppVersionCode = 2001;
    private const string MutexName = "CapturaJa_SingleInstance_2B7E4A1C";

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
