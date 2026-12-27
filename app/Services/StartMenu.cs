using System;
using System.IO;
using System.Text;
using System.Windows.Threading;

namespace Bureaustijl.Services
{
    /// <summary>
    /// Laadt de stijlmodule in het startmenu. Dat is een apart, afgeschermd programma van Windows dat slaapt zolang het
    /// menu dicht is; daarom blijven we klaarstaan tot de module bij het openen echt geladen is.
    /// </summary>
    static class StartMenu
    {
        const string StatusProperty = "Bureaustijl.Status"; // 1 = bezig, 2 = klaar, 3 = mislukt
        static readonly DispatcherTimer Timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        static IntPtr window, hook;
        static uint process;
        static int state, vanished;
        static DateTime loadedAt;

        static StartMenu() { Timer.Tick += (s, e) => { try { Follow(); } catch (Exception x) { App.Log(x); } }; }

        public static bool Wanted
        {
            get { var s = Settings.Current; return Native.IsWindows11 && !s.PlainStart && !s.StartBlocked && s.Look.Bar.Mode != BarMode.Normal; }
        }

        public static void Apply()
        {
            if (!Wanted) { Stop(); return; }
            Timer.Start();
            Follow();
        }

        public static void Stop() { Timer.Stop(); Unhook(); }

        public static string Status()
        {
            if (Settings.Current.StartBlocked) return "Het startmenu kleurt niet meer mee, omdat het vlak na het laden van de stijl stopte.";
            return Wanted && state == 3 ? "Deze Windows-versie laat een gekleurd startmenu niet toe. De taakbalk werkt wel." : null;
        }

        static void Follow()
        {
            if (window != IntPtr.Zero && Native.IsWindow(window))
            {
                int now = (int)(long)Native.GetProp(window, StatusProperty);
                if (now == state) return;
                state = now;
                if (state != 0 && loadedAt == default) loadedAt = DateTime.UtcNow;
                if (state >= 2) Unhook();
                Taskbar.RaiseStatus();
                return;
            }

            if (window != IntPtr.Zero)
            {
                // Het startmenu is gestopt. Kan dat aan ons liggen, dan laten we het voortaan met rust.
                bool suspicious = state == 1 || state == 2 && DateTime.UtcNow - loadedAt < TimeSpan.FromSeconds(25);
                vanished = state == 0 ? vanished + 1 : 0;
                Unhook();
                window = IntPtr.Zero;
                state = 0;
                loadedAt = default;
                if (suspicious || vanished >= 2)
                {
                    Settings.Current.StartBlocked = true;
                    Settings.Save();
                    Timer.Stop();
                    Taskbar.RaiseStatus();
                    return;
                }
            }

            window = Find(out uint thread, out process);
            if (window == IntPtr.Zero) return;
            state = (int)(long)Native.GetProp(window, StatusProperty);
            if (state >= 2) { loadedAt = DateTime.MinValue.AddDays(1); return; } // nog geladen van de vorige keer
            hook = Taskbar.HookThread(thread);
            Native.PostMessage(window, 0, IntPtr.Zero, IntPtr.Zero);
        }

        static void Unhook()
        {
            if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        }

        static IntPtr Find(out uint thread, out uint pid)
        {
            var w = IntPtr.Zero;
            while ((w = Native.FindWindowEx(IntPtr.Zero, w, "Windows.UI.Core.CoreWindow", null)) != IntPtr.Zero)
            {
                thread = Native.GetWindowThreadProcessId(w, out pid);
                if (NameOf(pid).Equals("StartMenuExperienceHost.exe", StringComparison.OrdinalIgnoreCase)) return w;
            }
            thread = pid = 0;
            return IntPtr.Zero;
        }

        static string NameOf(uint pid)
        {
            var handle = Native.OpenProcess(0x1000, false, pid); // alleen beperkte informatie opvragen
            if (handle == IntPtr.Zero) return "";
            try
            {
                var path = new StringBuilder(1024);
                int size = path.Capacity;
                return Native.QueryFullProcessImageName(handle, 0, path, ref size) ? Path.GetFileName(path.ToString()) : "";
            }
            finally { Native.CloseHandle(handle); }
        }
    }
}
