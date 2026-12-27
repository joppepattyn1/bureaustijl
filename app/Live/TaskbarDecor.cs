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
        static readonly DispatcherTimer Timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        static Decor current;
        static bool searching;

        static TaskbarDecor() { Timer.Tick += (s, e) => Follow(); }

        public static void Apply()
        {
            var wanted = Settings.Current.Look.Bar.Decor;
            if (wanted != current) CloseAll();
            current = wanted;
            if (wanted == Decor.None) { Timer.Stop(); return; }
            Follow();
            Timer.Start();
        }

        public static void CloseAll()
        {
            foreach (var w in Windows.Values) w.Close();
            Windows.Clear();
            current = Decor.None;
        }

        static void Follow()
        {
            var bars = Native.Taskbars();
            foreach (var gone in new List<IntPtr>(Windows.Keys))
                if (!bars.Contains(gone)) { Windows[gone].Close(); Windows.Remove(gone); }
            foreach (var bar in bars)
            {
                if (!Windows.TryGetValue(bar, out var w)) { Windows[bar] = w = new DecorWindow(current); }
                w.Place(bar);
            }
            if (current == Decor.Christmas && !searching) FindStartButtons(bars);
        }

        // De plaats van de startknop vragen we op via de toegankelijkheidsinterface; dat kan even duren, dus buiten de UI-thread.
        static async void FindStartButtons(List<IntPtr> bars)
        {
            searching = true;
            try
            {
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
                }
                await Task.Delay(2500);
            }
            catch (Exception x) { App.Log(x); await Task.Delay(60000); } // zonder startknop gewoon geen kerstmuts
            finally { searching = false; }
        }
    }

    sealed class DecorWindow : Window
    {
        const double Above = 12; // ruimte boven de taakbalk, in schermpunten
        readonly DecorView view;
        public Rect StartButton;
        IntPtr handle;

        public DecorWindow(Decor decor)
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; IsHitTestVisible = false;
            Title = "Bureaustijl versiering"; Left = -32000; Top = -32000; Width = 10; Height = 10;
            Content = view = new DecorView(decor);
            SourceInitialized += (s, e) =>
            {
                handle = new WindowInteropHelper(this).Handle;
                long ex = (long)Native.GetWindowLongPtr(handle, Native.GWL_EXSTYLE);
                Native.SetWindowLongPtr(handle, Native.GWL_EXSTYLE, (IntPtr)(ex | Native.WS_EX_TRANSPARENT | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW));
            };
            Closed += (s, e) => view.Running = false;
            Show();
        }

        public void Place(IntPtr bar)
        {
            Native.GetWindowRect(bar, out var r);
            var monitor = Native.MonitorFromWindow(bar, 2);
            var info = new MONITORINFOEX { Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MONITORINFOEX)) };
            Native.GetMonitorInfo(monitor, ref info);
            // Verborgen taakbalk (automatisch verbergen) of een spel of video op volledig scherm: niets tonen.
            bool hidden = !Native.IsWindowVisible(bar) || r.Top >= info.Monitor.Bottom - 6 || r.Bottom <= info.Monitor.Top + 6 || r.Width < r.Height
                          || Native.IsCovered(monitor, info.Monitor, true);
            if (hidden) { if (IsVisible) Hide(); view.Running = false; return; }
            if (!IsVisible) Show();
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
            int above = (int)(Above * scale);
            view.Hat = StartButton.IsEmpty || StartButton.Width <= 0 ? Rect.Empty
                : new Rect((StartButton.X - r.Left) / scale, (StartButton.Y - r.Top) / scale + Above, StartButton.Width / scale, StartButton.Height / scale);
            Native.SetWindowPos(handle, Native.HWND_TOPMOST, r.Left, r.Top - above, r.Width, r.Height + above, Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
            view.Running = true;
        }
    }

    /// <summary>Tekent de lampjes, sneeuw en andere versiering. Ook gebruikt voor het voorbeeld in het programma.</summary>
    sealed class DecorView : FrameworkElement
    {
        const double Edge = 12;
        struct Flake { public double X, Y, R, Speed, Phase; }
        readonly Decor decor;
        readonly DrawingVisual moving = new DrawingVisual(), still = new DrawingVisual();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(50) };
        readonly Random rnd = new Random(3);
        readonly List<Flake> flakes = new List<Flake>();
        Size size; double t; Rect hat = Rect.Empty;

        static readonly uint[] Bulbs = { 0xFFFF4B3E, 0xFFFFC83D, 0xFF45D483, 0xFF4DB8FF };
        static readonly uint[] Spooky = { 0xFFFF8A1F, 0xFFA766FF, 0xFF8BE04E };
        static readonly uint[] Gold = { 0xFFFFD66B, 0xFFFFF1C2, 0xFFFFB347 };

        public DecorView(Decor decor)
        {
            this.decor = decor;
            AddVisualChild(still); AddVisualChild(moving);
            timer.Tick += (s, e) => { t += 0.05; Animate(0.05); };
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
                Still(); Animate(0);
            }
            return final;
        }

        static Brush Solid(uint c) { var b = new SolidColorBrush(Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c)); b.Freeze(); return b; }
        static readonly Brush Snow = Solid(0xFFF6FAFF), SnowShade = Solid(0xFFC9D8EC), FlakeBrush = Solid(0xCCFFFFFF);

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
                if (decor == Decor.Christmas || decor == Decor.Halloween || decor == Decor.NewYear)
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
                for (int i = 0; i < flakes.Count; i++)
                {
                    var f = flakes[i];
                    f.Y += f.Speed * dt; f.X += Math.Sin(t + f.Phase) * 4 * dt;
                    if (f.Y > size.Height + 3) { f.Y = Edge; f.X = rnd.NextDouble() * size.Width; }
                    flakes[i] = f;
                    if (f.Y < Edge) continue;
                    var brush = decor == Decor.NewYear ? Solid(Gold[i % Gold.Length]) : FlakeBrush;
                    if (decor == Decor.NewYear) dc.DrawRectangle(brush, null, new Rect(f.X, f.Y, f.R * 2, f.R * (0.6 + Math.Abs(Math.Sin(t * 4 + f.Phase)) * 1.6)));
                    else dc.DrawEllipse(brush, null, new Point(f.X, f.Y), f.R, f.R);
                }
                var colors = decor == Decor.Christmas ? Bulbs : decor == Decor.Halloween ? Spooky : decor == Decor.NewYear ? Gold : null;
                if (colors == null) return;
                int n = 0;
                for (double x = 15; x < size.Width; x += 30, n++)
                {
                    uint c = colors[n % colors.Length];
                    double on = 0.5 + 0.5 * Math.Sin(t * 2.4 + n * 1.7), y = Sag(x) + 4;
                    dc.DrawEllipse(Solid((uint)(25 + on * 75) << 24 | c & 0xFFFFFF), null, new Point(x, y), 7, 7);
                    dc.DrawEllipse(Solid((uint)(130 + on * 125) << 24 | c & 0xFFFFFF), null, new Point(x, y), 2.7, 3.5);
                    dc.DrawEllipse(Solid(0xBBFFFFFF), null, new Point(x - 0.8, y - 1.1), 0.8, 1);
                }
            }
        }
    }
}
