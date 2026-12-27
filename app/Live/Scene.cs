using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Bureaustijl.Live
{
    /// <summary>Een bewegende achtergrond die het programma zelf tekent.</summary>
    abstract class Scene
    {
        protected readonly Random Rnd = new Random(7);
        protected double W, H;
        protected double U; // schaal ten opzichte van een scherm van 1080 hoog
        BitmapSource background;

        public static readonly (string Id, string Name)[] All =
        {
            ("kerstnacht", "Kerstnacht"), ("vuurwerk", "Vuurwerk"), ("noorderlicht", "Noorderlicht"),
            ("sterren", "Sterrenhemel"), ("neon", "Neonrit"), ("halloween", "Halloween"),
        };

        public static Scene Create(string id)
        {
            switch (id)
            {
                case "vuurwerk": return new FireworksScene();
                case "noorderlicht": return new AuroraScene();
                case "sterren": return new StarsScene();
                case "neon": return new NeonScene();
                case "halloween": return new HalloweenScene();
                default: return new ChristmasScene();
            }
        }

        public void Resize(double w, double h)
        {
            W = w; H = h; U = h / 1080;
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) DrawBackground(dc);
            var bitmap = new RenderTargetBitmap(Math.Max(1, (int)w), Math.Max(1, (int)h), 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            background = bitmap;
            Setup();
        }

        public void Render(DrawingContext dc, double time, double step)
        {
            dc.DrawImage(background, new Rect(0, 0, W, H));
            Draw(dc, time, step);
        }

        protected abstract void DrawBackground(DrawingContext dc);
        protected virtual void Setup() { }
        protected abstract void Draw(DrawingContext dc, double t, double dt);

        protected double Next(double min, double max) => min + Rnd.NextDouble() * (max - min);
        protected static Color C(uint argb) => Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
        protected static Brush Solid(uint argb) { var b = new SolidColorBrush(C(argb)); b.Freeze(); return b; }

        protected static Brush Vertical(params (uint Color, double At)[] stops)
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            foreach (var s in stops) b.GradientStops.Add(new GradientStop(C(s.Color), s.At));
            b.Freeze();
            return b;
        }

        protected static Brush Glow(uint color)
        {
            var b = new RadialGradientBrush(C(color), C(color & 0xFFFFFF));
            b.Freeze();
            return b;
        }

        /// <summary>Heuvelrug van links naar rechts die tot onderaan gevuld wordt.</summary>
        protected Geometry Ridge(double baseY, double height, double waves, double phase, double rough = 0)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(0, H), true, true);
                for (int i = 0; i <= 120; i++)
                {
                    double x = i / 120.0;
                    c.LineTo(new Point(x * W, RidgeY(x, baseY, height, waves, phase) + Next(-rough, rough)), false, false);
                }
                c.LineTo(new Point(W, H), false, false);
            }
            g.Freeze();
            return g;
        }

        protected static double RidgeY(double x, double baseY, double height, double waves, double phase) =>
            baseY - height * (Math.Sin(x * waves + phase) * 0.6 + Math.Sin(x * waves * 2.3 + phase * 1.7) * 0.4);

        protected void StarField(DrawingContext dc, int count, double maxY)
        {
            for (int i = 0; i < count; i++)
            {
                double r = Next(0.4, 1.5) * U;
                dc.DrawEllipse(Solid(((uint)Next(60, 230) << 24) | 0xF4F6FF), null, new Point(Next(0, W), Next(0, maxY)), r, r);
            }
        }

        protected static Geometry Tree(double x, double y, double h)
        {
            var g = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (var c = g.Open())
            {
                for (int i = 0; i < 4; i++)
                {
                    double top = y - h + h * 0.19 * i, bottom = top + h * 0.36, half = h * (0.13 + 0.065 * i);
                    c.BeginFigure(new Point(x, top), true, true);
                    c.QuadraticBezierTo(new Point(x + half * 0.35, bottom - h * 0.1), new Point(x + half, bottom), false, false);
                    c.QuadraticBezierTo(new Point(x, bottom + h * 0.05), new Point(x - half, bottom), false, false);
                    c.QuadraticBezierTo(new Point(x - half * 0.35, bottom - h * 0.1), new Point(x, top), false, false);
                }
                c.BeginFigure(new Point(x - h * 0.03, y - h * 0.1), true, true);
                c.LineTo(new Point(x + h * 0.03, y - h * 0.1), false, false);
                c.LineTo(new Point(x + h * 0.03, y + h * 0.05), false, false);
                c.LineTo(new Point(x - h * 0.03, y + h * 0.05), false, false);
            }
            g.Freeze();
            return g;
        }
    }

    sealed class ChristmasScene : Scene
    {
        struct Flake { public double X, Y, R, Speed, Phase; public Brush Brush; }
        struct Light { public Point At; public double Phase; public Brush Brush, Halo; }
        Flake[] flakes; List<Light> lights;
        Point treeFoot;

        protected override void DrawBackground(DrawingContext dc)
        {
            dc.DrawRectangle(Vertical((0xFF070B1E, 0), (0xFF14234B, 0.5), (0xFF3A4A78, 0.8), (0xFF6E7097, 1)), null, new Rect(0, 0, W, H));
            StarField(dc, 260, H * 0.6);
            var moon = new Point(W * 0.77, H * 0.2);
            dc.DrawEllipse(Glow(0x55FFF3D6), null, moon, 260 * U, 260 * U);
            dc.DrawEllipse(Solid(0xFFFFF6DF), null, moon, 46 * U, 46 * U);
            dc.DrawGeometry(Solid(0xFF2C3B66), null, Ridge(H * 0.74, 60 * U, 5, 1));
            Trees(dc, 46, H * 0.79, 5, 2.2, 38 * U, 40, 82, 0xFF1D2A4E);
            dc.DrawGeometry(Vertical((0xFF8E9CC6, 0.6), (0xFF5C6C9C, 1)), null, Ridge(H * 0.81, 38 * U, 5, 2.2));
            House(dc, W * 0.2, RidgeY(0.2, H * 0.88, 30 * U, 4, 4.1) + 6 * U);
            Trees(dc, 22, H * 0.88, 4, 4.1, 30 * U, 90, 170, 0xFF16233F);
            dc.DrawGeometry(Vertical((0xFFDDE5F8, 0.8), (0xFFA3B1D6, 1)), null, Ridge(H * 0.9, 30 * U, 4, 4.1));
            treeFoot = new Point(W * 0.64, H * 0.95);
            dc.DrawEllipse(Glow(0x66FFC76B), null, new Point(treeFoot.X, treeFoot.Y - 10 * U), 260 * U, 60 * U);
            dc.DrawGeometry(Solid(0xFF14402F), null, Tree(treeFoot.X, treeFoot.Y, 380 * U));
        }

        void Trees(DrawingContext dc, int count, double y, double waves, double phase, double height, double min, double max, uint color)
        {
            for (int i = 0; i < count; i++)
            {
                double x = Next(0, 1);
                if (min > 80 && (Math.Abs(x - 0.2) < 0.08 || Math.Abs(x - 0.64) < 0.09)) continue;
                dc.DrawGeometry(Solid(color), null, Tree(x * W, RidgeY(x, y, height, waves, phase) + 14 * U, Next(min, max) * U));
            }
        }

        void House(DrawingContext dc, double x, double y)
        {
            double w = 150 * U, h = 80 * U;
            dc.DrawEllipse(Glow(0x44FFB74D), null, new Point(x, y), 230 * U, 90 * U);
            dc.DrawRectangle(Solid(0xFF3B2A2A), null, new Rect(x - w / 2, y - h, w, h + 12 * U));
            dc.DrawRectangle(Solid(0xFF2B1E20), null, new Rect(x + w * 0.2, y - h * 2, 22 * U, h));
            var roof = Geometry.Parse("M-0.62,0 L0,-0.62 L0.62,0 Q0.55,0.1 0.45,0.03 Q0.3,0.1 0.15,0.03 Q0,0.1 -0.15,0.03 Q-0.3,0.1 -0.45,0.03 Q-0.55,0.1 -0.62,0 Z");
            dc.PushTransform(new MatrixTransform(w, 0, 0, w, x, y - h));
            dc.DrawGeometry(Solid(0xFFE8EEFB), null, roof);
            dc.Pop();
            foreach (var dx in new[] { -0.33, 0.13 })
            {
                var r = new Rect(x + w * dx, y - h * 0.72, 30 * U, 32 * U);
                dc.DrawRectangle(Solid(0xFFFFCF70), new Pen(Solid(0xFF21181A), 3 * U), r);
                dc.DrawLine(new Pen(Solid(0xFF21181A), 2 * U), new Point(r.X + r.Width / 2, r.Y), new Point(r.X + r.Width / 2, r.Bottom));
            }
        }

        protected override void Setup()
        {
            flakes = new Flake[260];
            for (int i = 0; i < flakes.Length; i++)
            {
                double depth = Math.Pow(Rnd.NextDouble(), 2);
                flakes[i] = new Flake { X = Next(0, W), Y = Next(0, H), R = (1.2 + depth * 4) * U, Speed = (28 + depth * 95) * U, Phase = Next(0, 6.3), Brush = Solid(((uint)(110 + depth * 130) << 24) | 0xFFFFFF) };
            }
            uint[] colors = { 0xFFFF5147, 0xFFFFC94D, 0xFF5ED1FF, 0xFF7BE07B, 0xFFFF8AD8 };
            lights = new List<Light>();
            for (int row = 0; row < 7; row++)
            {
                double y = treeFoot.Y - (330 - row * 41) * U, half = (16 + row * 14) * U;
                int n = 2 + row;
                for (int i = 0; i < n; i++)
                {
                    double f = n == 1 ? 0 : i / (n - 1.0) * 2 - 1;
                    uint c = colors[(row * 2 + i) % colors.Length];
                    lights.Add(new Light { At = new Point(treeFoot.X + f * half, y + (1 - f * f) * 11 * U), Phase = Next(0, 6.3), Brush = Solid(c), Halo = Glow(c & 0x00FFFFFF | 0x88000000) });
                }
            }
        }

        protected override void Draw(DrawingContext dc, double t, double dt)
        {
            foreach (var l in lights)
            {
                double p = 0.45 + 0.55 * Math.Pow(Math.Sin(t * 1.3 + l.Phase), 2);
                dc.PushOpacity(p);
                dc.DrawEllipse(l.Halo, null, l.At, 17 * U, 17 * U);
                dc.DrawEllipse(l.Brush, null, l.At, 4.2 * U, 4.2 * U);
                dc.Pop();
            }
            Star(dc, new Point(treeFoot.X, treeFoot.Y - 384 * U), 20 * U, 0.75 + 0.25 * Math.Sin(t * 2));
            for (int i = 0; i < flakes.Length; i++)
            {
                ref var f = ref flakes[i];
                f.Y += f.Speed * dt;
                f.X += (Math.Sin(t * 0.7 + f.Phase) * 16 + 7) * U * dt;
                if (f.Y > H + 6) { f.Y = -6; f.X = Next(0, W); }
                if (f.X > W + 6) f.X = -6;
                dc.DrawEllipse(f.Brush, null, new Point(f.X, f.Y), f.R, f.R);
            }
        }

        static readonly Brush StarBrush = Solid(0xFFFFDF7E), StarGlow = Glow(0x99FFD66B);
        static void Star(DrawingContext dc, Point at, double r, double power)
        {
            dc.PushOpacity(power);
            dc.DrawEllipse(StarGlow, null, at, r * 3.4, r * 3.4);
            dc.Pop();
            var g = new StreamGeometry();
            using (var c = g.Open())
                for (int i = 0; i < 10; i++)
                {
                    double a = -Math.PI / 2 + i * Math.PI / 5, q = i % 2 == 0 ? r : r * 0.45;
                    var p = new Point(at.X + Math.Cos(a) * q, at.Y + Math.Sin(a) * q);
                    if (i == 0) c.BeginFigure(p, true, true); else c.LineTo(p, false, false);
                }
            dc.DrawGeometry(StarBrush, null, g);
        }
    }

    sealed class FireworksScene : Scene
    {
        class Spark { public Point P; public Vector V; public double Life, Max; public Pen Pen; }
        class Rocket { public Point P; public double Speed, Target; public uint Color; }
        readonly List<Spark> sparks = new List<Spark>();
        readonly List<Rocket> rockets = new List<Rocket>();
        static readonly uint[] Palette = { 0xFFFFC857, 0xFFFF5D73, 0xFF6EE7FF, 0xFFB79CFF, 0xFF8CF29B, 0xFFFFFFFF };
        double wait;

        protected override void DrawBackground(DrawingContext dc)
        {
            dc.DrawRectangle(Vertical((0xFF05060F, 0), (0xFF141433, 0.65), (0xFF3B2550, 1)), null, new Rect(0, 0, W, H));
            StarField(dc, 200, H * 0.7);
            Skyline(dc, 0xFF17152F, 90, 210, 0.45);
            Skyline(dc, 0xFF0B0A1A, 50, 150, 0.7);
        }

        void Skyline(DrawingContext dc, uint color, double min, double max, double lit)
        {
            var windows = Solid(0xCCFFCF7A);
            for (double x = 0; x < W;)
            {
                double w = Next(46, 110) * U, h = Next(min, max) * U;
                dc.DrawRectangle(Solid(color), null, new Rect(x, H - h, w + 1, h));
                for (double wx = x + 9 * U; wx < x + w - 10 * U; wx += 15 * U)
                    for (double wy = H - h + 12 * U; wy < H - 8 * U; wy += 19 * U)
                        if (Rnd.NextDouble() > lit) dc.DrawRectangle(windows, null, new Rect(wx, wy, 5 * U, 8 * U));
                x += w;
            }
        }

        // Begint met een paar uiteenspattende pijlen, zodat het beeld meteen gevuld is.
        protected override void Setup()
        {
            sparks.Clear(); rockets.Clear();
            Burst(new Point(W * 0.28, H * 0.3), Palette[0]);
            Burst(new Point(W * 0.62, H * 0.22), Palette[2]);
            Burst(new Point(W * 0.8, H * 0.42), Palette[1]);
            foreach (var s in sparks) for (int i = 0; i < 20; i++) Move(s, 1 / 30.0);
        }

        void Burst(Point at, uint color)
        {
            int n = 130; double power = Next(330, 520) * U;
            var second = Palette[Rnd.Next(Palette.Length)];
            for (int i = 0; i < n; i++)
            {
                double a = Next(0, Math.PI * 2), v = power * Math.Sqrt(Next(0.15, 1));
                var pen = new Pen(Solid(i % 4 == 0 ? second : color), Next(2, 3.6) * U) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                pen.Freeze();
                sparks.Add(new Spark { P = at, V = new Vector(Math.Cos(a) * v, Math.Sin(a) * v), Max = Next(1.3, 2.4), Pen = pen });
            }
        }

        void Move(Spark s, double dt)
        {
            s.Life += dt;
            s.V *= Math.Pow(0.32, dt);
            s.V.Y += 95 * U * dt;
            s.P += s.V * dt;
        }

        protected override void Draw(DrawingContext dc, double t, double dt)
        {
            if ((wait -= dt) <= 0)
            {
                wait = Next(0.35, 1.5);
                rockets.Add(new Rocket { P = new Point(Next(0.08, 0.92) * W, H * 0.92), Speed = Next(560, 760) * U, Target = Next(0.12, 0.45) * H, Color = Palette[Rnd.Next(Palette.Length)] });
            }
            for (int i = rockets.Count - 1; i >= 0; i--)
            {
                var r = rockets[i];
                r.P.Y -= r.Speed * dt;
                dc.DrawRectangle(Vertical((0xDDFFE2A8, 0), (0x00FFE2A8, 1)), null, new Rect(r.P.X - 1.5 * U, r.P.Y, 3 * U, 60 * U));
                if (r.P.Y < r.Target) { Burst(r.P, r.Color); rockets.RemoveAt(i); }
            }
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                Move(s, dt);
                if (s.Life >= s.Max) { sparks.RemoveAt(i); continue; }
                dc.PushOpacity(1 - s.Life / s.Max);
                dc.DrawLine(s.Pen, s.P, s.P - s.V * 0.07);
                dc.Pop();
            }
        }
    }

    sealed class AuroraScene : Scene
    {
        Brush[] curtains; Geometry front; Brush frontBrush;
        protected override void DrawBackground(DrawingContext dc)
        {
            dc.DrawRectangle(Vertical((0xFF040A18, 0), (0xFF0B2136, 0.6), (0xFF17404B, 1)), null, new Rect(0, 0, W, H));
            StarField(dc, 340, H * 0.8);
        }

        protected override void Setup()
        {
            curtains = new[]
            {
                Vertical((0x0046F0A8, 0), (0x3046F0A8, 0.55), (0x7A7CFFC4, 0.92), (0x0046F0A8, 1)),
                Vertical((0x00A06BFF, 0), (0x26A06BFF, 0.4), (0x524DE3D0, 0.9), (0x004DE3D0, 1)),
            };
            front = Ridge(H * 0.86, 95 * U, 7, 0.8, 5 * U);
            frontBrush = Vertical((0xFF0A1822, 0), (0xFF050B12, 1));
        }

        protected override void Draw(DrawingContext dc, double t, double dt)
        {
            const int n = 160;
            for (int layer = 0; layer < 2; layer++)
                for (int i = 0; i < n; i++)
                {
                    double x = i / (double)n, s = t * (0.16 + layer * 0.07);
                    double bottom = H * (0.62 - layer * 0.12) + H * 0.09 * Math.Sin(x * 5 + s * 2 + layer * 2) + H * 0.05 * Math.Sin(x * 13 - s * 3);
                    double height = H * (0.42 + 0.14 * Math.Sin(x * 9 + s * 4 + layer));
                    double power = 0.5 + 0.5 * Math.Sin(x * 17 + s * 5) * Math.Sin(x * 4 - s * 2 + layer);
                    dc.PushOpacity(0.35 + 0.65 * power);
                    // Op hele beeldpunten, anders zie je naden tussen de stroken.
                    double left = Math.Floor(x * W), next = Math.Floor((i + 1) * W / n);
                    dc.DrawRectangle(curtains[layer], null, new Rect(left, bottom - height, next - left, height));
                    dc.Pop();
                }
            dc.DrawGeometry(frontBrush, null, front);
        }
    }

    sealed class StarsScene : Scene
    {
        struct Star { public double X, Y, R, Speed, Phase; }
        Star[] stars; double next = 3, shot = -1, sx, sy;
        static readonly Brush White = Solid(0xFFF3F5FF);

        protected override void DrawBackground(DrawingContext dc)
        {
            dc.DrawRectangle(Vertical((0xFF04050F, 0), (0xFF0D1030, 0.7), (0xFF1C1B47, 1)), null, new Rect(0, 0, W, H));
            dc.DrawEllipse(Glow(0x3A7A5CFF), null, new Point(W * 0.3, H * 0.35), W * 0.38, H * 0.42);
            dc.DrawEllipse(Glow(0x30FF6FA8), null, new Point(W * 0.68, H * 0.62), W * 0.36, H * 0.4);
            dc.DrawEllipse(Glow(0x283FC7FF), null, new Point(W * 0.52, H * 0.3), W * 0.25, H * 0.35);
            StarField(dc, 700, H);
        }

        protected override void Setup()
        {
            stars = new Star[170];
            for (int i = 0; i < stars.Length; i++)
            {
                double d = Rnd.NextDouble();
                stars[i] = new Star { X = Next(0, W), Y = Next(0, H), R = (0.7 + d * 1.7) * U, Speed = (2 + d * 9) * U, Phase = Next(0, 6.3) };
            }
        }

        protected override void Draw(DrawingContext dc, double t, double dt)
        {
            for (int i = 0; i < stars.Length; i++)
            {
                ref var s = ref stars[i];
                if ((s.X -= s.Speed * dt) < -3) s.X = W + 3;
                dc.PushOpacity(0.55 + 0.45 * Math.Sin(t * 1.4 + s.Phase));
                dc.DrawEllipse(White, null, new Point(s.X, s.Y), s.R, s.R);
                dc.Pop();
            }
            if (shot < 0 && t > next) { shot = 0; sx = Next(0.3, 0.95) * W; sy = Next(0.05, 0.4) * H; }
            if (shot < 0) return;
            shot += dt;
            double go = shot * 1100 * U;
            var head = new Point(sx - go, sy + go * 0.45);
            var tail = new LinearGradientBrush(C(0xFFFFFFFF), C(0x00FFFFFF), head, head + new Vector(230 * U, -103 * U)) { MappingMode = BrushMappingMode.Absolute };
            dc.PushOpacity(Math.Max(0, 1 - shot / 0.9));
            dc.DrawLine(new Pen(tail, 2.4 * U), head, head + new Vector(230 * U, -103 * U));
            dc.Pop();
            if (shot > 0.9) { shot = -1; next = t + Next(4, 11); }
        }
    }

    sealed class NeonScene : Scene
    {
        Pen grid; Brush floor;
        double Horizon => H * 0.6;
        protected override void DrawBackground(DrawingContext dc)
        {
            dc.DrawRectangle(Vertical((0xFF0D0628, 0), (0xFF3C0F5B, 0.38), (0xFFE0407F, 0.6), (0xFF12062B, 0.601), (0xFF12062B, 1)), null, new Rect(0, 0, W, H));
            StarField(dc, 160, H * 0.35);
            var c = new Point(W / 2, Horizon - 105 * U); double r = 190 * U;
            dc.DrawEllipse(Glow(0x66FF7AB0), null, c, r * 2, r * 2);
            var cut = new GeometryGroup { FillRule = FillRule.Nonzero };
            for (int i = 0; i < 7; i++) cut.Children.Add(new RectangleGeometry(new Rect(c.X - r, c.Y + (i * 27 - 12) * U, 2 * r, (3 + i * 2) * U)));
            var sun = Geometry.Combine(new EllipseGeometry(c, r, r), cut, GeometryCombineMode.Exclude, null);
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, W, Horizon)));
            dc.DrawGeometry(Vertical((0xFFFFE66D, 0), (0xFFFF8A5C, 0.5), (0xFFFF3E88, 1)), null, sun);
            dc.Pop();
            foreach (int side in new[] { -1, 1 })
            {
                var g = new StreamGeometry();
                using (var s = g.Open())
                {
                    s.BeginFigure(new Point(W / 2 + side * W * 0.5, Horizon), true, true);
                    double[] hs = { 170, 110, 190, 95, 130, 50, 70, 0 };
                    for (int i = 0; i < hs.Length; i++) s.LineTo(new Point(W / 2 + side * W * (0.5 - i * 0.052), Horizon - hs[i] * U), true, false);
                }
                dc.DrawGeometry(Solid(0xFF1D0A3D), new Pen(Solid(0xFF43E0FF), 2 * U), g);
            }
        }

        protected override void Setup()
        {
            grid = new Pen(Solid(0xFFFF4FA3), 1.8 * U); grid.Freeze();
            floor = Vertical((0xFFFF4FA3, 0), (0x00FF4FA3, 0.16));
        }

        protected override void Draw(DrawingContext dc, double t, double dt)
        {
            double depth = H - Horizon;
            for (int i = -26; i <= 26; i++)
                dc.DrawLine(grid, new Point(W / 2 + i * 26 * U, Horizon), new Point(W / 2 + i * 230 * U, H));
            double shift = t * 0.9 % 1;
            for (int i = 0; i < 18; i++)
            {
                double z = 18 - i - shift; if (z < 0.3) continue;
                double y = Horizon + depth / z;
                if (y > H) continue;
                dc.PushOpacity(Math.Min(1, 2.6 / z));
                dc.DrawLine(grid, new Point(0, y), new Point(W, y));
                dc.Pop();
            }
            dc.PushOpacity(0.65 + 0.2 * Math.Sin(t * 1.5));
            dc.DrawRectangle(floor, null, new Rect(0, Horizon, W, depth));
            dc.Pop();
        }
    }

    sealed class HalloweenScene : Scene
    {
        struct Bat { public double X, Y, Size, Speed, Phase; }
        Bat[] bats; Point[] pumpkins; Brush mist, light;
        static readonly Brush Black = Solid(0xFF0B0710);

        protected override void DrawBackground(DrawingContext dc)
        {
            dc.DrawRectangle(Vertical((0xFF140A24, 0), (0xFF4A1B45, 0.5), (0xFFC2502B, 1)), null, new Rect(0, 0, W, H));
            StarField(dc, 130, H * 0.4);
            var moon = new Point(W * 0.68, H * 0.3);
            dc.DrawEllipse(Glow(0x77FFC27A), null, moon, 430 * U, 430 * U);
            dc.DrawEllipse(Solid(0xFFFFE3AE), null, moon, 150 * U, 150 * U);
            foreach (var m in new[] { (-50, -40, 26), (45, 20, 36), (-30, 60, 18), (60, -70, 14) })
                dc.DrawEllipse(Solid(0x2AB07A3A), null, new Point(moon.X + m.Item1 * U, moon.Y + m.Item2 * U), m.Item3 * U, m.Item3 * U);
            dc.DrawGeometry(Solid(0xFF2A1230), null, Ridge(H * 0.8, 60 * U, 5, 0.4));
            dc.DrawGeometry(Black, null, Ridge(H * 0.9, 34 * U, 4, 2));
            Branch(dc, new Point(W * 0.13, H * 0.95), -Math.PI / 2, 190 * U, 26 * U, 7);
            pumpkins = new[] { new Point(W * 0.34, H * 0.91), new Point(W * 0.4, H * 0.93), new Point(W * 0.83, H * 0.92) };
            for (int i = 0; i < pumpkins.Length; i++) Pumpkin(dc, pumpkins[i], (i == 1 ? 34 : 52) * U);
        }

        void Branch(DrawingContext dc, Point p, double angle, double length, double width, int depth)
        {
            if (depth == 0) return;
            var end = new Point(p.X + Math.Cos(angle) * length, p.Y + Math.Sin(angle) * length);
            dc.DrawLine(new Pen(Black, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, p, end);
            Branch(dc, end, angle - Next(0.2, 0.65), length * Next(0.62, 0.8), width * 0.63, depth - 1);
            Branch(dc, end, angle + Next(0.2, 0.65), length * Next(0.62, 0.8), width * 0.63, depth - 1);
        }

        static void Pumpkin(DrawingContext dc, Point c, double r)
        {
            dc.DrawRectangle(Solid(0xFF3D5A2A), null, new Rect(c.X - r * 0.09, c.Y - r * 1.05, r * 0.2, r * 0.4));
            foreach (var (dx, color) in new[] { (-0.55, 0xFFC4551Au), (0.55, 0xFFC4551Au), (-0.28, 0xFFDE6A1Fu), (0.28, 0xFFDE6A1Fu), (0, 0xFFF08030u) })
                dc.DrawEllipse(Solid(color), null, new Point(c.X + dx * r, c.Y), r * 0.52, r * 0.75);
            var face = Geometry.Parse("M-0.5,-0.15 L-0.3,-0.42 L-0.1,-0.15 Z M0.1,-0.15 L0.3,-0.42 L0.5,-0.15 Z M-0.6,0.12 Q0,0.35 0.6,0.12 Q0.42,0.55 0.2,0.5 L0.12,0.36 L-0.05,0.38 L-0.1,0.54 Q-0.45,0.5 -0.6,0.12 Z");
            dc.PushTransform(new MatrixTransform(r, 0, 0, r, c.X, c.Y));
            dc.DrawGeometry(Solid(0xFFFFD95E), null, face);
            dc.Pop();
        }

        protected override void Setup()
        {
            bats = new Bat[13];
            for (int i = 0; i < bats.Length; i++)
                bats[i] = new Bat { X = Next(0, W), Y = Next(0.1, 0.55) * H, Size = Next(16, 44) * U, Speed = Next(45, 130) * U, Phase = Next(0, 6.3) };
            mist = Glow(0x30E0C8E8);
            light = Glow(0x88FFB03A);
        }

        protected override void Draw(DrawingContext dc, double t, double dt)
        {
            for (int i = 0; i < bats.Length; i++)
            {
                ref var b = ref bats[i];
                if ((b.X -= b.Speed * dt) < -60 * U) { b.X = W + 60 * U; b.Y = Next(0.1, 0.55) * H; }
                double flap = Math.Sin(t * 9 + b.Phase) * 0.55, y = b.Y + Math.Sin(t * 1.4 + b.Phase) * 18 * U, s = b.Size;
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(b.X, y - s * 0.12), true, true);
                    c.QuadraticBezierTo(new Point(b.X + s * 0.5, y - s * (0.35 + flap)), new Point(b.X + s * 1.2, y - s * flap), false, false);
                    c.QuadraticBezierTo(new Point(b.X + s * 0.7, y - s * flap * 0.3), new Point(b.X + s * 0.2, y + s * 0.25), false, false);
                    c.LineTo(new Point(b.X - s * 0.2, y + s * 0.25), false, false);
                    c.QuadraticBezierTo(new Point(b.X - s * 0.7, y - s * flap * 0.3), new Point(b.X - s * 1.2, y - s * flap), false, false);
                    c.QuadraticBezierTo(new Point(b.X - s * 0.5, y - s * (0.35 + flap)), new Point(b.X, y - s * 0.12), false, false);
                }
                dc.DrawGeometry(Black, null, g);
            }
            for (int i = 0; i < pumpkins.Length; i++)
            {
                dc.PushOpacity(0.6 + 0.25 * Math.Sin(t * 7 + i * 2) * Math.Sin(t * 3.1 + i));
                dc.DrawEllipse(light, null, pumpkins[i], 110 * U, 90 * U);
                dc.Pop();
            }
            for (int i = 0; i < 5; i++)
            {
                double x = (i * 0.27 + t * 0.008) % 1.4 - 0.2;
                dc.DrawEllipse(mist, null, new Point(x * W, H * (0.9 + 0.025 * (i % 3))), W * 0.24, H * 0.07);
            }
        }
    }

    /// <summary>Toont een scene, op hooguit 30 beelden per seconde.</summary>
    sealed class SceneView : FrameworkElement
    {
        readonly Scene scene;
        readonly DrawingVisual visual = new DrawingVisual();
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        double last; Size size; bool running;

        public SceneView(string id) { scene = Scene.Create(id); AddVisualChild(visual); }
        protected override int VisualChildrenCount => 1;
        protected override Visual GetVisualChild(int index) => visual;

        protected override Size ArrangeOverride(Size final)
        {
            if (final != size && final.Width > 1 && final.Height > 1) { size = final; scene.Resize(final.Width, final.Height); Paint(1 / 30.0); }
            return final;
        }

        public bool Running
        {
            get => running;
            set
            {
                if (running == value) return;
                running = value;
                if (value) { clock.Start(); CompositionTarget.Rendering += Tick; }
                else { clock.Stop(); CompositionTarget.Rendering -= Tick; }
            }
        }

        void Tick(object sender, EventArgs e)
        {
            double now = clock.Elapsed.TotalSeconds;
            if (now - last < 0.030 || size.Width <= 1) return;
            double step = Math.Min(0.1, now - last);
            last = now;
            Paint(step);
        }

        void Paint(double step) { using (var dc = visual.RenderOpen()) scene.Render(dc, clock.Elapsed.TotalSeconds, step); }

        public static BitmapSource Thumbnail(string id, int w, int h)
        {
            var scene = Scene.Create(id);
            scene.Resize(w, h);
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen()) scene.Render(dc, 2.2, 1 / 30.0);
            var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(v);
            bitmap.Freeze();
            return bitmap;
        }
    }
}
