using System;
using System.Threading.Tasks;

namespace Bureaustijl.Live
{
    /// <summary>Vaste achtergronden. Elk beeldpunt wordt berekend, zodat ze op elk schermformaat scherp zijn.</summary>
    static class StillArt
    {
        public static readonly (string Id, string Name)[] All =
        {
            ("bergmeer", "Bergmeer"), ("duinen", "Duinen"), ("nevelbos", "Nevelbos"), ("maanzee", "Maan boven zee"),
            ("planeet", "Planeet"), ("zijde", "Zijde"), ("zonsgloed", "Zonsgloed"), ("ribbelglas", "Ribbelglas"),
            ("papier", "Papierlagen"), ("hoogtelijnen", "Hoogtelijnen"), ("marmer", "Zwart marmer"), ("vormen", "Vormen"),
        };

        struct Rgb
        {
            public double R, G, B;
            public Rgb(double r, double g, double b) { R = r; G = g; B = b; }
            public static implicit operator Rgb(uint c) => new Rgb((c >> 16 & 255) / 255.0, (c >> 8 & 255) / 255.0, (c & 255) / 255.0);
            public static Rgb operator +(Rgb a, Rgb b) => new Rgb(a.R + b.R, a.G + b.G, a.B + b.B);
            public static Rgb operator *(Rgb a, double k) => new Rgb(a.R * k, a.G * k, a.B * k);
        }

        /// <summary>u loopt van links naar rechts met 0 in het midden, v van boven (0) naar onder (1); a is breedte gedeeld door hoogte.</summary>
        delegate Rgb Shader(double u, double v, double a, double px);

        /// <summary>Geeft beeldpunten als blauw, groen, rood en een ongebruikte byte.</summary>
        public static byte[] Render(string id, int w, int h)
        {
            var shader = Pick(id);
            var data = new byte[w * h * 4];
            double a = (double)w / h, px = 1.0 / h;
            Parallel.For(0, h, y =>
            {
                uint noise = (uint)y * 2654435761u + 12345;
                int at = y * w * 4;
                for (int x = 0; x < w; x++, at += 4)
                {
                    var c = shader((x + 0.5 - w / 2.0) * px, (y + 0.5) * px, a, px);
                    // Een beetje ruis, kleiner dan een kleurstap, voorkomt strepen in de verlopen.
                    noise ^= noise << 13; noise ^= noise >> 17; noise ^= noise << 5;
                    double n = (noise & 0xFFFF) / 65536.0;
                    data[at] = Byte(c.B, n); data[at + 1] = Byte(c.G, n); data[at + 2] = Byte(c.R, n); data[at + 3] = 255;
                }
            });
            return data;
        }

        static byte Byte(double c, double noise) { c = c * 255 + noise; return c <= 0 ? (byte)0 : c >= 255 ? (byte)255 : (byte)c; }

        static Shader Pick(string id)
        {
            switch (id)
            {
                case "duinen": return Dunes;
                case "nevelbos": return Forest;
                case "maanzee": return Sea;
                case "planeet": return Planet;
                case "zijde": return Silk;
                case "zonsgloed": return Glow;
                case "ribbelglas": return Fluted;
                case "papier": return Paper;
                case "hoogtelijnen": return Contours;
                case "marmer": return Marble;
                case "vormen": return Shapes;
                default: return Lake;
            }
        }

        // ---------- hulpjes ----------

