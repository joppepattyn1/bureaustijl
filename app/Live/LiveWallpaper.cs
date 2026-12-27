using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Bureaustijl.Live
{
    /// <summary>Plaatst per scherm een venster achter de bureaubladpictogrammen.</summary>
    static class LiveWallpaper
    {
        static readonly Dictionary<string, LiveWindow> Windows = new Dictionary<string, LiveWindow>();
        static readonly DispatcherTimer Timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        public static string LastError { get; private set; }

        static bool locked;
        static int tick;
        public static bool ShowsVideo => Settings.Current.Look.Live.Values.Any(l => l.Kind == LiveKind.Video);

        static LiveWallpaper()
        {
            Timer.Tick += (s, e) => Watch();
            Microsoft.Win32.SystemEvents.SessionSwitch += (s, e) =>
            {
                if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) locked = true;
                else if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock) locked = false;
            };
        }

        public static bool Locked => locked;

        public static void Apply(bool rebuild = false)
        {
            LastError = null;
            if (rebuild) CloseAll();
            var screens = Screen.All();
            foreach (var key in Windows.Keys.ToList())
            {
                var screen = screens.Find(s => s.Key == key);
                if (screen == null || !Windows[key].Shows(Settings.Current.LiveFor(key), screen)) { Windows[key].Dispose(); Windows.Remove(key); }
            }
            foreach (var screen in screens)
            {
                var live = Settings.Current.LiveFor(screen.Key);
                if (live.Kind == LiveKind.None || Windows.ContainsKey(screen.Key)) continue;
                if (live.Kind == LiveKind.Video && !File.Exists(live.Source)) { LastError = "De video is niet gevonden: " + live.Source; continue; }
                var window = new LiveWindow(live.Clone(), screen);
                if (window.Attach()) Windows[screen.Key] = window;
                else { window.Dispose(); LastError = "Windows liet geen venster achter de pictogrammen toe."; }
            }
            if (Windows.Count > 0) Timer.Start(); else Timer.Stop();
        }

        public static void CloseAll()
        {
            foreach (var w in Windows.Values) w.Dispose();
            Windows.Clear();
        }

        static void Watch()
        {
            if (Windows.Values.Any(w => !w.IsAlive)) { Apply(true); return; }
            if (tick++ % 30 == 0) Pace.OnBattery = Forms.SystemInformation.PowerStatus.PowerLineStatus == Forms.PowerLineStatus.Offline;
            // Bij een spel op volledig scherm staat alles stil, ook op je andere schermen.
            bool rest = locked || Settings.Current.PauseWhenCovered && Native.AnyFullScreen();
            foreach (var w in Windows.Values)
            {
                if (tick % 5 == 0) w.KeepInPlace();
                w.Playing = !rest && !(Settings.Current.PauseWhenCovered && Native.IsHidden(w.Screen.Work));
            }
        }
    }

    sealed class LiveWindow : IDisposable
    {
        // Gewoon Win32-venster dat als "layered" kind in het bureaublad hangt. WPF staat dat voor zijn eigen
        // vensters niet toe, daarom zit de WPF-inhoud er als tweede venster in.
        sealed class Host : Forms.NativeWindow { }

        readonly Host host = new Host();
        readonly LiveSettings live;
        public Screen Screen { get; }
        HwndSource source;
        SceneView scene; MediaElement video;
        IntPtr parent, icons;
        bool playing;

        public LiveWindow(LiveSettings live, Screen screen) { this.live = live; Screen = screen; }

        public bool Shows(LiveSettings other, Screen s) =>
            other.Kind == live.Kind && other.Source == live.Source && s.Bounds.Equals(Screen.Bounds);

        public bool IsAlive => Native.IsWindow(host.Handle) && Native.IsWindow(parent);

        public bool Attach()
        {
            if (!FindDesktop(out parent, out icons)) return false;
            host.CreateHandle(new Forms.CreateParams
            {
                Caption = "Bureaustijl live achtergrond",
                Style = Native.WS_POPUP | Native.WS_CLIPCHILDREN | Native.WS_CLIPSIBLINGS,
                ExStyle = Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE,
                X = Screen.Bounds.Left, Y = Screen.Bounds.Top, Width = Screen.Bounds.Width, Height = Screen.Bounds.Height,
            });
            var h = host.Handle;
            Native.SetWindowLongPtr(h, Native.GWL_STYLE, (IntPtr)(Native.WS_CHILD | Native.WS_CLIPCHILDREN | Native.WS_CLIPSIBLINGS));
            Native.SetParent(h, parent);
            if (Native.GetParent(h) != parent) return false;
            // Pas na SetParent "layered" maken. Een venster dat dat al eerder was, blijft in Windows 11 26H2 onzichtbaar.
            Native.SetWindowLongPtr(h, Native.GWL_EXSTYLE, (IntPtr)((long)Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE) | Native.WS_EX_LAYERED));
            if (((long)Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE) & Native.WS_EX_LAYERED) == 0) return false;
            Native.SetLayeredWindowAttributes(h, 0, 255, 2);

            source = new HwndSource(new HwndSourceParameters("Bureaustijl")
            {
                ParentWindow = h,
                WindowStyle = Native.WS_CHILD | Native.WS_VISIBLE,
                PositionX = 0, PositionY = 0, Width = Screen.Bounds.Width, Height = Screen.Bounds.Height,
            });
            source.RootVisual = Content();
            KeepInPlace();
            Playing = true;
            return true;
        }

        Visual Content()
        {
            var root = new Grid { Background = Brushes.Black };
            if (live.Kind == LiveKind.Scene) root.Children.Add(scene = new SceneView(live.Source));
            else
            {
                video = new MediaElement
                {
                    LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close, IsMuted = true, Volume = 0,
                    Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Source = new Uri(live.Source),
                };
                video.MediaEnded += (s, e) => { video.Position = TimeSpan.FromMilliseconds(1); video.Play(); };
                video.MediaFailed += (s, e) => root.Children.Add(new TextBlock
                {
                    Text = "Deze video kan niet worden afgespeeld.\n" + e.ErrorException?.Message,
                    Foreground = Brushes.White, FontSize = 22, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
                });
                root.ClipToBounds = true;
                root.Children.Add(video);
            }
            return root;
        }

        public bool Playing
        {
            get => playing;
            set
            {
                if (playing == value) return;
                playing = value;
                if (scene != null) scene.Running = value;
                if (video != null) { if (value) video.Play(); else video.Pause(); }
            }
        }

        public void KeepInPlace()
        {
            var p = new POINT { X = Screen.Bounds.Left, Y = Screen.Bounds.Top };
            Native.ScreenToClient(parent, ref p);
            // In het nieuwe bureaublad van Windows 11 komt het venster net onder de pictogrammen, boven de gewone achtergrond.
            uint order = icons == IntPtr.Zero ? Native.SWP_NOZORDER : 0;
            Native.SetWindowPos(host.Handle, icons, p.X, p.Y, Screen.Bounds.Width, Screen.Bounds.Height, order | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
        }

        /// <summary>
        /// Windows kent twee opbouwen. Oud: de pictogrammen zitten in een eigen WorkerW en daarachter staat een lege WorkerW.
        /// Nieuw (Windows 11 24H2 en later): alles zit in Progman en wij moeten er tussenin.
        /// </summary>
        static bool FindDesktop(out IntPtr parent, out IntPtr icons)
        {
            parent = icons = IntPtr.Zero;
            var progman = Native.FindWindow("Progman", null);
            if (progman == IntPtr.Zero) return false;
            Native.SendMessageTimeout(progman, 0x052C, (IntPtr)0xD, (IntPtr)1, 0, 1000, out _);

            bool raised = ((long)Native.GetWindowLongPtr(progman, Native.GWL_EXSTYLE) & Native.WS_EX_NOREDIRECTIONBITMAP) != 0;
            var view = Native.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (raised && view != IntPtr.Zero) { parent = progman; icons = view; return true; }

            IntPtr behind = IntPtr.Zero;
            Native.EnumWindows((hwnd, _) =>
            {
                if (Native.FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null) == IntPtr.Zero) return true;
                behind = Native.FindWindowEx(IntPtr.Zero, hwnd, "WorkerW", null);
                return behind == IntPtr.Zero;
            }, IntPtr.Zero);
            if (behind != IntPtr.Zero) { parent = behind; return true; }
            if (view != IntPtr.Zero) { parent = progman; icons = view; return true; }
            return false;
        }

        public void Dispose()
        {
            Playing = false;
            video?.Close();
            source?.Dispose();
            if (host.Handle != IntPtr.Zero && Native.IsWindow(host.Handle)) host.DestroyHandle(); else host.ReleaseHandle();
        }
    }
}
