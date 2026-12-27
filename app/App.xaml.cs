using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Bureaustijl.Live;
using Bureaustijl.Services;
using Forms = System.Windows.Forms;

namespace Bureaustijl
{
    public partial class App : Application
    {
        Mutex single;
        EventWaitHandle showSignal;
        Forms.NotifyIcon tray;
        MainWindow window;
        HwndSource listener;
        uint taskbarCreated;
        DispatcherTimer displayTimer;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            int photos = Array.IndexOf(e.Args, "--schermafbeeldingen");
            if (photos >= 0) { Screenshots.Save(e.Args[photos + 1]); Shutdown(); return; }

            single = new Mutex(true, "Local\\Bureaustijl", out bool first);
            showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\Bureaustijl.Tonen");
            if (!first) { showSignal.Set(); Shutdown(); return; }

            DispatcherUnhandledException += (s, x) => { Log(x.Exception); x.Handled = true; };
            AppDomain.CurrentDomain.UnhandledException += (s, x) => Log(x.ExceptionObject as Exception);
            ThreadPool.RegisterWaitForSingleObject(showSignal, (s, t) => Dispatcher.BeginInvoke((Action)ShowWindow), null, -1, false);

            Settings.Load();
            int theme = Array.IndexOf(e.Args, "--thema");
            if (theme >= 0 && theme + 1 < e.Args.Length) { Theme.All.Find(t => t.Id == e.Args[theme + 1])?.Use(); Settings.Save(); }
            StartListener();
            StartTray();
            ApplyAll();
            if (!e.Args.Contains("--stil")) ShowWindow();
        }

        public static void ApplyAll(bool rebuildLive = false)
        {
            Try(Taskbar.Apply);
            Try(() => LiveWallpaper.Apply(rebuildLive));
            Try(TaskbarDecor.Apply);
        }

        static void Try(Action action) { try { action(); } catch (Exception x) { Log(x); } }

        public static void Log(Exception x)
        {
            try
            {
                Directory.CreateDirectory(Settings.Folder);
                var path = Path.Combine(Settings.Folder, "fouten.txt");
                if (File.Exists(path) && new FileInfo(path).Length > 500_000) File.Delete(path);
                File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} build {Native.Build}\r\n{x}\r\n\r\n");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>Onzichtbaar hoofdvenster dat hoort wanneer Verkenner herstart of de schermen veranderen.</summary>
        void StartListener()
        {
            taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
            listener = new HwndSource(new HwndSourceParameters("Bureaustijl luisteraar") { WindowStyle = Native.WS_POPUP, Width = 0, Height = 0, ExtendedWindowStyle = Native.WS_EX_TOOLWINDOW });
            displayTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            displayTimer.Tick += (s, e) => { displayTimer.Stop(); Try(() => LiveWallpaper.Apply(true)); window?.ScreensChanged(); };
            listener.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (msg == taskbarCreated) { Try(Taskbar.ExplorerRestarted); displayTimer.Stop(); displayTimer.Start(); }
                else if (msg == 0x7E) { displayTimer.Stop(); displayTimer.Start(); } // WM_DISPLAYCHANGE
                return IntPtr.Zero;
            });
        }

        void StartTray()
        {
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Bureaustijl openen", null, (s, e) => ShowWindow());
            menu.Items.Add("Afsluiten", null, (s, e) => Quit());
            tray = new Forms.NotifyIcon { Text = "Bureaustijl", Visible = true, ContextMenuStrip = menu, Icon = new System.Drawing.Icon(GetResourceStream(new Uri("Bureaustijl.ico", UriKind.Relative)).Stream) };
            tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) ShowWindow(); };
        }

        void ShowWindow()
        {
            if (window == null) { window = new MainWindow(); window.Closed += (s, e) => window = null; }
            window.Show();
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
        }

        public void Quit()
        {
            Try(TaskbarDecor.CloseAll);
            Try(LiveWallpaper.CloseAll);
            Try(Taskbar.Release);
            if (tray != null) tray.Visible = false;
            Shutdown();
        }

        protected override void OnSessionEnding(SessionEndingCancelEventArgs e) { Try(Settings.Save); base.OnSessionEnding(e); }
    }
}
