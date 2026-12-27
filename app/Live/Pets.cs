using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Bureaustijl.Live
{
    /// <summary>Waar het huisdier loopt en wat het doet: een stuk wandelen, dan even zitten.</summary>
    sealed class PetWalk
    {
        readonly Random rnd = new Random();
        readonly Pet pet;
        double left = 8; // seconden tot de volgende verandering
        public double X = 60;
        public bool Sitting, ToLeft;
        public int Frame;

        public PetWalk(Pet pet) { this.pet = pet; }
        double Speed => pet == Pet.Duck || pet == Pet.Penguin ? 16 : pet == Pet.Dog ? 34 : 24;
        /// <summary>Een zittend dier hoeft bijna niet getekend te worden.</summary>
        public double Interval => Sitting && pet != Pet.Ghost ? 0.7 : 0.125;

        public void Step(double dt, double width)
        {
            Frame++;
            if ((left -= dt) <= 0)
            {
                Sitting = !Sitting;
                left = Sitting ? 5 + rnd.NextDouble() * 12 : 8 + rnd.NextDouble() * 22;
                if (!Sitting && rnd.Next(3) == 0) ToLeft = !ToLeft;
            }
            if (Sitting) return;
            X += (ToLeft ? -Speed : Speed) * dt;
            if (X < 4) { X = 4; ToLeft = false; }
            if (X > width - PetView.PetWidth - 4) { X = Math.Max(4, width - PetView.PetWidth - 4); ToLeft = true; }
        }
    }

    /// <summary>Tekent het dier in zijn huidige houding. De poten staan op de onderrand.</summary>
    sealed class PetView : FrameworkElement
    {
        public const double PetWidth = 40, PetHeight = 30;
        readonly Pet pet;
        readonly PetWalk walk;

        public PetView(Pet pet, PetWalk walk)
        {
            this.pet = pet; this.walk = walk;
            Width = PetWidth; Height = PetHeight; IsHitTestVisible = false;
        }

        static Brush B(uint c) { var b = new SolidColorBrush(Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c)); b.Freeze(); return b; }
        static Pen Line(uint c, double w) { var p = new Pen(B(c), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }
        static Geometry G(string s) { var g = Geometry.Parse(s); g.Freeze(); return g; }
        static readonly Brush Dark = B(0xFF2A2230), White = B(0xFFFFFFFF), Beak = B(0xFFF59A2C), Pink = B(0xFFF2A0A8);
        static readonly Geometry CatEars = G("M24,8 L24.5,1 L29,5 Z M31,5 L35.5,1 L36,8 Z"), DogEar = G("M25,5 C20,5 20,14 24,15 C27,14 27,8 28,6 Z"),
            Wing = G("M10,17 C14,13 21,15 22,19 C18,23 12,22 10,17 Z"), DuckTail = G("M8,17 L2,12 L6,21 Z"),
            Sheet = G("M9,27 L9,13 C9,-1 31,-1 31,13 L31,27 L27.3,23.6 L23.7,27 L20,23.6 L16.3,27 L12.7,23.6 Z");

        protected override void OnRender(DrawingContext dc)
        {
            if (walk.ToLeft) dc.PushTransform(new MatrixTransform(-1, 0, 0, 1, PetWidth, 0));
            bool sit = walk.Sitting;
            double swing = sit ? 0 : Math.Sin(walk.Frame * Math.PI / 2 + 0.6);
            bool blink = walk.Frame % 22 == 21;
            switch (pet)
            {
                case Pet.Cat: FourLegs(dc, 0xFFF0A04B, 0xFFD67F2C, true, sit, swing, blink); break;
                case Pet.Dog: FourLegs(dc, 0xFFC08A5B, 0xFF7E5232, false, sit, swing, blink); break;
                case Pet.Duck: Duck(dc, sit, swing, blink); break;
                case Pet.Penguin: Penguin(dc, sit, swing, blink); break;
                case Pet.Ghost: Ghost(dc, blink); break;
            }
            if (walk.ToLeft) dc.Pop();
        }

        static void Eye(DrawingContext dc, double x, double y, double r, bool blink)
        {
            if (blink) dc.DrawLine(Line(0xFF2A2230, 1), new Point(x - r, y), new Point(x + r, y));
            else { dc.DrawEllipse(Dark, null, new Point(x, y), r, r * 1.2); dc.DrawEllipse(White, null, new Point(x + r * 0.3, y - r * 0.4), r * 0.35, r * 0.35); }
        }

        void FourLegs(DrawingContext dc, uint coat, uint shade, bool cat, bool sit, double swing, bool blink)
        {
            Brush fur = B(coat), dark = B(shade);
            double tail = Math.Sin(walk.Frame * (cat ? 0.35 : 1.4)) * (cat ? 2.5 : 3.5);
            if (sit)
            {
                dc.DrawGeometry(null, Line(cat ? coat : shade, 3), Curve(new Point(12, 27), new Point(4, 28), new Point(4 + tail, cat ? 18 : 20)));
                dc.DrawEllipse(fur, null, new Point(17, 23), 8, 7);
                dc.DrawGeometry(fur, null, G("M12,24 C14,14 22,10 28,12 L29,29.5 L24,29.5 L22,24 Z"));
                dc.DrawLine(Line(shade, 1), new Point(25.5, 23), new Point(25.5, 29));
                dc.DrawRoundedRectangle(fur, null, new Rect(12, 26, 12, 4), 2, 2);
            }
            else
            {
                dc.DrawGeometry(null, Line(cat ? coat : shade, 3), Curve(new Point(8, 17), new Point(3, 15), new Point(3 + tail, cat ? 6 : 9)));
                void Leg(double x, double s, uint c) => dc.DrawLine(Line(c, 3.4), new Point(x, 20), new Point(x + s * 3.2, 28.2));
                Leg(12, -swing, shade); Leg(26, swing, shade);
                Leg(9.5, swing, coat); Leg(23.5, -swing, coat);
                dc.DrawRoundedRectangle(fur, null, new Rect(6, 12.5, 23, 10.5), 5.2, 5.2);
                if (cat) foreach (var x in new[] { 11, 15, 19 }) dc.DrawLine(Line(shade, 1.8), new Point(x, 13.6), new Point(x, 17));
                else dc.DrawEllipse(dark, null, new Point(13, 16), 4, 3);
            }
            if (cat) dc.DrawGeometry(fur, null, CatEars);
            dc.DrawEllipse(fur, null, new Point(30, 10.5), 7.4, 6.6);
            if (cat)
            {
                dc.DrawLine(Line(shade, 1.4), new Point(30, 4.6), new Point(30, 7));
                Eye(dc, 28.2, 10, 1.2, blink); Eye(dc, 33.6, 10, 1.2, blink);
                dc.DrawEllipse(Pink, null, new Point(31.2, 12.6), 1.1, 0.8);
            }
            else
            {
                dc.DrawRoundedRectangle(B(0xFFE3BE96), null, new Rect(30, 9.5, 9, 6), 3, 3);
                dc.DrawEllipse(Dark, null, new Point(38, 11), 1.6, 1.3);
                Eye(dc, 31, 8, 1.2, blink);
                dc.DrawGeometry(dark, null, DogEar);
            }
        }

        static Geometry Curve(Point a, Point b, Point c)
        {
            var g = new StreamGeometry();
            using (var s = g.Open()) { s.BeginFigure(a, false, false); s.QuadraticBezierTo(b, c, true, true); }
            return g;
        }

        void Duck(DrawingContext dc, bool sit, double swing, bool blink)
        {
            Brush body = B(0xFFFFD84D);
            double drop = sit ? 4 : Math.Abs(swing) * 0.8;
            if (!sit) foreach (int side in new[] { -1, 1 })
            {
                double foot = 17 + side * swing * 3.5;
                dc.DrawLine(Line(0xFFF59A2C, 1.8), new Point(17, 23), new Point(foot, 28.5));
                dc.DrawLine(Line(0xFFF59A2C, 2), new Point(foot, 28.8), new Point(foot + 3.4, 28.8));
            }
            dc.PushTransform(new TranslateTransform(0, drop));
            dc.DrawGeometry(body, null, DuckTail);
            dc.DrawEllipse(body, null, new Point(16, 18.5), 11, 7);
            dc.DrawEllipse(body, null, new Point(26, 9.5), 6.4, 6.2);
            dc.DrawGeometry(body, null, G("M19,14 L21,9 L31,12 L26,20 Z"));
            dc.DrawRoundedRectangle(Beak, null, new Rect(31, 8.6, 7, 3.8), 1.9, 1.9);
            dc.DrawGeometry(B(0xFFF2BE2B), null, Wing);
            Eye(dc, 28, 8, 1.2, blink);
            dc.Pop();
        }

        void Penguin(DrawingContext dc, bool sit, double swing, bool blink)
        {
            foreach (int side in new[] { -1, 1 }) dc.DrawEllipse(Beak, null, new Point(20 + side * 4 + (side > 0 ? 1 : 0), 28.4 - Math.Max(0, side * swing) * 1.6), 3.4, 1.6);
            dc.PushTransform(new RotateTransform(swing * 6, 20, 29));
            Brush black = B(0xFF27324A);
            dc.DrawEllipse(black, null, new Point(20, 16), 9.2, 13);
            dc.DrawEllipse(White, null, new Point(21.8, 19), 6.4, 9);
            dc.DrawEllipse(White, null, new Point(22.6, 9.4), 5, 4.4);
            double flap = sit ? 0 : swing * 1.5;
            dc.DrawGeometry(null, Line(0xFF1C2437, 3.6), Curve(new Point(12.4, 13.5), new Point(9.4, 18), new Point(9 - flap, 22)));
            dc.DrawGeometry(Beak, null, G("M25,9.6 L31.4,11.4 L25,13 Z"));
            Eye(dc, 23.6, 8.2, 1.2, blink);
            dc.DrawRectangle(B(0xFFE0433F), null, new Rect(12.4, 13.6, 15.6, 2.8)); // sjaal
            dc.Pop();
        }

        void Ghost(DrawingContext dc, bool blink)
        {
            dc.PushTransform(new TranslateTransform(0, Math.Sin(walk.Frame * 0.3) * 1.5));
            dc.PushOpacity(0.88);
            dc.DrawGeometry(B(0xFFF1F0FF), null, Sheet);
            dc.Pop();
            Eye(dc, 20.5, 11, 1.9, blink); Eye(dc, 27, 11, 1.9, blink);
            dc.DrawEllipse(Dark, null, new Point(24, 16), 1.6, 2);
            dc.Pop();
        }
    }

    /// <summary>
    /// Klein doorklikbaar venster dat over de rand van de taakbalk schuift. Zo hoeft Windows alleen dit stukje opnieuw
    /// te tekenen en niet de hele breedte van de taakbalk.
    /// </summary>
    sealed class PetWindow : OverlayWindow
    {
        readonly PetWalk walk;
        readonly PetView view;
        readonly System.Windows.Threading.DispatcherTimer timer = new System.Windows.Threading.DispatcherTimer();
        RECT bar;
        double scale = 1;

        public PetWindow(Pet pet)
        {
            Title = "Bureaustijl huisdier";
            walk = new PetWalk(pet);
            Content = view = new PetView(pet, walk);
            timer.Tick += (s, e) => { walk.Step(timer.Interval.TotalSeconds, bar.Width / scale); view.InvalidateVisual(); Move(); };
            Closed += (s, e) => timer.Stop();
            Show();
        }

        public void Place(IntPtr taskbar)
        {
            if (Covered(taskbar, out bar)) { if (IsVisible) Hide(); timer.Stop(); return; }
            if (!IsVisible) Show();
            scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
            Move();
            timer.IsEnabled = !LiveWallpaper.Locked && !Native.AnyFullScreen();
        }

        void Move()
        {
            var wanted = TimeSpan.FromSeconds(walk.Interval);
            if (timer.Interval != wanted) timer.Interval = wanted;
            int w = (int)Math.Ceiling(PetView.PetWidth * scale), h = (int)Math.Ceiling(PetView.PetHeight * scale);
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, bar.Left + (int)(walk.X * scale), bar.Top - h + 1, w, h, Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
        }
    }
}
