using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("PromptGlass")]
[assembly: AssemblyProduct("PromptGlass")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8.1")] // WPF scales wrongly per monitor without it

// The always-on process: hotkey, tray icon, one copy per session.
static class Program
{
    const string RunKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
    const int WM_HOTKEY = 0x312;
    static readonly int openSignal = RegisterWindowMessage("PromptGlass.Open");
    static readonly HostWindow host = new HostWindow(); // a field, or the garbage collector destroys the window
    static NotifyIcon tray;
    static bool opened;

    [STAThread]
    static void Main(string[] args)
    {
        bool background = args.Length > 0 && args[0] == "--background";
        using (var one = new Mutex(false, "PromptGlass"))
        {
            bool first;
            try { first = one.WaitOne(background ? 5000 : 0); } // after Restart the old copy is still closing
            catch (AbandonedMutexException) { first = true; }
            if (first) Stay(!background);
            else if (!background)
            {
                AllowSetForegroundWindow(-1); // lets the running copy take the keyboard
                PostMessage((IntPtr)0xffff, openSignal, IntPtr.Zero, IntPtr.Zero);
            }
        }
    }

    static bool StartsWithWindows
    {
        get { return StartCommand.Equals(Registry.GetValue(RunKey, "PromptGlass", null)); }
        set
        {
            if (value) Registry.SetValue(RunKey, "PromptGlass", StartCommand);
            else using (var key = Registry.CurrentUser.OpenSubKey(RunKey.Substring(RunKey.IndexOf('\\') + 1), true)) key.DeleteValue("PromptGlass", false);
        }
    }
    static string StartCommand { get { return "\"" + Application.ExecutablePath + "\" --background"; } }

    static void Stay(bool openNow)
    {
        GCSettings.LatencyMode = GCLatencyMode.Batch; // no concurrent collections
        opened = openNow;
        IntPtr icon = DrawIcon(SystemInformation.SmallIconSize.Width);
        using (tray = new NotifyIcon())
        {
            var open = new MenuItem("Open (Ctrl+Alt+P)", delegate { Open(); });
            open.DefaultItem = true;
            var start = new MenuItem("Start with Windows", delegate { StartsWithWindows = !StartsWithWindows; });
            tray.ContextMenu = new ContextMenu(new[] { open, start, new MenuItem("Quit", delegate { PostQuitMessage(0); }) });
            tray.ContextMenu.Popup += delegate { start.Checked = StartsWithWindows; };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Open(); };
            tray.Text = "PromptGlass";
            tray.Icon = Icon.FromHandle(icon);
            tray.Visible = true;

            Application.ThreadException += (s, e) => Report(e.Exception);
            var main = Thread.CurrentThread;
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                Report((Exception)e.ExceptionObject);
                // .NET ends the process when this returns, so a failed worker thread is parked instead.
                if (Thread.CurrentThread == main) return;
                Thread.CurrentThread.IsBackground = true; // so that Quit still works
                Thread.Sleep(Timeout.Infinite);
            };

            host.CreateHandle(new CreateParams()); // top level, because message-only windows get no broadcasts
            if (!RegisterHotKey(host.Handle, 1, 0x4003, 'P')) // MOD_NOREPEAT | MOD_CONTROL | MOD_ALT
                Balloon("Another program already uses Ctrl+Alt+P. Click this icon to open PromptGlass.");

            // WPF costs most of the memory, so it is not loaded until the first press.
            // Its own message loop takes over then: under any other loop a TextBox gets no Tab, Enter or Esc.
            if (!opened) Trim();
            MSG m;
            while (!opened && GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { TranslateMessage(ref m); DispatchMessage(ref m); }
            if (opened) Ui.Run();
        }
        DestroyIcon(icon);
    }

    static void Open()
    {
        if (opened) Ui.Toggle();
        else opened = true;
    }

    public static void Report(Exception e) { Balloon("Something went wrong: " + e.Message); }

    static void Balloon(string text) { tray.ShowBalloonTip(10000, "PromptGlass", text, ToolTipIcon.Warning); }

    // Gives memory back to Windows. The widget calls it after it hides.
    public static void Trim()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        SetProcessWorkingSetSize(GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
    }

    // .NET cannot unload WPF, 60 to 100 MB, so an unused widget goes back to the start in a new process.
    public static void Restart()
    {
        Process.Start(Application.ExecutablePath, "--background");
        PostQuitMessage(0);
    }

    // A glass drop with a spark, drawn on a 16 x 16 grid.
    static IntPtr DrawIcon(int size)
    {
        using (var bitmap = new Bitmap(size, size))
        using (var g = Graphics.FromImage(bitmap))
        using (var drop = new GraphicsPath())
        using (var glass = new LinearGradientBrush(new Point(0, 0), new Point(16, 16), Color.FromArgb(120, 220, 255), Color.FromArgb(110, 80, 240)))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(size / 16f, size / 16f);
            drop.AddArc(2, 3.5f, 12, 12, 0, 180);
            drop.AddBezier(2, 9.5f, 2, 6, 6, 4, 8, 0);
            drop.AddBezier(8, 0, 10, 4, 14, 6, 14, 9.5f);
            g.FillPath(glass, drop);
            g.FillPolygon(Brushes.White, new[] {
                new PointF(8, 5.5f), new PointF(9, 8.5f), new PointF(12, 9.5f), new PointF(9, 10.5f),
                new PointF(8, 13.5f), new PointF(7, 10.5f), new PointF(4, 9.5f), new PointF(7, 8.5f)
            });
            return bitmap.GetHicon();
        }
    }

    sealed class HostWindow : NativeWindow
    {
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY || m.Msg == openSignal) Open();
            else base.WndProc(ref m);
        }

        protected override void OnThreadException(Exception e) { Report(e); }
    }

    // Everything that touches WPF. NoInlining keeps the JIT from loading WPF along with the callers.
    static class Ui
    {
        static Widget widget;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Run()
        {
            Dispatcher.CurrentDispatcher.UnhandledException += (s, e) => { e.Handled = true; Report(e.Exception); };
            Dispatcher.CurrentDispatcher.BeginInvoke(new Action(Toggle));
            Dispatcher.Run();
            Dispatcher.CurrentDispatcher.InvokeShutdown(); // without it the process takes two more seconds to end
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Toggle()
        {
            if (widget == null) widget = new Widget();
            widget.Toggle();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MSG { public IntPtr hwnd; public int message; public IntPtr wParam, lParam; public int time, x, y; }

    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr hwnd, int min, int max);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport("user32.dll")] static extern void PostQuitMessage(int code);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, int message, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, int modifiers, int key);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);
}
