using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Bureaustijl
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left, Top, Right, Bottom;
        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    internal static class Native
    {
        public const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        public const int WS_CHILD = 0x40000000, WS_POPUP = unchecked((int)0x80000000), WS_VISIBLE = 0x10000000;
        public const int WS_CLIPCHILDREN = 0x02000000, WS_CLIPSIBLINGS = 0x04000000;
        public const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80;
        public const int WS_EX_NOACTIVATE = 0x08000000, WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
        public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40, SWP_FRAMECHANGED = 0x20, SWP_NOOWNERZORDER = 0x200;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1), HWND_BROADCAST = new IntPtr(0xffff);

        public delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);
        public delegate void WinEventProc(IntPtr hook, uint what, IntPtr window, int item, int child, uint thread, uint time);
        public delegate bool MonitorProc(IntPtr monitor, IntPtr hdc, ref RECT rect, IntPtr data);

        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32")] public static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
        [DllImport("user32")] public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorProc proc, IntPtr data);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFOEX info);
        [DllImport("user32")] public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32")] public static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32")] public static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32")] public static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] public static extern IntPtr GetParent(IntPtr hwnd);
        [DllImport("user32", SetLastError = true)] public static extern IntPtr SetParent(IntPtr child, IntPtr parent);
        [DllImport("user32", SetLastError = true)] public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32")] public static extern bool ScreenToClient(IntPtr hwnd, ref POINT point);
        [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
        [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
        [DllImport("user32")] public static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
        [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool SendNotifyMessage(IntPtr hwnd, uint msg, IntPtr w, string l);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string name);
        [DllImport("user32", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, IntPtr proc, IntPtr module, uint thread);
        [DllImport("user32")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32")] public static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionData data);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern IntPtr LoadLibrary(string path);
        [DllImport("kernel32", CharSet = CharSet.Ansi)] public static extern IntPtr GetProcAddress(IntPtr module, string name);
        [DllImport("shell32")] public static extern IntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);
        [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
        [DllImport("dwmapi")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr GetProp(IntPtr hwnd, string name);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
        [DllImport("kernel32")] public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32")] public static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref int size);
        [DllImport("kernel32")] public static extern bool SetProcessInformation(IntPtr process, int kind, ref PowerThrottling info, int size);
        [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern void SHChangeNotify(int what, uint flags, string first, string second);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool WritePrivateProfileString(string part, string key, string value, string file);
        [DllImport("user32")] public static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEventProc proc, uint process, uint thread, uint flags);
        [DllImport("user32")] public static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("ntdll")] public static extern int RtlGetVersion(ref OSVERSIONINFO info);

        public static string ClassOf(IntPtr hwnd)
        {
            var text = new StringBuilder(128);
            GetClassName(hwnd, text, text.Capacity);
            return text.ToString();
        }

        public static int Build { get; } = ReadBuild();
        public static bool IsWindows11 => Build >= 22000;

        static int ReadBuild()
        {
            var info = new OSVERSIONINFO { Size = Marshal.SizeOf(typeof(OSVERSIONINFO)) };
            return RtlGetVersion(ref info) == 0 ? info.Build : 0;
        }

        /// <summary>Alle taakbalken: die van het hoofdscherm eerst, daarna die van de andere schermen.</summary>
        public static List<IntPtr> Taskbars()
        {
            var list = new List<IntPtr>();
            var main = FindWindow("Shell_TrayWnd", null);
            if (main != IntPtr.Zero) list.Add(main);
            var other = IntPtr.Zero;
            while ((other = FindWindowEx(IntPtr.Zero, other, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) list.Add(other);
            return list;
        }

        /// <summary>Staat er op dit scherm een venster op volledig scherm vooraan?</summary>
        public static bool IsFullScreen(IntPtr monitor, RECT bounds) => Covers(GetForegroundWindow(), monitor, bounds);

        /// <summary>Draait er op een van de schermen een spel of video op volledig scherm?</summary>
        public static bool AnyFullScreen()
        {
            var front = GetForegroundWindow();
            if (front == IntPtr.Zero) return false;
            var monitor = MonitorFromWindow(front, 2);
            var info = new MONITORINFOEX { Size = Marshal.SizeOf(typeof(MONITORINFOEX)) };
            return GetMonitorInfo(monitor, ref info) && Covers(front, monitor, info.Monitor);
        }

        /// <summary>Is er van het bureaublad op dit scherm (bijna) niets meer te zien? Ook met meerdere vensters naast elkaar.</summary>
        public static bool IsHidden(RECT area)
        {
            const int Columns = 16, Rows = 9;
            var seen = new bool[Columns * Rows];
            int left = seen.Length;
            EnumWindows((hwnd, _) =>
            {
                if (!IsSolid(hwnd)) return true;
                GetWindowRect(hwnd, out var r);
                for (int i = 0; i < seen.Length; i++)
                {
                    if (seen[i]) continue;
                    int x = area.Left + (int)((i % Columns + 0.5) * area.Width / Columns), y = area.Top + (int)((i / Columns + 0.5) * area.Height / Rows);
                    if (x < r.Left || x >= r.Right || y < r.Top || y >= r.Bottom) continue;
                    seen[i] = true;
                    left--;
                }
                return left > 0;
            }, IntPtr.Zero);
            return left == 0;
        }

        static bool Covers(IntPtr hwnd, IntPtr monitor, RECT bounds)
        {
            if (MonitorFromWindow(hwnd, 0) != monitor || !IsSolid(hwnd)) return false;
            GetWindowRect(hwnd, out var r);
            // Een gemaximaliseerd venster steekt met zijn rand buiten het scherm; volledig scherm past precies.
            return r.Left <= bounds.Left && r.Top <= bounds.Top && r.Right >= bounds.Right && r.Bottom >= bounds.Bottom && (!IsZoomed(hwnd) || r.Equals(bounds));
        }

        /// <summary>Gewoon, zichtbaar programmavenster dat het bureaublad erachter afdekt.</summary>
        static bool IsSolid(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd) || IsIconic(hwnd)) return false;
            int ex = (int)(long)GetWindowLongPtr(hwnd, GWL_EXSTYLE);
            if ((ex & (WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW)) != 0) return false;
            if (DwmGetWindowAttribute(hwnd, 14, out int cloaked, 4) == 0 && cloaked != 0) return false;
            var cls = ClassOf(hwnd);
            return !(cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" || cls == "Windows.UI.Core.CoreWindow" || cls == "XamlExplorerHostIslandWindow");
        }
    }

    [StructLayout(LayoutKind.Sequential)] public struct PowerThrottling { public int Version, Mask, State; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX
    {
        public int Size; public RECT Monitor, Work; public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [StructLayout(LayoutKind.Sequential)] public struct APPBARDATA { public int Size; public IntPtr Hwnd; public uint Callback, Edge; public RECT Rect; public IntPtr Param; }
    [StructLayout(LayoutKind.Sequential)] public struct AccentPolicy { public int State, Flags; public uint Color; public int Animation; }
    [StructLayout(LayoutKind.Sequential)] public struct WindowCompositionData { public int Attribute; public IntPtr Data; public IntPtr Size; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct OSVERSIONINFO { public int Size, Major, Minor, Build, Platform; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string ServicePack; }

    public sealed class Screen
    {
        public IntPtr Handle;
        public string Device;      // \\.\DISPLAY1
        public string WallpaperId; // apparaatpad van IDesktopWallpaper, blijft gelijk na herstarten
        public RECT Bounds, Work;
        public bool Primary;
        public int Number;
        public string Key => WallpaperId ?? Device;

        public static List<Screen> All()
        {
            var list = new List<Screen>();
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr m, IntPtr dc, ref RECT r, IntPtr d) =>
            {
                var info = new MONITORINFOEX { Size = Marshal.SizeOf(typeof(MONITORINFOEX)) };
                if (Native.GetMonitorInfo(m, ref info))
                    list.Add(new Screen { Handle = m, Device = info.Device, Bounds = info.Monitor, Work = info.Work, Primary = (info.Flags & 1) != 0 });
                return true;
            }, IntPtr.Zero);
            list.Sort((a, b) => a.Bounds.Left != b.Bounds.Left ? a.Bounds.Left.CompareTo(b.Bounds.Left) : a.Bounds.Top.CompareTo(b.Bounds.Top));
            for (int i = 0; i < list.Count; i++) list[i].Number = i + 1;
            Services.StaticWallpaper.FillIds(list);
            return list;
        }
    }
}
