using System;
using System.Windows;
using System.Windows.Media;
using Bureaustijl.Services;

namespace Bureaustijl
{
    /// <summary>De kleuren van het programma zelf: licht of donker zoals Windows, met een accent uit het gekozen thema.</summary>
    static class Palette
    {
        public static bool Light => RegistryTweaks.Get(RegistryTweaks.Personalize, "AppsUseLightTheme", 1) != 0;

        public static void Apply()
        {
            bool light = Light;
            Put("Bg", light ? 0xFFF1F2F5 : 0xFF1C1E23);
            Put("Panel", light ? 0xFFFFFFFF : 0xFF26292F);
            Put("Raised", light ? 0xFFE8EAEF : 0xFF343841);
            Put("Hover", light ? 0xFFDDE0E7 : 0xFF3F444E);
            Put("Line", light ? 0xFFDEE1E7 : 0xFF343841);
            Put("Track", light ? 0xFF888E9A : 0xFF8B919E);
            Put("Ink", light ? 0xFF1A1C21 : 0xFFF2F3F5);
            Put("Soft", light ? 0xFF5B616D : 0xFFAAB0BB);

            var accent = Accent(light);
            Put("Accent", accent);
            Put("AccentInk", light ? 0xFFFFFFFF : 0xFF14161A);
            Put("AccentSoft", accent & 0xFFFFFF | (light ? 0x1C000000u : 0x2E000000u));
        }

        static void Put(string name, uint c)
        {
            var brush = new SolidColorBrush(Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c));
            brush.Freeze();
            Application.Current.Resources[name] = brush;
        }

        static uint Accent(bool light)
        {
            var bar = Settings.Current.Look.Bar;
            uint c = bar.Mode == BarMode.Normal ? 0 : bar.Mode == BarMode.Rainbow ? 0xFF8A4FD3 : Colorful(bar.Color) >= Colorful(bar.Color2) || bar.Mode < BarMode.Gradient ? bar.Color : bar.Color2;
            if (Colorful(c) < 24) c = 0xFF3F6FD8; // zwart, wit en grijs geven geen bruikbaar accent
            // Bijmengen tot tekst en vlakken goed leesbaar zijn.
            uint back = light ? 0xFFFFFFFF : 0xFF343841;
            for (int i = 0; i < 40 && Contrast(c, back) < (light ? 4.8 : 4.2); i++) c = Mix(c, light ? 0u : 0xFFFFFFu, 0.06);
            return c | 0xFF000000;
        }

        static int Colorful(uint c)
        {
            int r = (int)(c >> 16 & 0xFF), g = (int)(c >> 8 & 0xFF), b = (int)(c & 0xFF);
            return Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
        }

        static uint Mix(uint c, uint other, double part)
        {
            uint result = 0;
            for (int s = 0; s < 24; s += 8) result |= (uint)Math.Round((c >> s & 0xFF) * (1 - part) + (other >> s & 0xFF) * part) << s;
            return result;
        }

        static double Contrast(uint a, uint b)
        {
            double Part(uint v) { double x = (v & 0xFF) / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            double Bright(uint c) => 0.2126 * Part(c >> 16) + 0.7152 * Part(c >> 8) + 0.0722 * Part(c) + 0.05;
            double x1 = Bright(a), x2 = Bright(b);
            return Math.Max(x1, x2) / Math.Min(x1, x2);
        }
    }
}
