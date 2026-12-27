using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Bureaustijl.Services
{
    /// <summary>Kleur, doorzichtigheid en uitlijning van de taakbalk.</summary>
    static class Taskbar
    {
        const string ConfigKey = @"Software\Bureaustijl\Taskbar";
        const string ModuleKey = @"Software\Bureaustijl\Module";
        static readonly DispatcherTimer Timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        // "Alle toepassingspakketten" en "alle beperkte toepassingspakketten"
        static readonly SecurityIdentifier[] SandboxedApps = { new SecurityIdentifier("S-1-15-2-1"), new SecurityIdentifier("S-1-15-2-2") };
        static uint injectedInto;
        static DateTime injectedAt;
        static bool win10Styled, readable;
        static IntPtr module;

        public static event Action StatusChanged;

        static Taskbar() { Timer.Tick += (s, e) => StyleWindows10(); }

        public static bool NeedsModule(BarSettings bar) => Native.IsWindows11 && (bar.Mode != BarMode.Normal || bar.Align == BarAlign.Right);

        public static void Apply()
        {
            var bar = Settings.Current.Look.Bar;
            if (bar.Align != BarAlign.Unchanged && Native.IsWindows11)
            {
                // Bij "rechts" laten we Windows centreren (het startmenu opent dan in het midden) en schuift de module de iconen op.
                int wanted = bar.Align == BarAlign.Left ? 0 : 1;
                if (RegistryTweaks.Get(RegistryTweaks.Advanced, "TaskbarAl", 1) != wanted)
                    RegistryTweaks.Set(RegistryTweaks.Advanced, "TaskbarAl", wanted);
            }

            WriteConfig(bar);
            LetStartMenuRead();
            if (Native.IsWindows11)
            {
                if (NeedsModule(bar) && !Settings.Current.ModuleBlocked) Inject();
            }
            else if (bar.Mode != BarMode.Normal) { Timer.Start(); StyleWindows10(); }
            else if (win10Styled) { Timer.Stop(); SetAccent(0, 0); win10Styled = false; }
            StartMenu.Apply();
            StatusChanged?.Invoke();
        }

        public static void RaiseStatus() => StatusChanged?.Invoke();

        static uint WithOpacity(uint color, int percent) => (color & 0xFFFFFF) | (uint)Math.Round(percent * 2.55) << 24;

        static void WriteConfig(BarSettings bar)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(ConfigKey))
            {
                void Put(string name, uint value) => k.SetValue(name, unchecked((int)value), RegistryValueKind.DWord);
                bool rainbow = bar.Mode == BarMode.Rainbow, old = NeedsRestart(bar);
                Put("Mode", (uint)(old ? BarMode.Gradient : bar.Mode));
                Put("Color", WithOpacity(old && rainbow ? 0xFFE5484D : bar.Color, bar.Opacity));
                Put("Color2", WithOpacity(old && rainbow ? 0xFF8A4FD3 : bar.Color2, bar.Opacity));
                Put("HideLine", bar.HideLine ? 1u : 0u);
                Put("AlignRight", bar.Align == BarAlign.Right ? 1u : 0u);
                Put("ColorStart", StartMenu.Wanted ? 1u : 0u);
                Put("AppPid", (uint)Process.GetCurrentProcess().Id);
            }
        }

        /// <summary>Het startmenu draait in een afgeschermde omgeving en krijgt hier leesrecht op onze instellingen, en verder niets.</summary>
        static void LetStartMenuRead()
        {
            if (readable || !StartMenu.Wanted) return;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(ConfigKey, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.ReadKey | RegistryRights.ChangePermissions))
                {
                    var access = k.GetAccessControl(AccessControlSections.Access);
                    foreach (var app in SandboxedApps) access.AddAccessRule(new RegistryAccessRule(app, RegistryRights.ReadKey, AccessControlType.Allow));
                    k.SetAccessControl(access);
                }
                readable = true;
            }
            catch (Exception x) { App.Log(x); } // dan alleen geen gekleurd startmenu
        }

        /// <summary>Taakbalk terug naar normaal, ook als het programma afsluit.</summary>
        public static void Release()
        {
            Timer.Stop();
            StartMenu.Stop();
            if (win10Styled) SetAccent(0, 0);
            using (var k = Registry.CurrentUser.CreateSubKey(ConfigKey)) k.SetValue("AppPid", 0, RegistryValueKind.DWord);
        }

        /// <summary>Verkenner is opnieuw gestart. Gebeurt dat vlak na het laden van de module, dan is die waarschijnlijk de oorzaak.</summary>
        public static void ExplorerRestarted()
        {
            if (injectedInto != 0 && DateTime.UtcNow - injectedAt < TimeSpan.FromSeconds(20))
            {
                Settings.Current.ModuleBlocked = true;
                Settings.Save();
            }
            injectedInto = 0;
            Apply();
        }

        static void Inject()
        {
            var bar = Native.FindWindow("Shell_TrayWnd", null);
            if (bar == IntPtr.Zero) return;
            uint thread = Native.GetWindowThreadProcessId(bar, out uint pid);
            if (pid == injectedInto) return;
            if (LoadedIn(pid)) { injectedInto = pid; injectedAt = DateTime.MinValue; return; }

            var hook = HookThread(thread);
            if (hook == IntPtr.Zero) return;
            injectedInto = pid;
            injectedAt = DateTime.UtcNow;
            Native.SendMessageTimeout(bar, 0, IntPtr.Zero, IntPtr.Zero, 2, 3000, out _);
            Native.UnhookWindowsHookEx(hook);

            var check = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            int ticks = 0;
            check.Tick += (s, e) => { StatusChanged?.Invoke(); if (++ticks > 35 || ModuleState() >= 2) check.Stop(); };
            check.Start();
        }

        /// <summary>Laat Windows de module laden in het programma waar deze thread bij hoort.</summary>
        public static IntPtr HookThread(uint thread)
        {
            if (module == IntPtr.Zero) module = Native.LoadLibrary(ExtractModule());
            var proc = module == IntPtr.Zero ? IntPtr.Zero : Native.GetProcAddress(module, "BureaustijlHook");
            const int WH_CALLWNDPROC = 4;
            return proc == IntPtr.Zero ? IntPtr.Zero : Native.SetWindowsHookEx(WH_CALLWNDPROC, proc, module, thread);
        }

        static int ReadModule(string name)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(ModuleKey)) return k?.GetValue(name) is int v ? v : 0;
        }

        /// <summary>Na een update draait in Verkenner nog de vorige module, die de nieuwste stijlen niet kent.</summary>
        static bool NeedsRestart(BarSettings bar)
        {
            if (!Native.IsWindows11 || bar.Mode <= BarMode.Stripes) return false;
            Native.GetWindowThreadProcessId(Native.FindWindow("Shell_TrayWnd", null), out uint pid);
            return pid != 0 && LoadedIn(pid) && ReadModule("Version") < 1;
        }

        static bool LoadedIn(uint pid) => ReadModule("State") == 2 && unchecked((uint)ReadModule("ExplorerPid")) == pid;

        /// <summary>0 = niet geladen, 1 = bezig, 2 = klaar, 3 = mislukt.</summary>
        static int ModuleState() => injectedInto != 0 && unchecked((uint)ReadModule("ExplorerPid")) == injectedInto ? ReadModule("State") : 0;

        public static string Status()
        {
            var bar = Settings.Current.Look.Bar;
            if (!NeedsModule(bar)) return null;
            if (Settings.Current.ModuleBlocked) return "Uitgeschakeld: Verkenner startte opnieuw op vlak nadat de stijl was geladen. Zet hem hieronder weer aan om het nog eens te proberen.";
            switch (ModuleState())
            {
                case 2: return NeedsRestart(bar) ? "Deze nieuwe kleurstijl zie je pas helemaal nadat je de pc opnieuw hebt gestart. Tot dan krijg je een gewoon kleurverloop." : null;
                case 3: return $"Deze Windows-versie (build {Native.Build}) laat de stijl niet toe. Foutcode 0x{ReadModule("Result"):X8}.";
                default: return injectedInto == 0 ? "De taakbalk is niet gevonden of niet bereikbaar." : "De stijl wordt geladen…";
            }
        }

        static string ExtractModule()
        {
            byte[] data;
            using (var stream = typeof(Taskbar).Assembly.GetManifestResourceStream("BureaustijlTaakbalk.dll"))
            using (var memory = new MemoryStream()) { stream.CopyTo(memory); data = memory.ToArray(); }
            string hash;
            using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(data), 0, 6).Replace("-", "").ToLowerInvariant();
            var folder = Path.Combine(Settings.Folder, "module");
            var path = Path.Combine(folder, "taakbalk-" + hash + ".dll");
            Directory.CreateDirectory(folder);
            if (!File.Exists(path) || new FileInfo(path).Length != data.Length) File.WriteAllBytes(path, data);
            try
            {
                var access = File.GetAccessControl(path, AccessControlSections.Access);
                foreach (var app in SandboxedApps) access.AddAccessRule(new FileSystemAccessRule(app, FileSystemRights.ReadAndExecute, AccessControlType.Allow));
                File.SetAccessControl(path, access);
            }
            catch (Exception x) { App.Log(x); } // dan alleen geen gekleurd startmenu
            return path;
        }

        // Windows 10 heeft hiervoor een (niet-gedocumenteerde) vensterinstelling, die Verkenner af en toe terugzet.
        static void StyleWindows10()
        {
            var bar = Settings.Current.Look.Bar;
            uint argb = WithOpacity(bar.Color, bar.Opacity);
            if (bar.Mode == BarMode.Acrylic && argb >> 24 == 0) argb |= 0x01000000; // volledig doorzichtig acryl tekent niet
            uint abgr = argb & 0xFF00FF00 | (argb & 0xFF) << 16 | argb >> 16 & 0xFF;
            SetAccent(bar.Mode == BarMode.Acrylic ? 4 : 2, abgr);
            win10Styled = true;
        }

        static void SetAccent(int state, uint color)
        {
            var policy = new AccentPolicy { State = state, Flags = state == 0 ? 0 : 2, Color = color };
            int size = Marshal.SizeOf(policy);
            var memory = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(policy, memory, false);
                var data = new WindowCompositionData { Attribute = 19, Data = memory, Size = (IntPtr)size };
                foreach (var bar in Native.Taskbars())
                {
                    Native.SetWindowCompositionAttribute(bar, ref data);
                    if (state == 0) Native.SendNotifyMessage(bar, 0x031E, (IntPtr)1, null); // WM_DWMCOMPOSITIONCHANGED: opnieuw tekenen
                }
            }
            finally { Marshal.FreeHGlobal(memory); }
        }
    }
}
