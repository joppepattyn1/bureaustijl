using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Bureaustijl.Services
{
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string path);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint index);
        uint GetMonitorDevicePathCount();
        [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor, out RECT rect);
        void SetBackgroundColor(uint color);
        uint GetBackgroundColor();
        void SetPosition(int position);
        int GetPosition();
    }

    /// <summary>Gewone foto als achtergrond, per scherm.</summary>
    static class StaticWallpaper
    {
        static IDesktopWallpaper Create() =>
            (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));

        public static void FillIds(List<Screen> screens)
        {
            try
            {
                var api = Create();
                for (uint i = 0, n = api.GetMonitorDevicePathCount(); i < n; i++)
                {
                    var id = api.GetMonitorDevicePathAt(i);
                    if (api.GetMonitorRECT(id, out var r) != 0) continue; // losgekoppeld scherm
                    var screen = screens.Find(s => s.Bounds.Left == r.Left && s.Bounds.Top == r.Top);
                    if (screen != null) screen.WallpaperId = id;
                }
            }
            catch (Exception) { /* zonder deze Windows-dienst blijft de schermnaam de sleutel */ }
        }

        public static string Get(Screen screen)
        {
            try { return screen.WallpaperId == null ? null : Create().GetWallpaper(screen.WallpaperId); }
            catch (Exception) { return null; }
        }

        public static int Position
        {
            get { try { return Create().GetPosition(); } catch (Exception) { return 4; } }
            set { Remember(); Create().SetPosition(value); }
        }

        public static void Set(Screen screen, string path)
        {
            Remember();
            Create().SetWallpaper(screen.WallpaperId, path);
        }

        static void Remember()
        {
            var original = Settings.Current.Original;
            if (original.WallpaperPosition != -1) return;
            foreach (var s in Screen.All())
                if (s.WallpaperId != null) original.Wallpapers[s.WallpaperId] = Get(s) ?? "";
            original.WallpaperPosition = Position;
            Settings.Save();
        }

        public static void Restore()
        {
            var original = Settings.Current.Original;
            if (original.WallpaperPosition == -1) return;
            var api = Create();
            foreach (var p in original.Wallpapers)
                if (p.Value.Length > 0 && System.IO.File.Exists(p.Value))
                    try { api.SetWallpaper(p.Key, p.Value); } catch (COMException) { /* scherm niet meer aangesloten */ }
            api.SetPosition(original.WallpaperPosition);
            original.Wallpapers.Clear();
            original.WallpaperPosition = -1;
        }
    }
}
