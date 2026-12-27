using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Threading;

namespace Bureaustijl.Services
{
    /// <summary>
    /// Kleur en hoeken van de vensters van Verkenner, via de gewone vensterinstellingen van Windows 11. Hiervoor wordt
    /// niets in Verkenner geladen. Verkenner zet zijn kleur bij elke wissel van venster terug; daarom volgen we die wissels.
    /// </summary>
    static class ExplorerStyle
    {
        const int Corner = 33, Border = 34, Caption = 35, Text = 36, Backdrop = 38, Standard = -1;
        const int NoBackdrop = 1, TabbedBackdrop = 4;
        static readonly DispatcherTimer Timer = new DispatcherTimer();
        static readonly int[] Again = { 30, 220, 900, 2500 }; // milliseconden na een wissel
        static readonly Dictionary<IntPtr, int> Styled = new Dictionary<IntPtr, int>(); // met de achtergrondsoort die Verkenner zelf koos
        static readonly Native.WinEventProc Changed = (h, e, w, o, c, t, m) => Soon();
        static IntPtr hook;
        static int turn;

        static ExplorerStyle() { Timer.Tick += (s, e) => Tick(); }

        static ExplorerSettings S => Settings.Current.Explorer;
        static bool Wanted => Native.IsWindows11 && (S.Tint || S.Corners != Corners.Standard);

        public static void Apply()
        {
            if (!Wanted) { Release(); return; }
            const uint Foreground = 3, SkipOwnProcess = 2;
            if (hook == IntPtr.Zero) hook = Native.SetWinEventHook(Foreground, Foreground, IntPtr.Zero, Changed, 0, 0, SkipOwnProcess);
            Paint();
        }

        /// <summary>Alles terug naar de kleuren van Windows, ook als het programma afsluit.</summary>
        public static void Release()
        {
            Timer.Stop();
            if (hook != IntPtr.Zero) { Native.UnhookWinEvent(hook); hook = IntPtr.Zero; }
            foreach (var window in Styled)
                if (Native.IsWindow(window.Key)) { Colors(window.Key, Standard, Standard, Standard); Set(window.Key, Backdrop, window.Value); Set(window.Key, Corner, 0); }
            Styled.Clear();
        }

        static void Soon() { turn = 0; Timer.Interval = TimeSpan.FromMilliseconds(Again[0]); Timer.Start(); }

        static void Tick()
        {
            try { Paint(); } catch (Exception x) { App.Log(x); }
            if (++turn >= Again.Length || Styled.Count == 0) Timer.Stop();
            else Timer.Interval = TimeSpan.FromMilliseconds(Again[turn]);
        }

        static List<IntPtr> Windows()
        {
            var list = new List<IntPtr>();
            var window = IntPtr.Zero;
            while ((window = Native.FindWindowEx(IntPtr.Zero, window, "CabinetWClass", null)) != IntPtr.Zero) list.Add(window);
            return list;
        }

        static void Paint()
        {
            var open = Windows();
            foreach (var gone in new List<IntPtr>(Styled.Keys)) if (!open.Contains(gone)) Styled.Remove(gone);
            uint color = TitleColor(), edge = Color;
            foreach (var window in open)
            {
                if (!Styled.TryGetValue(window, out int own))
                {
                    if (Native.DwmGetWindowAttribute(window, Backdrop, out own, 4) != 0) own = 0;
                    if (own <= NoBackdrop) own = TabbedBackdrop; // nog van een vorige keer, of Verkenner was nog aan het opstarten
                    Styled[window] = own;
                }
                // Windows kleurt maar een smalle strook als er een doorschijnende achtergrond (mica) onder ligt. Zonder die
                // achtergrond loopt de kleur door in het hele deel dat Verkenner doorzichtig laat.
                Set(window, Backdrop, S.Tint && !S.ShortTint ? NoBackdrop : own);
                if (S.Tint) Colors(window, Bgr(edge), Bgr(color), Bgr(IsDark(color) ? 0xFFFFFFu : 0u));
                else Colors(window, Standard, Standard, Standard);
                Set(window, Corner, (int)S.Corners);
            }
        }

        static void Colors(IntPtr window, int border, int caption, int text) { Set(window, Border, border); Set(window, Caption, caption); Set(window, Text, text); }
        static void Set(IntPtr window, int what, int value) => Native.DwmSetWindowAttribute(window, what, ref value, 4);
        static int Bgr(uint c) => (int)((c & 0xFF) << 16 | c & 0xFF00 | c >> 16 & 0xFF);
        static bool IsDark(uint c) => 0.299 * (c >> 16 & 0xFF) + 0.587 * (c >> 8 & 0xFF) + 0.114 * (c & 0xFF) < 140;

        /// <summary>De gekozen kleur, of die van de taakbalk als die gekleurd is.</summary>
        public static uint Color
        {
            get
            {
                var bar = Settings.Current.Look.Bar;
                if (!S.FollowBar || bar.Mode == BarMode.Normal) return S.Color;
                return bar.Mode == BarMode.Rainbow ? 0xFF8A4FD3 : bar.Color;
            }
        }

        /// <summary>
        /// De tekst op de tabbladen blijft zwart in de lichte modus en wit in de donkere. De titelbalk krijgt daarom een
        /// lichtere of donkerdere tint, zodat die tekst leesbaar blijft.
        /// </summary>
        public static uint TitleColor()
        {
            bool light = RegistryTweaks.Get(RegistryTweaks.Personalize, "AppsUseLightTheme", 1) != 0;
            uint c = Color, result = 0xFF000000;
            double part = light ? 0.6 : 0.35, other = light ? 255 : 0;
            for (int shift = 0; shift < 24; shift += 8) result |= (uint)Math.Round((c >> shift & 0xFF) * (1 - part) + other * part) << shift;
            return result;
        }

        /// <summary>Laat open vensters een gewijzigde optie meteen tonen.</summary>
        public static void RefreshWindows()
        {
            try
            {
                object Get(object on, string name, BindingFlags how, params object[] with) => on.GetType().InvokeMember(name, how, null, on, with);
                var shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                var windows = Get(shell, "Windows", BindingFlags.InvokeMethod);
                int count = Convert.ToInt32(Get(windows, "Count", BindingFlags.GetProperty));
                for (int i = 0; i < count; i++)
                {
                    var window = Get(windows, "Item", BindingFlags.InvokeMethod, i);
                    if (window != null) Get(window, "Refresh", BindingFlags.InvokeMethod);
                }
            }
            catch (Exception x) { App.Log(x); } // dan is het zichtbaar in het volgende venster
        }
    }
}
