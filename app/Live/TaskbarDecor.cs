using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Bureaustijl.Live
{
    /// <summary>Versiering op de taakbalk: een doorklikbaar venster dat er precies overheen ligt.</summary>
    static class TaskbarDecor
    {
        static readonly Dictionary<IntPtr, DecorWindow> Windows = new Dictionary<IntPtr, DecorWindow>();
        static readonly DispatcherTimer Timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        static Decor current;
        static Pet pet;
        static PetWindow petWindow;
        static bool searching;
        static DateTime lastSearch;
        static bool lastFound;
        static string lastPlace;

        static TaskbarDecor() { Timer.Tick += (s, e) => Follow(); }

        public static void Apply()
        {
            var wanted = Settings.Current.Look.Bar.Decor;
            var animal = Settings.Current.Look.Bar.Pet;
            if (wanted != current || animal != pet) CloseAll();
            current = wanted;
            pet = animal;
            if (wanted == Decor.None && animal == Pet.None) { Timer.Stop(); return; }
            Follow();
            Timer.Start();
        }

        public static void CloseAll()
        {
            foreach (var w in Windows.Values) w.Close();
            Windows.Clear();
            petWindow?.Close();
            petWindow = null;
            lastPlace = null;
            current = Decor.None;
            pet = Pet.None;
        }

        static void Follow()
        {
            var bars = Native.Taskbars();
            if (pet != Pet.None && bars.Count > 0) (petWindow = petWindow ?? new PetWindow(pet)).Place(bars[0]); // de eerste is die van het hoofdscherm
            if (current == Decor.None) return;
            foreach (var gone in new List<IntPtr>(Windows.Keys))
                if (!bars.Contains(gone)) { Windows[gone].Close(); Windows.Remove(gone); }
            foreach (var bar in bars)
            {
                if (!Windows.TryGetValue(bar, out var w)) { Windows[bar] = w = new DecorWindow(current); }
                w.Place(bar);
            }
            if (current != Decor.Christmas || searching) return;
            // Het zoeken belast Verkenner, dus alleen als de taakbalk veranderd is en verder af en toe.
            var place = string.Join("|", bars.ConvertAll(b => { Native.GetWindowRect(b, out var r); return b + ":" + r.Left + "," + r.Top + "," + r.Right; }))
                + Services.RegistryTweaks.Get(Services.RegistryTweaks.Advanced, "TaskbarAl", 1) + Settings.Current.Look.Bar.Align;
            var wait = TimeSpan.FromSeconds(place != lastPlace ? 0 : lastFound ? 20 : 5);
            if (DateTime.UtcNow - lastSearch < wait) return;
            lastPlace = place;
            FindStartButtons(bars);
        }

        // De plaats van de startknop vragen we op via de toegankelijkheidsinterface; dat kan even duren, dus buiten de UI-thread.
        static async void FindStartButtons(List<IntPtr> bars)
        {
            searching = true;
            try
            {
                await Task.Delay(700); // de iconen schuiven eerst nog op hun plaats
                lastFound = true;
                foreach (var bar in bars)
                {
                    var rect = await Task.Run(() =>
                    {
                        try
                        {
                            var button = AutomationElement.FromHandle(bar)?.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "StartButton"));
                            return button?.Current.BoundingRectangle ?? Rect.Empty;
                        }
                        catch (Exception) { return Rect.Empty; }
                    });
                    if (Windows.TryGetValue(bar, out var w)) w.StartButton = rect;
                    if (rect.IsEmpty) lastFound = false;
                }
            }
            catch (Exception x) { App.Log(x); await Task.Delay(60000); } // zonder startknop gewoon geen kerstmuts
            finally { searching = false; lastSearch = DateTime.UtcNow; }
        }
    }

    /// <summary>Doorzichtig venster boven op de taakbalk waar je gewoon doorheen klikt.</summary>
    abstract class OverlayWindow : Window
    {
        protected IntPtr Handle { get; private set; }

        protected OverlayWindow()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; IsHitTestVisible = false;
            Left = -32000; Top = -32000; Width = 10; Height = 10;
            SourceInitialized += (s, e) =>
            {
                Handle = new WindowInteropHelper(this).Handle;
                long ex = (long)Native.GetWindowLongPtr(Handle, Native.GWL_EXSTYLE);
                Native.SetWindowLongPtr(Handle, Native.GWL_EXSTYLE, (IntPtr)(ex | Native.WS_EX_TRANSPARENT | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW));
            };
        }

        /// <summary>Verborgen taakbalk (automatisch verbergen) of een spel of video op volledig scherm: dan tonen we niets.</summary>
        protected static bool Covered(IntPtr bar, out RECT r)
        {
            Native.GetWindowRect(bar, out r);
            var monitor = Native.MonitorFromWindow(bar, 2);
            var info = new MONITORINFOEX { Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MONITORINFOEX)) };
            Native.GetMonitorInfo(monitor, ref info);
            return !Native.IsWindowVisible(bar) || r.Top >= info.Monitor.Bottom - 6 || r.Bottom <= info.Monitor.Top + 6 || r.Width < r.Height
                || Native.IsFullScreen(monitor, info.Monitor);
        }
    }

    sealed class DecorWindow : OverlayWindow
    {
        const double Above = 12; // ruimte boven de taakbalk, in schermpunten
        readonly DecorView view;
        public Rect StartButton;

        public DecorWindow(Decor decor)
        {
            Title = "Bureaustijl versiering";
            Content = view = new DecorView(decor);
            Closed += (s, e) => view.Running = false;
            Show();
        }

        public void Place(IntPtr bar)
        {
            if (Covered(bar, out var r)) { if (IsVisible) Hide(); view.Running = false; return; }
            if (!IsVisible) Show();
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
            int above = (int)(Above * scale);
            view.Hat = StartButton.IsEmpty || StartButton.Width <= 0 ? Rect.Empty
                : new Rect((StartButton.X - r.Left) / scale, (StartButton.Y - r.Top) / scale + Above, StartButton.Width / scale, StartButton.Height / scale);
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, r.Left, r.Top - above, r.Width, r.Height + above, Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
            view.Running = !LiveWallpaper.Locked && !Native.AnyFullScreen();
        }
    }

    /// <summary>Tekent de lampjes, sneeuw en andere versiering. Ook gebruikt voor het voorbeeld in het programma.</summary>
    sealed class DecorView : FrameworkElement
    {
        const double Edge = 12;
        struct Flake { public double X, Y, R, Speed, Phase; }
        readonly Decor decor;
        readonly DrawingVisual moving = new DrawingVisual(), still = new DrawingVisual();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(100) };
        readonly Random rnd = new Random(3);
        readonly List<Flake> flakes = new List<Flake>();
        Size size; double t; Rect hat = Rect.Empty;
        readonly Sprite[][] shapes; // vormpjes die vallen of opstijgen, in een aantal draaistanden

        static readonly uint[] Bulbs = { 0xFFFF4B3E, 0xFFFFC83D, 0xFF45D483, 0xFF4DB8FF };
        static readonly uint[] Spooky = { 0xFFFF8A1F, 0xFFA766FF, 0xFF8BE04E };
        static readonly uint[] Love = { 0xFFFF5C86, 0xFFFFB0C6, 0xFFE8336B };
        static readonly uint[] Confetti = { 0xFFE5484D, 0xFFF2B134, 0xFF3FAE6A, 0xFF2F7FE0, 0xFF9A5BE0, 0xFFF0709F };
        static readonly uint[] Gold = { 0xFFFFD66B, 0xFFFFF1C2, 0xFFFFB347 };

        public DecorView(Decor decor)
        {
            this.decor = decor;
            shapes = Shapes(decor);
            AddVisualChild(still); AddVisualChild(moving);
            timer.Tick += (s, e) => { t += 0.1; Animate(0.1); };
            Unloaded += (s, e) => Running = false;
            ClipToBounds = true;
        }

        protected override int VisualChildrenCount => 2;
        protected override Visual GetVisualChild(int i) => i == 0 ? still : moving;
        public bool Running { get => timer.IsEnabled; set { if (timer.IsEnabled != value) timer.IsEnabled = value; } }
        public Rect Hat { get => hat; set { if (hat == value) return; hat = value; Still(); } }

        protected override Size ArrangeOverride(Size final)
        {
            if (final != size && final.Width > 1)
            {
                size = final;
                flakes.Clear();
                if (decor == Decor.Christmas || decor == Decor.Winter || decor == Decor.NewYear)
                    for (int i = 0; i < final.Width / (decor == Decor.Winter ? 22 : 45); i++)
                        flakes.Add(new Flake { X = rnd.NextDouble() * final.Width, Y = rnd.NextDouble() * final.Height, R = 0.8 + rnd.NextDouble() * 1.5, Speed = 7 + rnd.NextDouble() * 13, Phase = rnd.NextDouble() * 6 });
                if (shapes != null)
                    for (int i = 0; i < final.Width / (decor == Decor.Rain ? 14 : 46); i++) flakes.Add(NewShape(final));
                if (decor == Decor.Twinkle)
                    for (int i = 0; i < final.Width / 24; i++)
                        flakes.Add(new Flake { X = rnd.NextDouble() * final.Width, Y = Edge + 3 + rnd.NextDouble() * Math.Max(1, final.Height - Edge - 6), R = 2.5 + Math.Pow(rnd.NextDouble(), 3) * 6, Speed = 0.5 + rnd.NextDouble() * 1.4, Phase = rnd.NextDouble() * 6 });
                Still(); Animate(0);
            }
            return final;
        }

        Flake NewShape(Size area)
        {
            var f = new Flake { X = rnd.NextDouble() * area.Width, Y = rnd.NextDouble() * area.Height, Phase = rnd.NextDouble() * 6, R = 3.2 + rnd.NextDouble() * 2.6, Speed = 7 + rnd.NextDouble() * 11 };
            if (decor == Decor.Rain) { f.R = 5 + rnd.NextDouble() * 4; f.Speed = 130 + rnd.NextDouble() * 80; }
            if (decor == Decor.Bubbles) f.R = 1.6 + rnd.NextDouble() * 3;
            return f;
        }

        static Sprite[][] Shapes(Decor decor)
        {
            switch (decor)
            {
                case Decor.Blossom: return new[] { Sprite.Turning(Sprite.Petal, 0xFFFFC2D6, 12, 24), Sprite.Turning(Sprite.Petal, 0xFFF79DBD, 12, 24) };
                case Decor.Leaves: return new[] { Sprite.Turning(Sprite.Leaf, 0xFFE8842E, 12, 24), Sprite.Turning(Sprite.Leaf, 0xFFC9452B, 12, 24), Sprite.Turning(Sprite.Leaf, 0xFFF4BE4F, 12, 24) };
                case Decor.Hearts: return new[] { new[] { HeartSprite(0xFFFF6E93) }, new[] { HeartSprite(0xFFFFB3C4) } };
                case Decor.Party: return Array.ConvertAll(Confetti, c => Sprite.Turning("M-0.8,-0.4 L0.8,-0.4 L0.8,0.4 L-0.8,0.4 Z", c, 12, 16));
                case Decor.Bubbles: return new[] { new[] { new Sprite(24, 24, dc => { dc.DrawEllipse(Solid(0x40FFFFFF), new Pen(Solid(0xDDF2FFFF), 2), new Point(12, 12), 10, 10); dc.DrawEllipse(Solid(0xFFFFFFFF), null, new Point(9, 8), 2.2, 2.2); }, 4) } };
                case Decor.Rain: return new[] { new[] { new Sprite(3, 32, dc => dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromArgb(0, 207, 230, 255), Color.FromArgb(230, 207, 230, 255), 90), null, new Rect(0.5, 0, 2, 32), 1, 1), 4) } };
                default: return null;
            }
        }

        static Sprite HeartSprite(uint c) => Sprite.Turning(Sprite.Heart, c, 1, 32)[0];
        static readonly Dictionary<uint, Sprite> HeartLamps = new Dictionary<uint, Sprite>();
        static readonly Sprite Sparkle = new Sprite(32, 32, dc =>
        {
            dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(120, 190, 210, 255), Color.FromArgb(0, 190, 210, 255)), null, new Point(16, 16), 13, 13);
            dc.DrawGeometry(Brushes.White, null, Geometry.Parse("M16,0 Q17.2,14.8 32,16 Q17.2,17.2 16,32 Q14.8,17.2 0,16 Q14.8,14.8 16,0 Z"));
        });
        static readonly Sprite Beam = new Sprite(256, 16, dc =>
        {
            LinearGradientBrush Fade(byte a) => Across(Color.FromArgb(0, 255, 255, 255), Color.FromArgb(a, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
            dc.DrawRoundedRectangle(Fade(60), null, new Rect(0, 1, 256, 14), 7, 7);
            dc.DrawRoundedRectangle(Fade(110), null, new Rect(0, 4, 256, 8), 4, 4);
            dc.DrawRectangle(Fade(255), null, new Rect(0, 6.5, 256, 3));
        });

        static LinearGradientBrush Across(Color a, Color b, Color c) => new LinearGradientBrush
        {
            StartPoint = new Point(0, 0), EndPoint = new Point(1, 0), GradientStops = { new GradientStop(a, 0), new GradientStop(b, 0.5), new GradientStop(c, 1) }
        };

        static Brush Solid(uint c) { var b = new SolidColorBrush(Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c)); b.Freeze(); return b; }
        static readonly Dictionary<uint, Sprite> Lamps = new Dictionary<uint, Sprite>();
        static readonly Sprite FlakeSprite = Sprite.Dot(0xCCFFFFFF);
        static readonly Brush[] GoldBrushes = Array.ConvertAll(Gold, Solid);
        static Sprite Lamp(uint c)
        {
            if (!Lamps.TryGetValue(c, out var lamp)) Lamps[c] = lamp = Sprite.Glow(c & 0xFFFFFF | 0x90000000, c, 0.4);
            return lamp;
        }
        static readonly Brush Snow = Solid(0xFFF6FAFF), SnowShade = Solid(0xFFC9D8EC);

        // Kabel tussen twee ophangpunten: hangt een beetje door.
        static double Sag(double x) { double f = x % 120 / 120 * 2 - 1; return Edge + 1 + 5 * (1 - f * f); }

        void Still()
        {
            using (var dc = still.RenderOpen())
            {
                if (size.Width <= 1) return;
                if (decor == Decor.Christmas || decor == Decor.Winter)
                {
                    DrawSnow(dc, SnowShade, 1.5);
                    DrawSnow(dc, Snow, 0);
                }
                if (decor == Decor.Blossom) DrawTwig(dc);
                if (decor == Decor.Leaves) DrawPile(dc);
                if (decor == Decor.Bubbles) DrawWaves(dc);
                if (decor == Decor.Party) DrawFlags(dc);
                if (decor == Decor.Neon)
                    foreach (var (h, a) in new[] { (12.0, (byte)36), (7.0, (byte)70), (2.4, (byte)255) })
                        dc.DrawRectangle(Across(Color.FromArgb(a, 255, 62, 150), Color.FromArgb(a, 150, 90, 255), Color.FromArgb(a, 60, 225, 255)), null, new Rect(0, Edge - h / 2, size.Width, h));
                if (decor == Decor.Christmas || decor == Decor.Halloween || decor == Decor.NewYear || decor == Decor.Hearts)
                {
                    var g = new StreamGeometry();
                    using (var c = g.Open())
                    {
                        c.BeginFigure(new Point(0, Sag(0)), false, false);
                        for (double x = 6; x <= size.Width; x += 6) c.LineTo(new Point(x, Sag(x)), true, true);
                    }
                    dc.DrawGeometry(null, new Pen(Solid(decor == Decor.Christmas ? 0xFF1E4A34 : 0xFF2A2230), 1.4), g);
                }
                if (decor == Decor.Christmas && !hat.IsEmpty) DrawHat(dc);
            }
        }

        void DrawSnow(DrawingContext dc, Brush brush, double drop)
        {
            var r = new Random(11);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(0, Edge + 2 + drop), true, true);
                double h = 4;
                for (double x = 0; x < size.Width; x += 26)
                {
                    double next = 2.5 + r.NextDouble() * 6;
                    c.QuadraticBezierTo(new Point(x + 13, Edge - Math.Max(h, next) - 1 + drop), new Point(x + 26, Edge - next * 0.6 + drop), false, true);
                    h = next;
                }
                c.LineTo(new Point(size.Width, Edge + 2 + drop), false, false);
                for (double x = size.Width; x > 0; x -= 18)
                    c.QuadraticBezierTo(new Point(x - 9, Edge + 2 + r.NextDouble() * 5 + drop), new Point(x - 18, Edge + 2 + drop), false, true);
            }
            dc.DrawGeometry(brush, null, g);
        }

        // Bloesemtak langs de bovenrand.
        void DrawTwig(DrawingContext dc)
        {
            var r = new Random(5);
            double Y(double x) => Edge + Math.Sin(x / 47) * 2 + Math.Sin(x / 19) * 0.8;
            var g = new StreamGeometry();
            using (var c = g.Open()) { c.BeginFigure(new Point(0, Y(0)), false, false); for (double x = 6; x <= size.Width; x += 6) c.LineTo(new Point(x, Y(x)), true, true); }
            dc.DrawGeometry(null, new Pen(Solid(0xFF6B4544), 2.2), g);
            Brush[] pinks = { Solid(0xFFFFC9DA), Solid(0xFFF9A8C4), Solid(0xFFFFE4EC) };
            Brush heart = Solid(0xFFF2C14E), green = Solid(0xFF8CC27A);
            for (double x = 6; x < size.Width; x += 9 + r.NextDouble() * 22)
            {
                double y = Y(x) + r.NextDouble() * 7 - 4, s = 1.7 + r.NextDouble() * 1.3;
                if (r.Next(4) == 0) { dc.DrawEllipse(green, null, new Point(x, y), 3.4, 1.6); continue; }
                var brush = pinks[r.Next(3)];
                for (int i = 0; i < 5; i++) { double a = i * 1.2566 + x; dc.DrawEllipse(brush, null, new Point(x + Math.Cos(a) * s, y + Math.Sin(a) * s), s, s); }
                dc.DrawEllipse(heart, null, new Point(x, y), s * 0.5, s * 0.5);
            }
        }

        // Blaadjes die op de taakbalk zijn blijven liggen.
        void DrawPile(DrawingContext dc)
        {
            var r = new Random(9);
            var leaf = Geometry.Parse(Sprite.Leaf);
            Brush[] colors = { Solid(0xFFB5452A), Solid(0xFFE8842E), Solid(0xFFF4BE4F), Solid(0xFF8F3A26) };
            for (double x = 0; x < size.Width; x += 3.5)
            {
                double high = 2 + 4 * Math.Pow(Math.Sin(x / 83) * Math.Sin(x / 37 + 1), 2), s = 3 + r.NextDouble() * 2.4;
                var m = new Matrix(s, 0, 0, s, 0, 0); m.Rotate(r.NextDouble() * 360); m.Translate(x, Edge - r.NextDouble() * high);
                dc.PushTransform(new MatrixTransform(m));
                dc.DrawGeometry(colors[r.Next(4)], null, leaf);
                dc.Pop();
            }
        }

        void DrawWaves(DrawingContext dc)
        {
            foreach (var (color, length, shift, high) in new[] { (0x9938B6D8u, 46.0, 0.0, 4.0), (0xCC7FE3F2u, 34.0, 11.0, 2.5) })
            {
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(-shift, Edge), true, true);
                    for (double x = -shift; x < size.Width; x += length) c.QuadraticBezierTo(new Point(x + length * 0.55, Edge - high * 2.4), new Point(x + length, Edge), false, true);
                    c.LineTo(new Point(size.Width + length, Edge + 3), false, false); c.LineTo(new Point(-shift, Edge + 3), false, false);
                }
                dc.DrawGeometry(Solid(color), null, g);
            }
        }

        void DrawFlags(DrawingContext dc)
        {
            var line = new Pen(Solid(0xFFF5F2EA), 1.3);
            int n = 0;
            for (double x = 0; x < size.Width; x += 20, n++)
            {
                dc.DrawLine(line, new Point(x, Sag(x)), new Point(x + 20, Sag(x + 19.99)));
                var g = new StreamGeometry();
                using (var c = g.Open()) { c.BeginFigure(new Point(x + 3, Sag(x + 3)), true, true); c.LineTo(new Point(x + 17, Sag(x + 17)), false, false); c.LineTo(new Point(x + 10, Sag(x + 10) + 12), false, false); }
                dc.DrawGeometry(Solid(Confetti[n % Confetti.Length]), null, g);
            }
        }

        void DrawHat(DrawingContext dc)
        {
            // Schuin op de linkerbovenhoek van het Windows-logo.
            double icon = Math.Min(hat.Height, 48) * 0.5, x = hat.X + hat.Width / 2 - icon * 0.52, y = hat.Y + hat.Height / 2 - icon * 0.42;
            dc.PushTransform(new MatrixTransform(Matrix.Multiply(new RotateTransform(-24).Value, new Matrix(1, 0, 0, 1, x, y))));
            dc.DrawGeometry(Solid(0xFFD7263D), null, Geometry.Parse("M-7,0 C-6,-8 0,-13 9,-10 C5,-8 6,-4 7,0 Z"));
            dc.DrawRoundedRectangle(Snow, null, new Rect(-8.5, -2, 17, 4.5), 2.2, 2.2);
            dc.DrawEllipse(Snow, null, new Point(9.5, -9), 2.6, 2.6);
            dc.Pop();
        }

        void Animate(double dt)
        {
            if (size.Width <= 1) return;
            using (var dc = moving.RenderOpen())
            {
                if (decor == Decor.Neon)
                {
                    double wide = 260, way = size.Width + wide;
                    Beam.Draw(dc, 1, new Rect(t * 150 % way - wide, Edge - 8, wide, 16));
                    Beam.Draw(dc, 0.7, new Rect(way - t * 95 % way - wide, Edge - 8, wide, 16));
                    return;
                }
                if (decor == Decor.Twinkle)
                {
                    foreach (var f in flakes) { double on = Math.Sin(t * f.Speed + f.Phase); if (on > 0) Sparkle.Draw(dc, on, f.X, f.Y, f.R, f.R); }
                    return;
                }
                if (shapes != null) Shower(dc, dt);
                else for (int i = 0; i < flakes.Count; i++)
                {
                    var f = flakes[i];
                    f.Y += f.Speed * dt; f.X += Math.Sin(t + f.Phase) * 4 * dt;
                    if (f.Y > size.Height + 3) { f.Y = Edge; f.X = rnd.NextDouble() * size.Width; }
                    flakes[i] = f;
                    if (f.Y < Edge) continue;
                    if (decor == Decor.NewYear) dc.DrawRectangle(GoldBrushes[i % Gold.Length], null, new Rect(f.X, f.Y, f.R * 2, f.R * (0.6 + Math.Abs(Math.Sin(t * 4 + f.Phase)) * 1.6)));
                    else FlakeSprite.Draw(dc, 1, f.X, f.Y, f.R, f.R);
                }
                var colors = decor == Decor.Christmas ? Bulbs : decor == Decor.Halloween ? Spooky : decor == Decor.NewYear ? Gold : decor == Decor.Hearts ? Love : null;
                if (colors == null) return;
                int n = 0;
                for (double x = 15; x < size.Width; x += 30, n++)
                {
                    uint c = colors[n % colors.Length];
                    double on = 0.5 + 0.5 * Math.Sin(t * 2.4 + n * 1.7), y = Sag(x) + 4;
                    if (decor == Decor.Hearts)
                    {
                        if (!HeartLamps.TryGetValue(c, out var heart)) HeartLamps[c] = heart = HeartSprite(c);
                        Lamp(c).Draw(dc, on * 0.5, x, y + 1, 8, 8);
                        heart.Draw(dc, 0.6 + on * 0.4, x, y + 1, 5, 5);
                    }
                    else Lamp(c).Draw(dc, 0.45 + on * 0.55, x, y, 7, 8);
                }
            }
        }

        void Shower(DrawingContext dc, double dt)
        {
            bool up = decor == Decor.Hearts || decor == Decor.Bubbles, rain = decor == Decor.Rain;
            for (int i = 0; i < flakes.Count; i++)
            {
                var f = flakes[i];
                f.Y += (up ? -f.Speed : f.Speed) * dt;
                if (!rain) f.X += Math.Sin(t + f.Phase) * 5 * dt;
                if (!up && f.Y > size.Height + 6) { f.Y = Edge; f.X = rnd.NextDouble() * size.Width; }
                if (up && f.Y < Edge + 2) { f.Y = size.Height + 6; f.X = rnd.NextDouble() * size.Width; }
                flakes[i] = f;
                if (f.Y < Edge + (rain ? f.R : 0)) continue;
                var set = shapes[i % shapes.Length];
                // Bij het opduiken en verdwijnen zacht in- en uitvloeien.
                double power = up ? Math.Min(1, Math.Min((f.Y - Edge) / 9, (size.Height + 6 - f.Y) / 8)) : Math.Min(1, 0.35 + (f.Y - Edge) / 12);
                set[(int)(t * 2.4 + f.Phase * 2) % set.Length].Draw(dc, power, f.X, f.Y, rain ? 0.7 : f.R, f.R);
            }
        }
    }
}