        static double Clamp(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static double Smooth(double a, double b, double x) { x = Clamp((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static double Lerp(double a, double b, double p) => a + (b - a) * p;
        static Rgb Mix(Rgb a, Rgb b, double p) => new Rgb(Lerp(a.R, b.R, p), Lerp(a.G, b.G, p), Lerp(a.B, b.B, p));
        static double Bell(double x, double width) => Math.Exp(-x * x / (width * width));
        static double Length(double x, double y) => Math.Sqrt(x * x + y * y);

        static double Hash(int x, int y)
        {
            uint n = (uint)x * 374761393u + (uint)y * 668265263u;
            n = (n ^ n >> 13) * 1274126177u;
            return ((n ^ n >> 16) & 0xFFFFFF) / 16777216.0;
        }

        static double Noise(double x, double y)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            double fx = x - ix, fy = y - iy;
            fx = fx * fx * fx * (fx * (fx * 6 - 15) + 10); fy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            return Lerp(Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx), Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx), fy);
        }

        static double Fbm(double x, double y, int octaves)
        {
            double sum = 0, size = 0.5;
            for (int i = 0; i < octaves; i++) { sum += Noise(x, y) * size; double t = x * 1.6 - y * 1.2 + 17.3; y = x * 1.2 + y * 1.6 + 9.1; x = t; size *= 0.5; }
            return sum / (1 - Math.Pow(0.5, octaves));
        }

        /// <summary>Ruis met scherpe ruggen, voor bergkammen.</summary>
        static double Ridged(double x, double y, int octaves)
        {
            double sum = 0, size = 0.5, carry = 1;
            for (int i = 0; i < octaves; i++) { double n = 1 - Math.Abs(2 * Noise(x, y + i * 5.7) - 1); n *= n; sum += n * size * carry; carry = 0.35 + 0.65 * n; x = x * 2.1 + 3.7; size *= 0.5; }
            return sum;
        }

        static Rgb Ramp(double p, params (double At, uint Color)[] stops)
        {
            if (p <= stops[0].At) return stops[0].Color;
            for (int i = 1; i < stops.Length; i++)
                if (p <= stops[i].At) return Mix(stops[i - 1].Color, stops[i].Color, (p - stops[i - 1].At) / (stops[i].At - stops[i - 1].At));
            return stops[stops.Length - 1].Color;
        }

        static double Stars(double u, double v, double px, double cell, double chance)
        {
            int x = (int)Math.Floor(u / cell), y = (int)Math.Floor(v / cell);
            if (Hash(x + 91, y + 7) > chance) return 0;
            double cx = (x + 0.2 + 0.6 * Hash(x, y + 50)) * cell, cy = (y + 0.2 + 0.6 * Hash(x + 50, y)) * cell;
            double real = 0.0005 + 0.0011 * Math.Pow(Hash(x + 5, y + 5), 5), r = Math.Max(px * 0.8, real), d = Length(u - cx, v - cy);
            return Math.Exp(-d * d / (r * r)) * Math.Min(1, 1.3 * real / r) * (0.25 + 0.75 * Hash(x + 9, y + 3));
        }

        // ---------- landschappen ----------

        static readonly (double, uint)[] Dawn = { (0, 0xFF2B4A6F), (0.28, 0xFF6F8FA8), (0.46, 0xFFE3B79A), (0.60, 0xFFF9DDBB) };

        static Rgb LakeLand(double u, double v, double a, double px)
        {
            double sun = 0.16 * a;
            var c = Ramp(v, Dawn);
            c += new Rgb(1, 0.72, 0.42) * (0.42 * Bell(Length(u - sun, (v - 0.50) * 1.5), 0.30));
            double cloud = Smooth(0.50, 0.78, Fbm(u * 1.6 + 4, v * 9, 5)) * Smooth(0.44, 0.10, v);
            c = Mix(c, 0xFFF6D9C6, cloud * 0.45);
            for (int i = 0; i < 5; i++)
            {
                double f = i / 4.0, x = u * (1.5 + i * 0.75) + i * 13.7 + 2.2;
                double top = 0.475 + i * 0.038 - (0.27 - i * 0.038) * Ridged(x * 0.9, i * 3.1 + 0.4, 7) * (0.55 + 0.75 * Noise(x * 0.45 + 3, i + 8.5));
                double cover = Smooth(-px, px, v - top);
                if (cover <= 0) continue;
                var rock = Mix(0xFF8EA3B4, 0xFF14293A, Math.Pow(f, 0.8));
                double light = Fbm(x * 7 + v * 6, v * 16 - x * 3, 4) - 0.5, lit = Smooth(0.10, 0, v - top);
                rock += new Rgb(1, 0.72, 0.5) * (Math.Max(0, light) * 0.42 * lit * (1 - f * 0.55)) + new Rgb(1, 1, 1) * (Math.Min(0, light) * 0.10);
                double snow = Smooth(0.46, 0.62, Fbm(x * 9, v * 26, 4) + (0.05 - (v - top)) * 5) * (1 - f) * Smooth(0.45, 0.33, top);
                rock = Mix(rock, 0xFFFBE9DC, snow * 0.8);
                double fog = Smooth(0.02, 0.21, v - top) * (0.86 - f * 0.42);
                rock = Mix(rock, Mix(0xFFF3CFB4, 0xFFB9C6CC, f), fog);
                c = Mix(c, rock, cover);
            }
            double pines = Pines(u, v, 0.655, 0.075, 0.018, px, 3);
            return Mix(c, 0xFF0D1F29, pines);
        }

        static Rgb Lake(double u, double v, double a, double px)
        {
            const double shore = 0.655;
            if (v <= shore) return LakeLand(u, v, a, px);
            double depth = (v - shore) / (1 - shore), wave = Fbm(u * (9 - depth * 5), v * (150 - depth * 95), 3) - 0.5;
            double mirror = shore - (v - shore) * 0.98 + wave * 0.035 * (0.25 + depth);
            var c = LakeLand(u + wave * 0.022 * depth, Math.Min(shore - 0.002, Math.Max(0, mirror)), a, px * (1.5 + depth * 5));
            c = Mix(c, 0xFF163246, 0.16 + 0.52 * depth);
            c += new Rgb(1, 0.85, 0.7) * (Math.Max(0, wave - 0.16) * 0.5 * Bell(u - 0.16 * a, 0.35));
            return Mix(c, 0xFFF1D6C0, 0.45 * Bell(v - shore, 0.010));
        }

        /// <summary>Rij dennen met de voet op een lijn; geeft hoeveel van het punt bedekt is.</summary>
        static double Pines(double u, double v, double foot, double height, double spacing, double px, int seed)
        {
            if (v < foot - height * 1.35) return 0;
            double cover = 0;
            int cell = (int)Math.Floor(u / spacing);
            for (int i = cell - 3; i <= cell + 3; i++)
            {
                double tall = height * (0.45 + 0.85 * Math.Pow(Hash(i, seed), 1.4)) * (0.6 + 0.8 * Noise(i * 0.13, seed + 0.5)), x = (i + 0.15 + 0.7 * Hash(i, seed + 40)) * spacing;
                double down = (v - (foot - tall)) / tall;
                if (down < 0) continue;
                double tiers = 9 + 5 * Hash(i, seed + 80), part = down * tiers, step = part - Math.Floor(part);
                double side = u < x ? 0.5 : 0, ragged = 0.72 + 0.28 * Hash((int)Math.Floor(part * 3 + side * 7), i + seed);
                double half = tall * 0.21 * (0.06 + 0.94 * down) * (0.50 + 0.62 * step) * ragged;
                cover = Math.Max(cover, Smooth(px, -px, Math.Abs(u - x) - half));
            }
            return Math.Max(cover, Smooth(-px, px, v - foot));
        }

        static Rgb Forest(double u, double v, double a, double px)
        {
            var c = Ramp(v, (0, 0xFF9DB4B2), (0.45, 0xFFD5DDD2), (1, 0xFFE9E7D8));
            c += new Rgb(1, 0.93, 0.74) * (0.30 * Bell(Length(u + 0.22 * a, (v - 0.26) * 1.2), 0.34));
            for (int i = 0; i < 7; i++)
            {
                double f = i / 6.0;
                double foot = 0.45 + f * 0.62 + 0.10 * (Noise(u * 1.3 + i * 7.7, i) - 0.5) + 0.05 * (i % 2 == 0 ? u : -u);
                double cover = Pines(u + i * 3.37, v, foot, 0.12 + 0.30 * f * f + 0.05 * f, 0.022 + 0.050 * f, px, 11 + i * 5);
                if (cover <= 0) continue;
                var tree = Mix(0xFFA9BCB6, 0xFF0C221F, Math.Pow(f, 0.85));
                double fog = Smooth(-0.16, 0.13, v - foot) * (0.92 - 0.30 * f) * (0.72 + 0.5 * Fbm(u * 2 + i, v * 5, 3));
                c = Mix(c, Mix(tree, Mix(0xFFDDE4DA, 0xFF7E9A94, f), Clamp(fog)), cover);
            }
            return c;
        }

        static Rgb Dunes(double u, double v, double a, double px)
        {
            double sunU = -0.20 * a, sunV = 0.33;
            var c = Ramp(v, (0, 0xFF3E3B63), (0.22, 0xFF8A5C7F), (0.40, 0xFFE58F74), (0.56, 0xFFFBCB90));
            double d = Length(u - sunU, v - sunV);
            c += new Rgb(1, 0.62, 0.32) * (0.45 * Bell(d, 0.24));
            c = Mix(c, 0xFFFFF0CF, Smooth(px, -px, d - 0.058));
            for (int i = 0; i < 6; i++)
            {
                double f = i / 5.0, scale = 1.35 - f * 0.65, x = u * scale + i * 4.13 + 0.6;
                double bend = Noise(x * 1.1, i * 5.3), top = 0.50 + f * 0.37 - (0.10 + 0.07 * f) * Math.Sin(x * 2.6 + bend * 3) * 0.6 - 0.09 * bend;
                double below = v - top, cover = Smooth(-px, px, below);
                if (cover <= 0) continue;
                // De kam slingert naar voren: links ervan valt licht, rechts ervan ligt schaduw.
                double crest = Math.Sin(x * 2.6 + bend * 3 + 1.1 + below * (5.5 - f * 2) + 0.7 * Math.Sin(below * 9 + i));
                double shade = Smooth(-0.05, 0.05, crest) * Smooth(0.30 + 0.2 * f, 0.02, below);
                var lit = Mix(0xFFF6B27C, 0xFFD2693F, f); var dark = Mix(0xFFB9707A, 0xFF4A2440, f);
                var sand = Mix(lit, dark, 0.16 + 0.74 * shade);
                double ripple = Math.Sin((below * (260 - f * 150) + Fbm(u * 5, v * 7 + i, 3) * 13) * 1.0);
                sand = sand * (1 + 0.035 * ripple * f * (1 - shade * 0.6)) + new Rgb(1, 0.8, 0.55) * (0.20 * Bell(below, 0.006 + 0.006 * f) * (1 - shade));
                sand = Mix(sand, 0xFFF7B98A, (1 - f) * 0.42);
                c = Mix(c, Mix(sand, 0xFF2E1833, f * 0.45 * Smooth(0, 0.42, below)), cover);
            }
            return c;
        }

        static Rgb Sea(double u, double v, double a, double px)
        {
            const double horizon = 0.60;
            double moonU = 0.17 * a, moonV = 0.27, r = Math.Min(0.075, 0.098 * a);
            if (v < horizon)
            {
                var c = Ramp(v, (0, 0xFF060B1C), (0.34, 0xFF12284A), (0.60, 0xFF3F6286));
                double d = Length(u - moonU, v - moonV);
                c += new Rgb(0.86, 0.95, 1) * (Stars(u, v, px, 0.026, 0.30) * Smooth(0.55, 0.15, v) * Smooth(0.10, 0.34, d));
                c += new Rgb(0.62, 0.78, 1) * (0.34 * Bell(d, 0.17) + 0.16 * Bell(d, 0.44));
                double disc = Smooth(px, -px, d - r);
                if (disc > 0)
                {
                    double maria = Smooth(0.44, 0.66, Fbm(u * 19 + 3, v * 19, 4));
                    c = Mix(c, Mix(0xFFFBF6E6, 0xFFC9CDD0, maria * 0.75) * (1 - 0.16 * Math.Pow(d / r, 3)), disc);
                }
                double cloud = Smooth(0.52, 0.82, Fbm(u * 1.5 + 8, v * 11, 6)) * Bell(v - 0.47, 0.13);
                return Mix(c, Mix(0xFF2A466C, 0xFFB9CDE0, Bell(u - moonU, 0.36)), cloud * 0.8);
            }
            double near = (v - horizon) / (1 - horizon), z = 1 / (near + 0.035);
            double swell = Fbm(u * z * 2.2, z * 7.5, 5) - 0.5, chop = Fbm(u * z * 8 + 5, z * 26, 3) - 0.5;
            var water = Ramp(near, (0, 0xFF35587C), (0.25, 0xFF173354), (1, 0xFF050D1E));
            water = water * (1 + swell * 0.75 + chop * 0.35);
            double path = Bell(u - moonU, 0.045 + 0.17 * near + 0.05 * swell), spark = Smooth(0.02, 0.24, swell * 0.7 + chop * 0.9 + 0.10 * (1 - near));
            water += new Rgb(0.92, 0.95, 0.92) * (path * spark * (0.95 - 0.55 * near)) + new Rgb(0.4, 0.55, 0.75) * (0.24 * path);
            return Mix(water, 0xFF88A5C0, 0.35 * Bell(v - horizon, 0.004));
        }

        static Rgb Planet(double u, double v, double a, double px)
        {
            var c = Mix(0xFF05060F, 0xFF0C1030, Smooth(0, 1, v));
            double cloud = Fbm(u * 1.4 + 3, v * 1.9 + u * 0.6, 6), dust = Fbm(u * 3 + 9, v * 3, 5);
            c = Mix(c, 0xFF3B1E5E, Smooth(0.48, 0.80, cloud) * 0.62); c = Mix(c, 0xFF123F63, Smooth(0.52, 0.85, dust) * 0.42);
            c += new Rgb(0.95, 0.96, 1) * (Stars(u, v, px, 0.021, 0.34) + Stars(u + 5, v, px, 0.061, 0.22) * 0.9);
            double r = Math.Min(0.44, 0.60 * a), cx = 0.21 * a, cy = 0.66, x = (u - cx) / r, y = (v - cy) / r, d = Length(x, y);
            double lx = -0.62, ly = -0.60, lz = 0.505;
            // Ring, gekanteld; het achterste deel verdwijnt achter de planeet.
            double tilt = -0.34, rx = x * Math.Cos(tilt) + y * Math.Sin(tilt), ry = (-x * Math.Sin(tilt) + y * Math.Cos(tilt)) / 0.20, ring = Length(rx, ry);
            double bands = Smooth(1.30, 1.34, ring) * Smooth(2.12, 2.05, ring) * (0.35 + 0.65 * Noise(ring * 26, 1)) * (1 - 0.9 * Bell(ring - 1.78, 0.030));
            double along = rx * 0.80 + ry * 0.60, across = Math.Abs(-rx * 0.60 + ry * 0.80), inShadow = along < 0 ? 1 : Smooth(0.93, 1.05, across);
            var ringColor = Mix(0xFFE9C7A2, 0xFF9A86B8, Smooth(1.35, 2.1, ring)) * (0.30 + 0.70 * inShadow);
            if (ry < 0) c = Mix(c, ringColor, bands * 0.80);
            c += new Rgb(0.42, 0.62, 1) * (0.50 * Math.Exp(-Math.Max(0, d - 1) * 13) * Smooth(-0.55, 0.75, (x * lx + y * ly) / Math.Max(d, 0.01)) * (d > 1 ? 1 : 0));
            double ball = Smooth(px / r, -px / r, d - 1);
            if (ball > 0)
            {
                double z = Math.Sqrt(Math.Max(0, 1 - d * d)), lat = -x * Math.Sin(tilt) + y * Math.Cos(tilt) + z * 0.18, lon = rx / Math.Max(0.25, Math.Sqrt(Math.Max(0.01, 1 - lat * lat)));
                double flow = Fbm(lon * 1.7 + 4, lat * 6, 5), band = Fbm(lat * 5.5 + flow * 0.55, lon * 0.35 + 7, 5);
                var ground = Ramp(band, (0.25, 0xFF7A3E5E), (0.42, 0xFFD27C63), (0.52, 0xFFF3C497), (0.62, 0xFFB65F63), (0.78, 0xFF56305A));
                double light = Math.Max(0, x * lx + y * ly + z * lz);
                var lit = ground * (0.012 + 1.12 * Math.Pow(light, 0.85));
                lit += new Rgb(0.45, 0.62, 1) * (0.42 * Math.Pow(1 - z, 3) * Smooth(0, 0.5, light));
                c = Mix(c, lit, ball);
            }
            if (ry >= 0) c = Mix(c, ringColor, bands * 0.88);
            return c;
        }

        // ---------- abstract ----------

        static double SilkHeight(double x, double y)
        {
            double wx = Noise(x * 0.75 + 3, y * 0.75), wy = Noise(x * 0.6 - 7, y * 0.6 + 5);
            double p = x * 0.75 + y * 1.25 + wx * 1.5, q = x * 0.55 - y * 0.35 + wy * 1.2;
            return 0.42 * Math.Sin(p * 5.2 + 1.6 * Math.Sin(q * 2.4)) + 0.17 * Math.Sin(p * 11 + q * 4.5) + 0.05 * Math.Sin(p * 23 - q * 6);
        }

        static Rgb Silk(double u, double v, double a, double px)
        {
            double x = u * 1.15 + 2.1, y = v * 1.15 + 0.4; const double e = 0.004;
            double h = SilkHeight(x, y), dx = (SilkHeight(x + e, y) - h) / e, dy = (SilkHeight(x, y + e) - h) / e;
            double n = 1 / Math.Sqrt(dx * dx * 0.05 + dy * dy * 0.05 + 1), nx = -dx * 0.2236 * n, ny = -dy * 0.2236 * n;
            double light = Math.Max(0, nx * -0.52 + ny * -0.58 + n * 0.63), shine = Math.Pow(Math.Max(0, nx * -0.30 + ny * -0.36 + n * 0.884), 26);
            var c = Ramp(light, (0, 0xFF0A0A26), (0.40, 0xFF231C62), (0.72, 0xFF4B3BB0), (1, 0xFF8E7BEB));
            c = Mix(c, c * 0.62 + (Rgb)0xFF0F5F8F * 0.38, Smooth(0.35, 0.75, Fbm(x * 0.8 + 11, y * 0.8, 3)));
            return c + new Rgb(0.72, 0.70, 1) * (shine * 0.46) + new Rgb(0.02, 0.01, 0.04) * h;
        }

        static Rgb Blobs(double u, double v, double a, uint[] colors, Rgb ground, int seed)
        {
            double wu = u / Math.Max(a, 0.6) + 0.34 * (Fbm(u * 1.0 + seed, v * 1.0, 2) - 0.5), wv = v + 0.40 * (Fbm(u * 1.0 - seed, v * 1.0 + 4, 2) - 0.5);
            double weight = 0.12; var sum = ground * weight;
            for (int i = 0; i < colors.Length; i++)
            {
                double x = Hash(i, seed) * 1.1 - 0.55, y = Hash(i, seed + 9) * 1.1 - 0.05, w = Bell(Length(wu - x, wv - y), 0.24 + 0.14 * Hash(i, seed + 5));
                sum += (Rgb)colors[i] * w; weight += w;
            }
            return sum * (1 / weight);
        }

        static readonly uint[] Warm = { 0xFFFF7A59, 0xFFFFB36B, 0xFFE8487F, 0xFF7A3FC4, 0xFFFF9A7A, 0xFF3C2A8C, 0xFFFFD29A };
        static Rgb Glow(double u, double v, double a, double px)
        {
            var c = Blobs(u, v, a, Warm, 0xFF2B1B5A, 23);
            return c + new Rgb(1, 1, 1) * (0.030 * (Hash((int)(u / px + 9000), (int)(v / px)) - 0.5));
        }

        static readonly uint[] Cool = { 0xFF0FA3B1, 0xFF123C8C, 0xFFF7A072, 0xFF56E0C0, 0xFF0B2559, 0xFFEDDEA4, 0xFF1B6FD0 };
        static Rgb Fluted(double u, double v, double a, double px)
        {
            const double width = 0.052;
            double k = u / width, f = k - Math.Floor(k), s = f * 2 - 1;
            var c = Blobs(u + s * Math.Abs(s) * 0.16, v + 0.03 * s, a, Cool, 0xFF0A1B3F, 41);
            c = c * (0.86 + 0.20 * Math.Sqrt(Math.Max(0, 1 - s * s)));
            c += new Rgb(1, 1, 1) * (0.13 * Bell(f - 0.17, 0.055)) + new Rgb(-1, -1, -1) * (0.13 * Bell(Math.Min(f, 1 - f), 0.030));
            return c;
        }

        static double PaperField(double u, double v) => Fbm(u * 1.15 + 6.2, v * 1.15 + 1.4, 3) + 0.16 * (v - 0.5) - 0.10 * u;
        static readonly uint[] Sheets = { 0xFF0B2B33, 0xFF10404A, 0xFF175A60, 0xFF247A78, 0xFF4B9F92, 0xFF8CC5AE, 0xFFD6E5C8, 0xFFFBF3DD };

        static Rgb Paper(double u, double v, double a, double px)
        {
            double h = PaperField(u, v), high = PaperField(u - 0.018, v - 0.026), mid = PaperField(u - 0.008, v - 0.012);
            const double low = 0.27, step = 0.066; const double e = 0.002;
            double slope = Length(PaperField(u + e, v) - h, PaperField(u, v + e) - h) / e + 1e-4, soft = slope * px;
            Rgb c = Sheets[0];
            for (int i = 0; i < 7; i++)
            {
                double edge = low + step * i;
                // De laag erboven werpt schaduw op deze laag.
                double shadow = 0.34 * Smooth(edge - 0.018, edge + 0.018, high) + 0.22 * Smooth(edge - 0.006, edge + 0.006, mid);
                c = Mix(c * (1 - shadow), Sheets[i + 1], Smooth(edge - soft, edge + soft, h));
                c += new Rgb(1, 1, 1) * (0.10 * Bell((h - edge) / slope - 0.0012, 0.0012));
            }
            return c * (0.985 + 0.03 * Noise(u * 420, v * 420));
        }

        static double Terrain(double u, double v) => Fbm(u * 1.25 + 2.7, v * 1.25 + 8.8, 4);

        static Rgb Contours(double u, double v, double a, double px)
        {
            const double e = 0.0015, lines = 34;
            double h = Terrain(u, v), slope = Length(Terrain(u + e, v) - h, Terrain(u, v + e) - h) / e * lines + 1e-3;
            double k = h * lines, near = Math.Abs(k - Math.Round(k)) / slope;
            bool main = ((int)Math.Round(k) % 5 + 5) % 5 == 0;
            double width = main ? 0.00125 : 0.00065, line = Smooth(width + px * 0.8, Math.Max(0, width - px * 0.6), near) * (main ? 0.95 : 0.46);
            var c = Ramp(h, (0.24, 0xFF0A1F1C), (0.50, 0xFF12352D), (0.74, 0xFF1D5140));
            return Mix(c, Ramp(h, (0.28, 0xFF4F8F78), (0.52, 0xFFB9C68C), (0.74, 0xFFF4D99A)), line);
        }

        static Rgb Marble(double u, double v, double a, double px)
        {
            double x = u * 1.3 + 5 + 0.85 * Smooth(1.1, 0.6, a), y = v * 1.3 + 2, w1 = Fbm(x * 1.2, y * 1.2, 5), w2 = Fbm(x * 1.4 + 8, y * 1.4 + 3, 5);
            double cloud = Fbm(x * 1.9 + w1 * 3.4, y * 1.9 + w2 * 3.4, 8);
            var c = Ramp(cloud, (0.20, 0xFF06070A), (0.50, 0xFF12151A), (0.85, 0xFF2A2F38));
            double fine = Math.Abs(Fbm(x * 2.1 + w2 * 1.8, y * 2.1 - w1 * 1.8 + 6, 6) - 0.5), thick = Math.Abs(Fbm(x * 0.85 + w1 * 1.3, y * 0.85 + w2 * 1.3 + 11, 6) - 0.5);
            c = Mix(c, 0xFF9AA3AE, 0.40 * Math.Exp(-fine * 95) * Smooth(0.34, 0.56, w2));
            double vein = Math.Exp(-Math.Pow(thick / 0.0045, 2)) * Smooth(0.26, 0.44, w1), halo = Math.Exp(-thick * 42) * Smooth(0.26, 0.44, w1);
            double glint = Fbm(x * 9, y * 9, 4);
            c = Mix(c, 0xFF6B4A22, halo * 0.30);
            return Mix(c, Ramp(glint, (0.30, 0xFF8A5A23), (0.50, 0xFFD9A655), (0.68, 0xFFFFE9B0)), vein * 0.95);
        }

        static readonly uint[] Paint = { 0xFFF2E8D5, 0xFFE4572E, 0xFF17465E, 0xFFF3A712, 0xFF2A9D8F, 0xFF1B1F2A, 0xFFF6C9B0 };

        static Rgb Shapes(double u, double v, double a, double px)
        {
            const double size = 0.2; // vijf vakken hoog
            double gx = u / size + 100, gy = v / size; int x = (int)Math.Floor(gx), y = (int)Math.Floor(gy);
            double fx = gx - x, fy = gy - y, e = px / size;
            int ground = (int)(Hash(x, y + 3) * 7), front = (ground + 1 + (int)(Hash(x + 7, y) * 6)) % 7, third = (front + 1 + (int)(Hash(x + 2, y + 8) * 5)) % 7;
            if (third == ground) third = (third + 1) % 7;
            int kind = (int)(Hash(x + 31, y + 17) * 7), turn = (int)(Hash(x + 13, y + 23) * 4);
            for (int i = 0; i < turn; i++) { double t = fx; fx = fy; fy = 1 - t; }
            Rgb c = Paint[ground], f = Paint[front], g = Paint[third];
            double In(double d) => Smooth(e, -e, d);
            switch (kind)
            {
                case 0: return Mix(c, f, In(Length(fx, fy) - 1));
                case 1: return Mix(Mix(c, f, In(Length(fx, fy) - 1)), g, In(Length(fx, fy) - 0.5));
                case 2: return Mix(c, f, In(Length(fx - 0.5, fy - 0.5) - 0.36));
                case 3: return Mix(c, f, In((fx + fy - 1) * 0.7071));
                case 4: return Mix(Mix(c, f, In(Length(fx - 0.5, fy) - 0.5)), g, In(Length(fx - 0.5, fy - 1) - 0.5));
                case 5: return Mix(c, f, In(Math.Abs(((fx * 4) % 1) - 0.5) / 4 - 0.0625));
                default: return Mix(Mix(c, f, In(Length(fx - 0.5, fy - 0.5) - 0.42)), c, In(Length(fx - 0.5, fy - 0.5) - 0.20));
            }
        }
    }
}
