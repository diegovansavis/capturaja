using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CapturaJa
{
    public class TrayContext : ApplicationContext
    {
        private NotifyIcon tray;
        private IntPtr hwnd;
        private const int WM_HOTKEY = 0x0312;
        private const int HK_PRINT = 1;
        private const int HK_WINS = 2;

        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public TrayContext()
        {
            tray = new NotifyIcon
            {
                Icon = SystemIcons.Application,
                Text = "CapturaJá",
                Visible = true
            };
            var menu = new ContextMenuStrip();
            menu.Items.Add("Abrir opções", null, (s,e) => ShowOptions());
            menu.Items.Add("Iniciar com Windows", null, (s,e) => AutoStart());
            menu.Items.Add("Sair", null, (s,e) => Exit());
            tray.ContextMenuStrip = menu;

            var f = new HotkeyForm(this);
            hwnd = f.Handle;
            bool r1 = RegisterHotKey(hwnd, HK_PRINT, 0, 0x2C);
            bool r2 = RegisterHotKey(hwnd, HK_WINS, 0x000C, (uint)Keys.S);
            tray.Text = "CapturaJá (PS: " + (r1 ? "ok" : "falhou") + " + WS: " + (r2 ? "ok" : "falhou") + ")";
        }

        public void ShowOptions()
        {
            try { new OptionsForm().Show(); }
            catch (Exception ex) { Program.Log(ex.ToString()); MessageBox.Show("Erro ao abrir opções:\n" + ex.Message); }
        }

        public void AutoStart()
        {
            try
            {
                string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                string exe = Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrEmpty(exe)) return;
                if (File.Exists(Path.Combine(startup, "CapturaJa.lnk")))
                {
                    File.Delete(Path.Combine(startup, "CapturaJa.lnk"));
                }
                File.WriteAllText(Path.Combine(startup, "CapturaJa.txt"), "Início automático ativado: " + exe);
                MessageBox.Show("Iniciar com Windows: o atalho fica na Inicialização. Reinicie para aplicar.", "CapturaJá");
            }
            catch (Exception ex) { Program.Log(ex.ToString()); MessageBox.Show("Erro no auto-start:\n" + ex.Message); }
        }

        public void Exit()
        {
            UnregisterHotKey(hwnd, HK_PRINT);
            UnregisterHotKey(hwnd, HK_WINS);
            tray.Visible = false;
            Application.Exit();
        }
    }

    public class HotkeyForm : Form
    {
        private TrayContext ctx;
        public HotkeyForm(TrayContext c)
        {
            ctx = c;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            WindowState = FormWindowState.Minimized;
            Load += (s,e) => Hide();
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312)
            {
                int id = m.WParam.ToInt32();
                ctx.ShowOptions();
            }
            base.WndProc(ref m);
        }
    }
}
