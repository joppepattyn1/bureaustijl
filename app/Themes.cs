using System;
using System.Collections.Generic;

namespace Bureaustijl
{
    sealed class Theme
    {
        public string Id, Name, Text, Scene;
        public BarSettings Bar;

        public static readonly List<Theme> All = new List<Theme>
        {
            new Theme { Id = "kerst", Name = "Kerst", Text = "Lampjes en sneeuw op de taakbalk, kerstnacht op je bureaublad", Scene = "kerstnacht",
                Bar = new BarSettings { Mode = BarMode.Gradient, Color = 0xFF14533B, Color2 = 0xFF9E1B2B, Opacity = 78, Decor = Decor.Christmas } },
            new Theme { Id = "oudennieuw", Name = "Oud en nieuw", Text = "Vuurwerk boven de stad, gouden confetti op de taakbalk", Scene = "vuurwerk",
                Bar = new BarSettings { Mode = BarMode.Color, Color = 0xFF0E0D22, Opacity = 55, Decor = Decor.NewYear } },
            new Theme { Id = "winter", Name = "Winter", Text = "Noorderlicht en een laagje verse sneeuw", Scene = "noorderlicht",
                Bar = new BarSettings { Mode = BarMode.Color, Color = 0xFF0C2A3A, Opacity = 35, Decor = Decor.Winter } },
            new Theme { Id = "halloween", Name = "Halloween", Text = "Volle maan, vleermuizen en griezellampjes", Scene = "halloween",
                Bar = new BarSettings { Mode = BarMode.Gradient, Color = 0xFF2A1036, Color2 = 0xFFB4480F, Opacity = 75, Decor = Decor.Halloween } },
            new Theme { Id = "neon", Name = "Neon", Text = "Retrozon met een roze en paarse taakbalk", Scene = "neon",
                Bar = new BarSettings { Mode = BarMode.Gradient, Color = 0xFFE0407F, Color2 = 0xFF3C0F8B, Opacity = 60 } },
            new Theme { Id = "ruimte", Name = "Ruimte", Text = "Sterrenhemel met een helemaal doorzichtige taakbalk", Scene = "sterren",
                Bar = new BarSettings { Mode = BarMode.Color, Color = 0xFF000000, Opacity = 0 } },
        };

        public void Use()
        {
            var s = Settings.Current;
            if (s.Theme == null) s.BeforeTheme = s.Look.Clone();
            var align = s.Look.Bar.Align;
            s.Look.Bar = Bar.Clone();
            s.Look.Bar.Align = align; // waar je iconen staan is jouw keuze, niet die van een thema
            foreach (var screen in Screen.All()) s.Look.Live[screen.Key] = new LiveSettings { Kind = LiveKind.Scene, Source = Scene };
            s.Theme = Id;
        }

        public static void Stop()
        {
            var s = Settings.Current;
            if (s.Theme == null) return;
            var align = s.Look.Bar.Align;
            s.Look = s.BeforeTheme ?? new Look();
            s.Look.Bar.Align = align;
            s.BeforeTheme = null;
            s.Theme = null;
        }
    }
}
