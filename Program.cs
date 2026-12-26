using System;
using System.IO;
using System.Windows.Forms;

namespace CapturaJa
{
    static class Program
    {
        public const string AppVersion = "1.2.0";
        public const int AppVersionCode = 1200;
        public static string LogPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CapturaJa", "log.txt");

        [STAThread]
        static void Main()
        {
            try
            {
                Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CapturaJa"));
                AppDomain.CurrentDomain.UnhandledException += (s,e) => Log("Unhandled: " + e.ExceptionObject);
                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayContext());
            }
            catch (Exception ex)
            {
                Log("Fatal: " + ex);
                MessageBox.Show("Erro ao iniciar CapturaJá:\n" + ex.Message, "CapturaJá");
            }
        }

        public static void Log(string msg)
        {
            try
            {
                File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + msg + Environment.NewLine);
            }
            catch { }
        }
    }
}
