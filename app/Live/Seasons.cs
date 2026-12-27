using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Bureaustijl.Live
{
    /// <summary>Scene met vormpjes die rustig vallen of opstijgen.</summary>
    abstract class DriftScene : Scene
    {
        struct Bit { public double X, Y, R, Speed, Sway, Phase, Turn; public Sprite[] Set; }
        Bit[] bits = new Bit[0];
        public override int MaxFps => 24;

        /// <summary>Snelheid in punten per seconde; negatief is omhoog.</summary>
        protected void Fill(int count, Sprite[][] sets, double minR, double maxR, double minSpeed, double maxSpeed, double sway, double turn)
        {
            bits = new Bit[count];
            for (int i = 0; i < count; i++)
            {
                double d = Math.Pow(Rnd.NextDouble(), 1.6);
                bits[i] = new Bit
                {
                    X = Next(0, W), Y = Next(0, H), R = (minR + d * (maxR - minR)) * U, Speed = (minSpeed + d * (maxSpeed - minSpeed)) * U,
                    Sway = Next(0.6, 1.4) * sway * U, Phase = Next(0, 6.3), Turn = Next(-turn, turn), Set = sets[Rnd.Next(sets.Length)],
                };
            }
        }

        protected void Drift(DrawingContext dc, double t, double dt, double wind, double power = 1)
        {
            for (int i = 0; i < bits.Length; i++)
            {
                ref var b = ref bits[i];
                double edge = b.R * 2;
                b.Y += b.Speed * dt;
                b.X += (wind * U + Math.Cos(t * 0.9 + b.Phase) * b.Sway) * dt;
                if (b.Speed > 0 && b.Y > H + edge) { b.Y = -edge; b.X = Next(0, W); }
                if (b.Speed < 0 && b.Y < -edge) { b.Y = H + edge; b.X = Next(0, W); }
                if (b.X > W + edge) b.X = -edge; else if (b.X < -edge) b.X = W + edge;
                int n = b.Set.Length, turn = (int)Math.Floor((t * b.Turn + b.Phase) / 6.2832 * n) % n;
                b.Set[turn < 0 ? turn + n : turn].Draw(dc, power, b.X, b.Y, b.R, b.R);
            }
        }

        protected void Branch(DrawingContext dc, Brush brush, Point p, double angle, double length, double width, int depth, List<Point> tips)
        {
            if (depth == 0) { tips.Add(p); return; }
            if (depth < 3) tips.Add(p);
            var end = new Point(p.X + Math.Cos(angle) * length, p.Y + Math.Sin(angle) * length);
            dc.DrawLine(new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, p, end);
            Branch(dc, brush, end, angle - Next(0.2, 0.6), length * Next(0.66, 0.84), width * 0.64, depth - 1, tips);
            Branch(dc, brush, end, angle + Next(0.2, 0.6), length * Next(0.66, 0.84), width * 0.64, depth - 1, tips);
        }

        /// <summary>Bladerdek van losse toefjes, donker onderop en licht bovenop.</summary>
        protected void Crown(DrawingContext dc, List<Point> tips, double size, params uint[] colors)
        {
            for (int c = 0; c < colors.Length; c++)
            {
                var brush = Solid(colors[c]);
                foreach (var p in tips)
                    for (int i = 0; i < 3; i++)
                    {
                        double r = size * Next(0.35, 1) * (1 - c * 0.18) * U, lift = c * size * 0.28 * U;
                        dc.DrawEllipse(brush, null, new Point(p.X + Next(-1, 1) * size * U, p.Y + Next(-0.8, 0.8) * size * U - lift), r, r * 0.86);
                    }
            }
        }

        /// <summary>Klein boompje in de verte.</summary>
        protected void Bush(DrawingContext dc, double x, double y, double h, uint trunk, params uint[] colors)
        {
            dc.DrawRectangle(Solid(trunk), null, new Rect(x - h * 0.035, y - h * 0.5, h * 0.07, h * 0.55));
            for (int c = 0; c < colors.Length; c++)
                for (int i = 0; i < 9; i++)
                {
                    double r = h * Next(0.13, 0.22) * (1 - c * 0.2);
                    dc.DrawEllipse(Solid(colors[c]), null, new Point(x + Next(-0.26, 0.26) * h, y - h * (0.68 + c * 0.07) + Next(-0.2, 0.17) * h), r, r);
                }
        }

        protected void Cloud(DrawingContext dc, double x, double y, double size, uint color)
        {
            var group = new GeometryGroup { FillRule = FillRule.Nonzero };
            foreach (var (dx, dy, r) in new[] { (-1.1, 0.12, 0.42), (-0.5, -0.12, 0.6), (0.2, -0.28, 0.72), (0.85, 0.02, 0.5), (1.3, 0.2, 0.32) })
                group.Children.Add(new EllipseGeometry(new Point(x + dx * size, y + dy * size), r * size, r * size));
            var flat = Geometry.Combine(group, new RectangleGeometry(new Rect(x - 2 * size, y - 2 * size, 4 * size, 2.4 * size)), GeometryCombineMode.Intersect, null);
            dc.DrawGeometry(Solid(color), null, flat);
        }
    }

    sealed class BlossomScene : DriftScene
    {
        protected override void DrawBackground(DrawingContext dc)
        {
            dc.DrawRectangle(Vertical((0xFF9CC9EA, 0), (0xFFF3D3E4, 0.55), (0xFFFFEBDD, 0.8)), null, new Rect(0, 0, W, H));
            var sun = new Point(W * 0.66, H * 0.46);
            dc.DrawEllipse(Glow(0xAAFFF6D8), null, sun, 420 * U, 420 * U);
            dc.DrawEllipse(Solid(0xFFFFF9E8), null, sun, 62 * U, 62 * U);
            Cloud(dc, W * 0.52, H * 0.2, 60 * U, 0x99FFFFFF); Cloud(dc, W * 0.86, H * 0.28, 44 * U, 0x88FFFFFF);
            dc.DrawGeometry(Solid(0xFFC3B4DB), null, Ridge(H * 0.68, 90 * U, 6, 0.6));
            dc.DrawGeometry(Solid(0xFFA6B7D0), null, Ridge(H * 0.76, 60 * U, 5, 2.4));
            dc.DrawGeometry(Vertical((0xFF9CCB98, 0), (0xFF6FAE7C, 1)), null, Ridge(H * 0.83, 40 * U, 4, 1.1));
            for (int i = 0; i < 15; i++)
            {
                double x = Next(0.25, 1);
                Bush(dc, x * W, RidgeY(x, H * 0.83, 40 * U, 4, 1.1) + 12 * U, Next(70, 130) * U, 0xFF6A4B4B, 0xFFE58FB1, 0xFFF6B3CB, 0xFFFFD3E1);
            }
            dc.DrawGeometry(Vertical((0xFF79B874, 0), (0xFF3F7F56, 1)), null, Ridge(H * 0.92, 30 * U, 4, 3.6));
            for (int i = 0; i < 260; i++)
            {
                double x = Next(0, 1), y = RidgeY(x, H * 0.92, 30 * U, 4, 3.6) + Next(8, 90) * U;
                dc.DrawEllipse(Solid(i % 3 == 0 ? 0xFFFFF4B8 : 0xCCFFD3E1), null, new Point(x * W, y), 2.4 * U, 1.8 * U);
            }
            var tips = new List<Point>();
            Branch(dc, Solid(0xFF4E3539), new Point(W * 0.13, H * 0.98), -1.45, 240 * U, 44 * U, 7, tips);
            Crown(dc, tips, 30, 0xE0D9789F, 0xE6F0A0BF, 0xF0FFC9DB);
        }

        protected override void Setup() => Fill(90, new[] { Sprite.Turning(Sprite.Petal, 0xFFFFC2D6), Sprite.Turning(Sprite.Petal, 0xFFF59BBB), Sprite.Turning(Sprite.Petal, 0xFFFFE3EC) }, 4, 11, 30, 85, 34, 1.6);
        public override void Draw(DrawingContext dc, double t, double dt) => Drift(dc, t, dt, 26);
    }

    sealed class AutumnScene : DriftScene
    {
        protected override void DrawBackground(DrawingContext dc)
        {
            dc.DrawRectangle(Vertical((0xFF5C4B7A, 0), (0xFFD9806B, 0.45), (0xFFFFCB83, 0.75)), null, new Rect(0, 0, W, H));
            var sun = new Point(W * 0.42, H * 0.56);
            dc.DrawEllipse(Glow(0xAAFFE3A0), null, sun, 520 * U, 420 * U);
            dc.DrawEllipse(Solid(0xFFFFF0C4), null, sun, 74 * U, 74 * U);
            dc.DrawGeometry(Solid(0xFFB9647A), null, Ridge(H * 0.7, 70 * U, 6, 2.2));
            dc.DrawGeometry(Solid(0xFF96494F), null, Ridge(H * 0.77, 50 * U, 5, 0.3));
            Wood(dc, 26, H * 0.77, 50, 5, 0.3, 80, 150, 0xFF5C2E38, 0xFFA9483F, 0xFFC9603F);
            dc.DrawGeometry(Vertical((0xFFB56A35, 0), (0xFF7C4027, 1)), null, Ridge(H * 0.86, 40 * U, 4, 1.4));
            Wood(dc, 18, H * 0.86, 40, 4, 1.4, 140, 250, 0xFF4A2A24, 0xFFB5452A, 0xFFDC7A2D, 0xFFF2AF45);
            dc.DrawGeometry(Vertical((0xFF6E3A22, 0), (0xFF32190F, 1)), null, Ridge(H * 0.94, 26 * U, 4, 3.9));
            foreach (var (x, angle) in new[] { (0.06, -1.42), (0.95, -1.72) })
            {
                var tips = new List<Point>();
                Branch(dc, Solid(0xFF2E1A17), new Point(W * x, H), angle, 250 * U, 46 * U, 6, tips);
                Crown(dc, tips, 44, 0xEE9E3522, 0xEED2622A, 0xF0F0A03C);
            }
            uint[] ground = { 0xFFD2622A, 0xFFF0A03C, 0xFFB5452A, 0xFFE9C05A };
            for (int i = 0; i < 420; i++)
            {
                double x = Next(0, 1);
                dc.DrawEllipse(Solid(ground[i % 4]), null, new Point(x * W, RidgeY(x, H * 0.94, 26 * U, 4, 3.9) + Next(2, 90) * U), Next(3, 7) * U, Next(1.5, 3) * U);
            }
        }

        void Wood(DrawingContext dc, int count, double y, double height, double waves, double phase, double min, double max, uint trunk, params uint[] colors)
        {
            for (int i = 0; i < count; i++)
            {
                double x = Next(0, 1);
                if (Math.Abs(x - 0.42) < 0.07) continue; // de zon blijft vrij
                Bush(dc, x * W, RidgeY(x, y, height * U, waves, phase) + 12 * U, Next(min, max) * U, trunk, colors);
            }
        }

        protected override void Setup() => Fill(60, new[] { Sprite.Turning(Sprite.Leaf, 0xFFE8842E), Sprite.Turning(Sprite.Leaf, 0xFFC9452B), Sprite.Turning(Sprite.Leaf, 0xFFF4BE4F), Sprite.Turning(Sprite.Leaf, 0xFF8F3A26) }, 7, 18, 45, 120, 55, 2.2);
        public override void Draw(DrawingContext dc, double t, double dt) => Drift(dc, t, dt, 34);
    }

    sealed class HeartsScene : DriftScene
    {
        struct Orb { public double X, Y, R, Phase; public Sprite Sprite; }
        Orb[] orbs;
        readonly Sprite[] glows = { Sprite.Glow(0x55FF9EC4), Sprite.Glow(0x44FFD08A), Sprite.Glow(0x44C792FF) };

        protected override void DrawBackground(DrawingContext dc)
        {
            dc.DrawRectangle(Vertical((0xFF2A0D33, 0), (0xFF7A1F55, 0.5), (0xFFE0587C, 0.85), (0xFFFF9C8F, 1)), null, new Rect(0, 0, W, H));
            StarField(dc, 180, H * 0.5);
            var moon = new Point(W * 0.72, H * 0.4);
            dc.DrawEllipse(Glow(0x77FFC6D6), null, moon, 430 * U, 430 * U);
            dc.PushTransform(new MatrixTransform(165 * U, 0, 0, 165 * U, moon.X, moon.Y));
            dc.DrawGeometry(Vertical((0xFFFFF1EC, 0), (0xFFFFC2D0, 1)), null, Geometry.Parse(Sprite.Heart));
            dc.Pop();
            dc.DrawGeometry(Solid(0xFF7E2558), null, Ridge(H * 0.82, 60 * U, 5, 1.7));
            dc.DrawGeometry(Solid(0xFF4A1440), null, Ridge(H * 0.9, 40 * U, 4, 0.2));
            var tips = new List<Point>();
            Branch(dc, Solid(0xFF2A0B28), new Point(W * 0.2, H * 0.95), -1.5, 175 * U, 30 * U, 6, tips);
            var heart = Geometry.Parse(Sprite.Heart);
            uint[] colors = { 0xFFC22B5B, 0xFFE8527F, 0xFFFF86A5 };
            for (int i = 0; i < tips.Count * 3; i++)
            {
                double r = Next(9, 19) * U; var p = tips[i % tips.Count];
                dc.PushTransform(new MatrixTransform(r, 0, 0, r, p.X + Next(-24, 24) * U, p.Y + Next(-20, 20) * U));
                dc.DrawGeometry(Solid(colors[i % 3]), null, heart);
                dc.Pop();
            }
        }

        protected override void Setup()
        {
            // Hartjes wiegen heen en weer in plaats van helemaal rond te draaien.
            Sprite[] Upright(uint color) { var all = Sprite.Turning(Sprite.Heart, color, 24, 48); return new[] { all[23], all[0], all[1], all[0] }; }
            Fill(46, new[] { Upright(0xFFFF6E93), Upright(0xFFE23D6D), Upright(0xFFFFB3C4) }, 6, 24, -26, -80, 26, 0.8);
            orbs = new Orb[16];
            for (int i = 0; i < orbs.Length; i++) orbs[i] = new Orb { X = Next(0, W), Y = Next(0.1, 1) * H, R = Next(50, 150) * U, Phase = Next(0, 6.3), Sprite = glows[i % 3] };
        }

        public override void Draw(DrawingContext dc, double t, double dt)
        {
            foreach (var o in orbs) o.Sprite.Draw(dc, 0.5 + 0.5 * Math.Sin(t * 0.6 + o.Phase), o.X, o.Y, o.R, o.R);
            Drift(dc, t, dt, 6, 0.8);
        }
    }

    sealed class BalloonScene : DriftScene
    {
        struct Balloon { public double X, Y, R, Speed, Phase; public Sprite Sprite; }
        static readonly uint[] Colors = { 0xFFE5484D, 0xFFF2B134, 0xFF3FAE6A, 0xFF2F7FE0, 0xFF9A5BE0, 0xFFF0709F };
        readonly Sprite[] sprites = Array.ConvertAll(Colors, Make);
        Balloon[] balloons;

        static Sprite Make(uint color) => new Sprite(100, 220, dc =>
        {
            dc.DrawGeometry(null, new Pen(Solid(0x99FFFFFF), 2), Geometry.Parse("M50,122 C44,150 58,175 50,218"));
            dc.DrawGeometry(Solid(color), null, Geometry.Parse("M50,2 C88,2 98,34 92,62 C86,92 64,112 50,116 C36,112 14,92 8,62 C2,34 12,2 50,2 Z M44,124 L56,124 L50,114 Z"));
            dc.DrawEllipse(Solid(0x66FFFFFF), null, new Point(32, 34), 9, 15);
        }, 1);

        protected override void DrawBackground(DrawingContext dc)
        {
            dc.DrawRectangle(Vertical((0xFF3F8FD9, 0), (0xFF9BD3F2, 0.6), (0xFFFFF0D2, 0.9)), null, new Rect(0, 0, W, H));
            foreach (var (x, y, s) in new[] { (0.12, 0.3, 70), (0.4, 0.17, 54), (0.67, 0.36, 84), (0.9, 0.2, 60), (0.3, 0.52, 46) }) Cloud(dc, W * x, H * y, s * U, 0xD8FFFFFF);
            dc.DrawGeometry(Solid(0xFF8CC7B4), null, Ridge(H * 0.8, 60 * U, 5, 0.9));
            dc.DrawGeometry(Vertical((0xFF6DBE7B, 0), (0xFF3E9360, 1)), null, Ridge(H * 0.88, 44 * U, 4, 2.7));
            // Slinger met vlaggetjes
            for (int s = 0; s < 4; s++)
            {
                double x0 = W * s / 4, w = W / 4;
                Point At(double f) => new Point(x0 + f * w, (14 + 70 * 4 * f * (1 - f)) * U);
                var g = new StreamGeometry();
                using (var c = g.Open()) { c.BeginFigure(At(0), false, false); for (int i = 1; i <= 24; i++) c.LineTo(At(i / 24.0), true, true); }
                dc.DrawGeometry(null, new Pen(Solid(0xFFFFFFFF), 3 * U), g);
                for (int i = 0; i < 9; i++)
                {
                    Point a = At((i + 0.12) / 9), b = At((i + 0.88) / 9);
                    var flag = new StreamGeometry();
                    using (var c = flag.Open()) { c.BeginFigure(a, true, true); c.LineTo(b, false, false); c.LineTo(new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2 + 50 * U), false, false); }
                    dc.DrawGeometry(Solid(Colors[(i + s * 9) % Colors.Length]), null, flag);
                }
            }
        }

        protected override void Setup()
        {
            const string paper = "M-0.7,-0.35 L0.7,-0.35 L0.7,0.35 L-0.7,0.35 Z";
            Fill(80, Array.ConvertAll(Colors, c => Sprite.Turning(paper, c, 12, 24)), 4, 9, 40, 90, 30, 4);
            balloons = new Balloon[17];
            for (int i = 0; i < balloons.Length; i++)
            {
                double d = i / (double)balloons.Length; // van achter naar voren
                balloons[i] = new Balloon { X = Next(0, W), Y = Next(0, 1.2) * H, R = (24 + d * 40) * U, Speed = (22 + d * 45) * U, Phase = Next(0, 6.3), Sprite = sprites[i % sprites.Length] };
            }
        }

        public override void Draw(DrawingContext dc, double t, double dt)
        {
            for (int i = 0; i < balloons.Length; i++)
            {
                ref var b = ref balloons[i];
                if ((b.Y -= b.Speed * dt) < -b.R * 4) { b.Y = H + b.R * 2; b.X = Next(0, W); }
                b.Sprite.Draw(dc, 1, new Rect(b.X + Math.Sin(t * 0.8 + b.Phase) * 16 * U - b.R, b.Y - b.R, b.R * 2, b.R * 4.4));
            }
            Drift(dc, t, dt, 8);
        }
    }

    sealed class OceanScene : DriftScene
    {
        struct Fish { public double X, Y, Size, Speed, Phase; public Sprite[] Set; }
        static readonly (uint Body, uint Mark)[] Kinds = { (0xFFFF8A3D, 0xFFFFF3E0), (0xFFFFD84D, 0xFF2B4C9B), (0xFF5BC8FF, 0xFFFFE680), (0xFFE86FA8, 0xFFFFD6E8) };
        Fish[] fish;
        // Per soort: links en rechts, elk met twee standen van de staart.
        readonly Sprite[][] sets = Array.ConvertAll(Kinds, k => new[] { Make(k.Body, k.Mark, -1, 0), Make(k.Body, k.Mark, -1, 1), Make(k.Body, k.Mark, 1, 0), Make(k.Body, k.Mark, 1, 1) });

        static Sprite Make(uint body, uint mark, int side, int tail) => new Sprite(120, 80, dc =>
        {
            dc.PushTransform(new MatrixTransform(-side, 0, 0, 1, side > 0 ? 120 : 0, 0)); // getekend met de kop naar links
            dc.DrawGeometry(Solid(body), null, Geometry.Parse(tail == 0 ? "M84,40 L116,18 Q106,40 116,62 Z" : "M84,40 L108,24 Q102,40 108,56 Z"));
            dc.DrawGeometry(Solid(mark), null, Geometry.Parse("M40,18 Q58,0 74,20 Z M50,60 Q58,76 68,58 Z"));
            var shape = new EllipseGeometry(new Point(48, 40), 42, 24);
            dc.DrawGeometry(Solid(body), null, shape);
            dc.PushClip(shape);
            dc.DrawRectangle(Solid(mark), null, new Rect(34, 10, 8, 60));
            dc.DrawRectangle(Solid(mark), null, new Rect(60, 10, 8, 60));
            dc.Pop();
            dc.DrawEllipse(Solid(0xFFFFFFFF), null, new Point(20, 34), 6, 6);
            dc.DrawEllipse(Solid(0xFF10202E), null, new Point(18.5, 34), 3.2, 3.2);
            dc.Pop();
        }, 1);

        protected override void DrawBackground(DrawingContext dc)
        {
            dc.DrawRectangle(Vertical((0xFF58CFE0, 0), (0xFF1C8DBB, 0.3), (0xFF0D4C86, 0.7), (0xFF082C57, 1)), null, new Rect(0, 0, W, H));
            for (int i = 0; i < 9; i++)
            {
                double x = W * (0.02 + i * 0.12) + Next(-30, 30) * U, w = Next(40, 110) * U;
                var ray = new StreamGeometry();
                using (var c = ray.Open()) { c.BeginFigure(new Point(x, 0), true, true); c.LineTo(new Point(x + w, 0), false, false); c.LineTo(new Point(x + w * 2.4 - 260 * U, H * 0.85), false, false); c.LineTo(new Point(x - 330 * U, H * 0.85), false, false); }
                dc.DrawGeometry(Vertical((0x40E8FFFF, 0), (0x00E8FFFF, 1)), null, ray);
            }
            dc.DrawGeometry(Solid(0xFF0F4A78), null, Ridge(H * 0.84, 80 * U, 6, 0.5));
            dc.DrawGeometry(Solid(0xFF0B3A63), null, Ridge(H * 0.9, 50 * U, 5, 2.1));
            foreach (var (x, color, size) in new[] { (0.09, 0xFFE4607Eu, 90), (0.17, 0xFFF29A4Au, 62), (0.79, 0xFFB565D8u, 84), (0.9, 0xFFEF6F6Cu, 100), (0.55, 0xFF3FB6A8u, 56) })
                Branch(dc, Solid(color), new Point(W * x, H * 0.97), -1.57, size * U, size * 0.2 * U, 5, new List<Point>());
            for (int i = 0; i < 34; i++)
            {
                double x = Next(0, W), h = Next(70, 230) * U, lean = Next(-30, 30) * U;
                var weed = new StreamGeometry();
                using (var c = weed.Open()) { c.BeginFigure(new Point(x, H), false, false); c.BezierTo(new Point(x + lean, H - h * 0.35), new Point(x - lean, H - h * 0.7), new Point(x + lean, H - h), true, true); }
                dc.DrawGeometry(null, new Pen(Solid(i % 2 == 0 ? 0xFF1F8A6D : 0xFF2FA57A), Next(5, 10) * U) { EndLineCap = PenLineCap.Round }, weed);
            }
            dc.DrawGeometry(Vertical((0xFFD9C08A, 0), (0xFF9C8558, 1)), null, Ridge(H * 0.965, 14 * U, 5, 1));
        }

        protected override void Setup()
        {
            var ring = new Sprite(32, 32, dc =>
            {
                dc.DrawEllipse(Solid(0x30FFFFFF), new Pen(Solid(0xBBEFFFFF), 2), new Point(16, 16), 14, 14);
                dc.DrawEllipse(Solid(0xCCFFFFFF), null, new Point(11, 11), 3, 3);
            }, 5);
            Fill(55, new[] { new[] { ring } }, 3, 15, -40, -110, 22, 0);
            fish = new Fish[19];
            for (int i = 0; i < fish.Length; i++)
                fish[i] = new Fish { X = Next(0, W), Y = Next(0.14, 0.82) * H, Size = Next(22, 58) * U, Speed = Next(28, 85) * U * (Rnd.Next(2) == 0 ? -1 : 1), Phase = Next(0, 6.3), Set = sets[i % sets.Length] };
        }

        public override void Draw(DrawingContext dc, double t, double dt)
        {
            for (int i = 0; i < fish.Length; i++)
            {
                ref var f = ref fish[i];
                f.X += f.Speed * dt;
                if (f.X < -f.Size * 2) { f.X = W + f.Size * 2; f.Y = Next(0.14, 0.82) * H; }
                if (f.X > W + f.Size * 2) { f.X = -f.Size * 2; f.Y = Next(0.14, 0.82) * H; }
                int pose = (f.Speed > 0 ? 2 : 0) + (Math.Sin(t * 7 + f.Phase) > 0 ? 1 : 0);
                f.Set[pose].Draw(dc, 1, f.X, f.Y + Math.Sin(t * 1.1 + f.Phase) * 10 * U, f.Size, f.Size * 0.667);
            }
            Drift(dc, t, dt, 0);
        }
    }

    sealed class BeachScene : Scene
    {
        struct Glint { public double X, Y, W, Phase, Speed; }
        Glint[] glints;
        readonly Sprite glint = Sprite.Dot(0xFFFFE9B0);
        double Horizon => H * 0.62;
        public override int MaxFps => 15;

        protected override void DrawBackground(DrawingContext dc)
        {
            dc.DrawRectangle(Vertical((0xFF27285C, 0), (0xFF8E3F78, 0.3), (0xFFF0705E, 0.52), (0xFFFFC271, 0.62)), null, new Rect(0, 0, W, H));
            StarField(dc, 90, H * 0.25);
            var sun = new Point(W * 0.5, Horizon - 30 * U);
            dc.DrawEllipse(Glow(0x99FFE08A), null, sun, 460 * U, 400 * U);
            dc.DrawEllipse(Vertical((0xFFFFF3B8, 0), (0xFFFFB45C, 1)), null, sun, 110 * U, 110 * U);
            foreach (var (x, y, w) in new[] { (0.2, 0.36, 190), (0.34, 0.42, 120), (0.7, 0.33, 170), (0.82, 0.44, 210) })
                dc.DrawRoundedRectangle(Solid(0x66FFB3A0), null, new Rect(W * x - w * U, H * y, w * 2 * U, 12 * U), 6 * U, 6 * U);
            dc.DrawRectangle(Vertical((0xFFE8806A, 0), (0xFF8A3F74, 0.3), (0xFF2C2A62, 1)), null, new Rect(0, Horizon, W, H - Horizon));
            dc.DrawRectangle(Solid(0x44FFF0C0), null, new Rect(0, Horizon, W, 2 * U));
            // Zeilbootje op de horizon
            dc.PushTransform(new MatrixTransform(U, 0, 0, U, W * 0.69, Horizon + 8 * U));
            dc.DrawGeometry(Solid(0xFF2A1B3F), null, Geometry.Parse("M-34,0 L34,0 L22,14 L-24,14 Z M-3,-4 L-3,-74 L-34,-6 Z M3,-4 L3,-84 L30,-6 Z"));
            dc.Pop();
            var sand = new StreamGeometry();
            using (var c = sand.Open())
            {
                c.BeginFigure(new Point(-20, H * 0.86), true, true);
                c.BezierTo(new Point(W * 0.3, H * 0.86), new Point(W * 0.45, H * 0.97), new Point(W * 0.62, H * 0.95), false, false);
                c.BezierTo(new Point(W * 0.8, H * 0.93), new Point(W * 0.9, H * 0.88), new Point(W + 20, H * 0.88), false, false);
                c.LineTo(new Point(W + 20, H + 20), false, false); c.LineTo(new Point(-20, H + 20), false, false);
            }
            dc.DrawGeometry(Vertical((0xFF7C4A5E, 0), (0xFF3A2140, 1)), new Pen(Solid(0x88FFE3D0), 5 * U), sand);
            Palm(dc, W * 0.1, H * 0.9, 560, 90); Palm(dc, W * 0.19, H * 0.92, 380, 60); Palm(dc, W * 0.91, H * 0.92, 500, -110);
        }

        void Palm(DrawingContext dc, double x, double y, double height, double lean)
        {
            var dark = Solid(0xFF1B1030);
            var top = new Point(x + lean * U, y - height * U);
            var trunk = new StreamGeometry();
            using (var c = trunk.Open())
            {
                c.BeginFigure(new Point(x - 15 * U, y), true, true);
                c.QuadraticBezierTo(new Point(x - 6 * U, y - height * 0.55 * U), new Point(top.X - 6 * U, top.Y), false, false);
                c.LineTo(new Point(top.X + 6 * U, top.Y), false, false);
                c.QuadraticBezierTo(new Point(x + 14 * U, y - height * 0.5 * U), new Point(x + 17 * U, y), false, false);
            }
            dc.DrawGeometry(dark, null, trunk);
            double size = height * 0.42 * U;
            foreach (var angle in new[] { -3.0, -2.5, -2.0, -1.4, -0.9, -0.4, 0.05, 2.9 })
            {
                var end = new Point(top.X + Math.Cos(angle) * size, top.Y + Math.Sin(angle) * size * 0.55 + size * 0.42);
                var mid = new Point(top.X + Math.Cos(angle) * size * 0.6, top.Y + Math.Sin(angle) * size * 0.75 - size * 0.12);
                var leaf = new StreamGeometry();
                using (var c = leaf.Open())
                {
                    c.BeginFigure(top, true, true);
                    c.QuadraticBezierTo(new Point(mid.X, mid.Y - size * 0.12), end, false, false);
                    for (int i = 5; i >= 1; i--) // rafelige onderkant
                    {
                        double f = i / 6.0;
                        var on = new Point((1 - f) * (1 - f) * top.X + 2 * f * (1 - f) * mid.X + f * f * end.X, (1 - f) * (1 - f) * top.Y + 2 * f * (1 - f) * mid.Y + f * f * end.Y);
                        c.LineTo(new Point(on.X, on.Y + size * 0.17 * Math.Sin(f * 3.1)), false, false);
                        c.LineTo(new Point(on.X - Math.Cos(angle) * size * 0.05, on.Y + size * 0.03), false, false);
                    }
                }
                dc.DrawGeometry(dark, null, leaf);
            }
            foreach (var dx in new[] { -9, 8 }) dc.DrawEllipse(dark, null, new Point(top.X + dx * U, top.Y + 13 * U), 11 * U, 11 * U);
        }

        protected override void Setup()
        {
            glints = new Glint[110];
            for (int i = 0; i < glints.Length; i++)
            {
                double depth = Math.Pow(Rnd.NextDouble(), 1.4);
                double spread = (90 + depth * 330) * U;
                glints[i] = new Glint { X = W * 0.5 + (Rnd.NextDouble() + Rnd.NextDouble() - 1) * spread, Y = Horizon + (4 + depth * 270) * U, W = (10 + depth * 50) * U, Phase = Next(0, 6.3), Speed = Next(0.8, 2.4) };
            }
        }

        public override void Draw(DrawingContext dc, double t, double dt)
        {
            foreach (var g in glints)
            {
                double power = Math.Sin(t * g.Speed + g.Phase);
                if (power > 0) glint.Draw(dc, power * 0.75, g.X + Math.Sin(t * 0.5 + g.Phase) * 8 * U, g.Y, g.W, Math.Max(1, g.W * 0.05));
            }
        }
    }

    sealed class RainScene : Scene
    {
        struct Drop { public double X, Y, Length, Speed, Power; }
        struct Sign { public Rect At; public Sprite Sprite; public double Phase; }
        struct Ripple { public double X, Y, Age, Speed; }
        Drop[] drops; Ripple[] ripples;
        readonly List<Sign> signs = new List<Sign>();
        readonly Sprite streak = Sprite.Strip(Vertical((0x00CFE6FF, 0), (0xBBCFE6FF, 1)));
        readonly Sprite ring = new Sprite(64, 24, dc => dc.DrawEllipse(null, new Pen(Solid(0xAAD8ECFF), 1.6), new Point(32, 12), 30, 10.5));
        static readonly uint[] Neon = { 0xFFFF4F9A, 0xFF3FE0FF, 0xFFFFC94D, 0xFF9B6BFF, 0xFF5CF2A0 };
        double Street => H * 0.8;

        protected override void DrawBackground(DrawingContext dc)
        {
            signs.Clear();
            dc.DrawRectangle(Vertical((0xFF0A1022, 0), (0xFF1D2547, 0.55), (0xFF3C2F5C, 0.8)), null, new Rect(0, 0, W, H));
            var city = new DrawingGroup();
            using (var c = city.Open())
            {
                c.PushTransform(new TranslateTransform(0, Street - H));
                Skyline(c, 0xFF1D2342, 330, 560, 0.72);
                Skyline(c, 0xFF141932, 190, 420, 0.6);
                Skyline(c, 0xFF0B0F20, 90, 230, 0.75);
                c.Pop();
                for (int i = 0; i < 11; i++)
                {
                    uint color = Neon[i % Neon.Length];
                    bool tall = i % 3 != 1;
                    double w = (tall ? 26 : 96) * U, h = (tall ? 110 : 34) * U, x = W * (0.04 + i * 0.09) + Next(-20, 20) * U, y = Street - Next(110, 260) * U;
                    var r = new Rect(x, y, w, h);
                    c.DrawRoundedRectangle(Solid(0xFF0B0F20), new Pen(Solid(color), 3 * U), r, 5 * U, 5 * U);
                    int marks = tall ? 4 : 3;
                    for (int k = 0; k < marks; k++)
                        c.DrawRectangle(Solid(color), null, tall ? new Rect(x + 7 * U, y + (12 + k * 24) * U, 12 * U, 14 * U) : new Rect(x + (13 + k * 25) * U, y + 10 * U, 16 * U, 14 * U));
                    signs.Add(new Sign { At = new Rect(x - 70 * U, y - 60 * U, w + 140 * U, h + 120 * U), Sprite = Sprite.Glow(color & 0xFFFFFF | 0x66000000), Phase = Next(0, 6.3) });
                }
            }
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, W, Street)));
            dc.DrawDrawing(city);
            dc.Pop();
            // Natte straat: dezelfde stad, omgekeerd en donkerder
            dc.DrawRectangle(Solid(0xFF0A0E1C), null, new Rect(0, Street, W, H - Street));
            dc.PushClip(new RectangleGeometry(new Rect(0, Street, W, H - Street)));
            dc.PushOpacity(0.5);
            dc.PushTransform(new MatrixTransform(1, 0, 0, -0.7, 0, Street * 1.7));
            dc.DrawDrawing(city);
            dc.Pop(); dc.Pop();
            dc.DrawRectangle(Vertical((0x660A0E1C, 0), (0xDD0A0E1C, 1)), null, new Rect(0, Street, W, H - Street));
            dc.Pop();
            dc.DrawRectangle(Solid(0xFF2B3357), null, new Rect(0, Street - 2 * U, W, 4 * U));
        }

        protected override void Setup()
        {
            drops = new Drop[170];
            for (int i = 0; i < drops.Length; i++)
            {
                double d = Rnd.NextDouble();
                drops[i] = new Drop { X = Next(0, W), Y = Next(-0.1, 1) * H, Length = (26 + d * 58) * U, Speed = (620 + d * 620) * U, Power = 0.25 + d * 0.55 };
            }
            ripples = new Ripple[26];
            for (int i = 0; i < ripples.Length; i++) ripples[i] = new Ripple { X = Next(0, W), Y = Next(Street + 14 * U, H), Age = Next(0, 1), Speed = Next(0.9, 1.7) };
        }

        public override void Draw(DrawingContext dc, double t, double dt)
        {
            for (int i = 0; i < signs.Count; i++)
            {
                double power = 0.75 + 0.2 * Math.Sin(t * 1.3 + signs[i].Phase);
                if (i % 4 == 2 && Math.Sin(t * 0.9 + signs[i].Phase) > 0.8 && Math.Sin(t * 37) > 0) power = 0.15; // kapotte lamp
                signs[i].Sprite.Draw(dc, power, signs[i].At);
            }
            for (int i = 0; i < ripples.Length; i++)
            {
                ref var r = ref ripples[i];
                if ((r.Age += r.Speed * dt) > 1) { r.Age = 0; r.X = Next(0, W); r.Y = Next(Street + 14 * U, H); }
                double size = (6 + r.Age * 34) * U;
                ring.Draw(dc, (1 - r.Age) * 0.8, r.X, r.Y, size, size * 0.36);
            }
            double width = Math.Max(1, 1.5 * U);
            for (int i = 0; i < drops.Length; i++)
            {
                ref var d = ref drops[i];
                if ((d.Y += d.Speed * dt) > H) { d.Y = -d.Length; d.X = Next(0, W); }
                streak.Draw(dc, d.Power, new Rect(d.X, d.Y, width, d.Length));
            }
        }
    }

    sealed class FirefliesScene : Scene
    {
        struct Fly { public double X, Y, R, Phase, Range, Speed; }
        Fly[] flies;
        readonly Sprite glow = Sprite.Glow(0x66D8FF6A, 0xFFF6FFC4, 0.13);
        public override int MaxFps => 20;

        protected override void DrawBackground(DrawingContext dc)
        {
            dc.DrawRectangle(Vertical((0xFF061A26, 0), (0xFF0F4044, 0.55), (0xFF2C7360, 0.85)), null, new Rect(0, 0, W, H));
            StarField(dc, 200, H * 0.4);
            var moon = new Point(W * 0.3, H * 0.24);
            dc.DrawEllipse(Glow(0x66DFFBE8), null, moon, 360 * U, 360 * U);
            dc.DrawEllipse(Solid(0xFFEFFBEA), null, moon, 58 * U, 58 * U);
            Forest(dc, 60, 0.72, 220, 420, 0xFF1D5A54); Mist(dc, 0.72);
            Forest(dc, 44, 0.82, 260, 500, 0xFF12423F); Mist(dc, 0.82);
            Forest(dc, 26, 0.94, 330, 640, 0xFF08262A);
            dc.DrawGeometry(Vertical((0xFF0A2A28, 0), (0xFF04120F, 1)), null, Ridge(H * 0.93, 24 * U, 4, 2.2));
            var grass = Solid(0xFF051A17);
            for (int i = 0; i < 420; i++)
            {
                double x = Next(0, W), h = Next(20, 74) * U, lean = Next(-14, 14) * U;
                var g = new StreamGeometry();
                using (var c = g.Open()) { c.BeginFigure(new Point(x - 3 * U, H), true, true); c.QuadraticBezierTo(new Point(x, H - h * 0.6), new Point(x + lean, H - h), false, false); c.QuadraticBezierTo(new Point(x + 3 * U, H - h * 0.6), new Point(x + 4 * U, H), false, false); }
                dc.DrawGeometry(grass, null, g);
            }
        }

        void Forest(DrawingContext dc, int count, double y, double min, double max, uint color)
        {
            var brush = Solid(color);
            for (int i = 0; i < count; i++)
            {
                double x = (i + Next(0, 1)) / count, open = Math.Min(1, 0.45 + Math.Abs(x - 0.48) * 1.6); // open plek in het midden
                dc.DrawGeometry(brush, null, Tree(x * W, H * y + 30 * U, Next(min, max) * open * U));
            }
            dc.DrawRectangle(brush, null, new Rect(0, H * y, W, H));
        }

        void Mist(DrawingContext dc, double y)
        {
            for (int i = 0; i < 5; i++) dc.DrawEllipse(Glow(0x2AB8F0D8), null, new Point(W * (i * 0.25), H * y), W * 0.25, H * 0.09);
        }

        protected override void Setup()
        {
            flies = new Fly[46];
            for (int i = 0; i < flies.Length; i++) flies[i] = new Fly { X = Next(0.02, 0.98) * W, Y = Next(0.45, 0.95) * H, R = Next(14, 34) * U, Phase = Next(0, 6.3), Range = Next(30, 110) * U, Speed = Next(0.15, 0.45) };
        }

        public override void Draw(DrawingContext dc, double t, double dt)
        {
            foreach (var f in flies)
            {
                double power = 0.5 + 0.6 * Math.Sin(t * f.Speed * 4 + f.Phase * 3);
                if (power <= 0.05) continue;
                glow.Draw(dc, power, f.X + Math.Sin(t * f.Speed + f.Phase) * f.Range, f.Y + Math.Sin(t * f.Speed * 1.7 + f.Phase * 2) * f.Range * 0.5, f.R, f.R);
            }
        }
    }
}
