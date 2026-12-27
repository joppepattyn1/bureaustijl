using System;
using Microsoft.Win32;

namespace Bureaustijl.Services
{
    /// <summary>Windows-instellingen in het register van de gebruiker. De beginwaarde wordt een keer bewaard voor de herstelknop.</summary>
    static class RegistryTweaks
    {
        public const string Advanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        public const string Explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer";
        public const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        public const string Search = @"Software\Microsoft\Windows\CurrentVersion\Search";
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static int Get(string key, string name, int fallback)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(key)) return k?.GetValue(name) is int v ? v : fallback;
        }

        public static void Set(string key, string name, int value)
        {
            var id = key + "|" + name;
            if (!Settings.Current.Original.Registry.ContainsKey(id))
            {
                Settings.Current.Original.Registry[id] = Get(key, name, -1);
                Settings.Save();
            }
            using (var k = Registry.CurrentUser.CreateSubKey(key)) k.SetValue(name, value, RegistryValueKind.DWord);
            Announce(key);
        }

        static void Announce(string key)
        {
            const uint WM_SETTINGCHANGE = 0x1A;
            Native.SendNotifyMessage(Native.HWND_BROADCAST, WM_SETTINGCHANGE, IntPtr.Zero, key == Personalize ? "ImmersiveColorSet" : "TraySettings");
        }

        public static void RestoreAll()
        {
            foreach (var item in Settings.Current.Original.Registry)
            {
                var parts = item.Key.Split('|');
                using (var k = Registry.CurrentUser.CreateSubKey(parts[0]))
                {
                    if (item.Value == -1) k.DeleteValue(parts[1], false);
                    else k.SetValue(parts[1], item.Value, RegistryValueKind.DWord);
                }
                Announce(parts[0]);
            }
            Settings.Current.Original.Registry.Clear();
            if (Settings.Current.Original.AutoHide != -1) AutoHideTaskbar = Settings.Current.Original.AutoHide == 1;
            Settings.Current.Original.AutoHide = -1;
        }

        public static bool AutoStart
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(Run)) return k?.GetValue("Bureaustijl") != null; }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Run))
                {
                    if (value) k.SetValue("Bureaustijl", "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --stil");
                    else k.DeleteValue("Bureaustijl", false);
                }
            }
        }

        public static bool AutoHideTaskbar
        {
            get { var d = Bar(); return ((long)Native.SHAppBarMessage(4, ref d) & 1) != 0; }
            set
            {
                if (Settings.Current.Original.AutoHide == -1) { Settings.Current.Original.AutoHide = AutoHideTaskbar ? 1 : 0; Settings.Save(); }
                var d = Bar();
                d.Param = new IntPtr(value ? 1 : 0);
                Native.SHAppBarMessage(10, ref d);
            }
        }

        static APPBARDATA Bar() => new APPBARDATA { Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(APPBARDATA)), Hwnd = Native.FindWindow("Shell_TrayWnd", null) };
    }
}
