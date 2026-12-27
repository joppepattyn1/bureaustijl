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
                Bar = new BarSettings { Mode = BarMode.Color, Color = 0xFF000000, Opacity = 0, Decor = Decor.Twinkle } },
            new Theme { Id = "lente", Name = "Lente", Text = "Kersenbloesem in bloei, blaadjes dwarrelen langs je iconen", Scene = "lente",
                Bar = new BarSettings { Mode = BarMode.Vertical, Color = 0xFFC9567F, Color2 = 0xFF7A3B62, Opacity = 78, Decor = Decor.Blossom } },
            new Theme { Id = "oceaan", Name = "Oceaan", Text = "Vissen en koraal, met belletjes in de taakbalk", Scene = "oceaan",
                Bar = new BarSettings { Mode = BarMode.Vertical, Color = 0xFF1C8DBB, Color2 = 0xFF082C57, Opacity = 80, Decor = Decor.Bubbles } },
            new Theme { Id = "strand", Name = "Strand", Text = "Zonsondergang tussen de palmen", Scene = "strand",
                Bar = new BarSettings { Mode = BarMode.Gradient, Color = 0xFF8E3F78, Color2 = 0xFFE0703F, Opacity = 70 } },
            new Theme { Id = "herfst", Name = "Herfst", Text = "Gekleurd bos en een hoop bladeren op de taakbalk", Scene = "herfst",
                Bar = new BarSettings { Mode = BarMode.Gradient, Color = 0xFF6E2F1E, Color2 = 0xFFB5672A, Opacity = 82, Decor = Decor.Leaves } },
            new Theme { Id = "regen", Name = "Regenstad", Text = "Neonborden in een natte straat, regen op je taakbalk", Scene = "regen",
                Bar = new BarSettings { Mode = BarMode.Color, Color = 0xFF10162E, Opacity = 62, Decor = Decor.Rain } },
            new Theme { Id = "valentijn", Name = "Valentijn", Text = "Zwevende hartjes en hartjeslampjes", Scene = "valentijn",
                Bar = new BarSettings { Mode = BarMode.Center, Color = 0xFF6B1A47, Color2 = 0xFFD9486F, Opacity = 80, Decor = Decor.Hearts } },
            new Theme { Id = "vuurvliegjes", Name = "Vuurvliegjes", Text = "Een stil bos bij nacht, vol lichtjes", Scene = "vuurvliegjes",
                Bar = new BarSettings { Mode = BarMode.Color, Color = 0xFF08262A, Opacity = 55, Decor = Decor.Twinkle } },
            new Theme { Id = "feest", Name = "Feest", Text = "Ballonnen en een regenboogtaakbalk met slingers", Scene = "ballonnen",
                Bar = new BarSettings { Mode = BarMode.Rainbow, Color = 0xFFE5484D, Opacity = 75, Decor = Decor.Party } },
            new Theme { Id = "zuurstok", Name = "Zuurstok", Text = "Rood-witte strepen in een besneeuwd dorp", Scene = "kerstnacht",
                Bar = new BarSettings { Mode = BarMode.Stripes, Color = 0xFFC42535, Color2 = 0xFFF2E9E4, Opacity = 88, Decor = Decor.Winter } },
            new Theme { Id = "synthwave", Name = "Synthwave", Text = "Retrozon met een lopend neonlicht op de rand", Scene = "neon",
                Bar = new BarSettings { Mode = BarMode.Color, Color = 0xFF150833, Opacity = 72, Decor = Decor.Neon } },
        };

        public void Use()
        {
            var s = Settings.Current;
            if (s.Theme == null) s.BeforeTheme = s.Look.Clone();
            var old = s.Look.Bar;
            s.Look.Bar = Bar.Clone();
            s.Look.Bar.Align = old.Align; // waar je iconen staan en welk dier er loopt is jouw keuze, niet die van een thema
            s.Look.Bar.Pet = old.Pet;
            foreach (var screen in Screen.All()) s.Look.Live[screen.Key] = new LiveSettings { Kind = LiveKind.Scene, Source = Scene };
            s.Theme = Id;
        }

        public static void Stop()
        {
            var s = Settings.Current;
            if (s.Theme == null) return;
            var old = s.Look.Bar;
            s.Look = s.BeforeTheme ?? new Look();
            s.Look.Bar.Align = old.Align;
            s.Look.Bar.Pet = old.Pet;
            s.BeforeTheme = null;
            s.Theme = null;
        }
    }
}
