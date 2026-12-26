using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CapturaJa
{
    public class TrayContext : ApplicationContext
    {
        private NotifyIcon tray;
        private IntPtr hwnd;
        private readonly Control _ui = new Control();
        private System.Windows.Forms.Timer _updateTimer;
        private bool _checking;

        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);

        private const int HK_PRINT = 1;

        public TrayContext()
        {
            _ui.CreateControl();
            tray = new NotifyIcon { Icon = SystemIcons.Application, Text = "CapturaJ\u00E1", Visible = true };
            var menu = new ContextMenuStrip();
            menu.Items.Add("Abrir op\u00E7\u00F5es", null, (s, e) => ShowOptions());
            menu.Items.Add("Iniciar com Windows", null, (s, e) => AutoStart());
            menu.Items.Add("Sair", null, (s, e) => Exit());
            tray.ContextMenuStrip = menu;

            var f = new HotkeyForm(this);
            hwnd = f.Handle;
            bool r1 = RegisterHotKey(hwnd, HK_PRINT, 0, 0x2C);
            tray.Text = "CapturaJ\u00E1 (PS: " + (r1 ? "ok" : "falhou") + ")";
            if (!r1) Program.Log("PrintScreen hotkey failed: " + Marshal.GetLastWin32Error());
            f.StartWinShiftS();

            _updateTimer = new System.Windows.Forms.Timer { Interval = 60000 };
            _updateTimer.Tick += (s, e) => CheckUpdate();
            _updateTimer.Start();
            CheckUpdate();
        }

        public void ShowOptions()
        {
            try { new OptionsForm().Show(); }
            catch (Exception ex) { Program.Log(ex.ToString()); MessageBox.Show("Erro ao abrir op\u00E7\u00F5es:\n" + ex.Message); }
        }

        public void CaptureAreaFromHotkey()
        {
            try { OptionsForm.CaptureAreaFlow(); }
            catch (Exception ex) { Program.Log(ex.ToString()); MessageBox.Show("Erro na captura:\n" + ex.Message); }
        }

        public void AutoStart()
        {
            try
            {
                string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                string exe = Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrEmpty(exe)) return;
                string lnk = Path.Combine(startup, "CapturaJ\u00E1.lnk");
                if (File.Exists(lnk)) File.Delete(lnk);
                dynamic wsh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic sc = wsh.CreateShortcut(lnk);
                sc.TargetPath = exe;
                sc.WorkingDirectory = Path.GetDirectoryName(exe);
                sc.Save();
                MessageBox.Show("Iniciar com Windows: atalho criado na Inicializa\u00E7\u00E3o. Reinicie para aplicar.", "CapturaJ\u00E1");
            }
            catch (Exception ex) { Program.Log(ex.ToString()); MessageBox.Show("Erro no auto-start:\n" + ex.Message); }
        }

        public void Exit()
        {
            UnregisterHotKey(hwnd, HK_PRINT);
            _updateTimer?.Stop();
            tray.Visible = false;
            Application.Exit();
        }

        private void CheckUpdate()
        {
            if (_checking) return;
            _checking = true;
            Task.Run(() =>
            {
                string url = null;
                string ver = null;
                int code = 0;
                UpdateChecker.Check(Program.AppVersionCode, (u, v, c) => { url = u; ver = v; code = c; });
                if (url == null)
                {
                    _checking = false;
                    return;
                }
                void Show()
                {
                    try { new BlockUpdateForm(url, ver).ShowDialog(); }
                    finally { _checking = false; }
                }
                if (_ui.InvokeRequired) _ui.BeginInvoke(new Action(Show));
                else Show();
            });
        }
    }

    public class HotkeyForm : Form
    {
        private TrayContext ctx;
        private const int WM_HOTKEY = 0x0312;
        private IntPtr _hook;
        private LowLevelKeyboardProc _proc;
        private bool _winShiftDown;

        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        struct KBDLLHOOKSTRUCT { public uint vkCode; public uint scanCode; public uint flags; public uint time; public IntPtr dwExtraInfo; }
        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        public HotkeyForm(TrayContext c)
        {
            ctx = c;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            WindowState = FormWindowState.Minimized;
            Load += (s, e) => Hide();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY) ctx.ShowOptions();
            base.WndProc(ref m);
        }

        public void StartWinShiftS()
        {
            _proc = LowLevelKeyboardCallback;
            _hook = SetWindowsHookEx(13, _proc, IntPtr.Zero, 0);
            if (_hook == IntPtr.Zero) Program.Log("Win+Shift+S hook failed: " + Marshal.GetLastWin32Error());
        }

        private IntPtr LowLevelKeyboardCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode == 0 && (wParam == (IntPtr)0x0100 || wParam == (IntPtr)0x0101))
            {
                var kb = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                bool win = (GetAsyncKeyState(0x5B) & 0x8000) != 0 || (GetAsyncKeyState(0x5C) & 0x8000) != 0;
                bool shift = (GetAsyncKeyState(0x10) & 0x8000) != 0;
                if (kb.vkCode == (uint)Keys.S && win && shift)
                {
                    if (wParam == (IntPtr)0x0100)
                    {
                        if (!_winShiftDown) { _winShiftDown = true; return (new IntPtr(1)); }
                    }
                    else
                    {
                        if (_winShiftDown)
                        {
                            _winShiftDown = false;
                            BeginInvoke(new Action(() => ctx.CaptureAreaFromHotkey()));
                            return (new IntPtr(1));
                        }
                    }
                }
            }
            return CallNextHookEx(_hook, nCode, wParam, lParam);
        }
    }
}
