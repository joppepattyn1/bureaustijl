using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Bureaustijl.Live
{
    /// <summary>
    /// Klein vooraf getekend plaatje in een aantal sterktes. De videokaart hoeft het alleen nog te plakken; vormen en
    /// doorzichtige lagen per beeld opnieuw berekenen kost veel meer processortijd.
    /// </summary>
    sealed class Sprite
    {
        readonly ImageSource[] levels;

        public Sprite(int width, int height, Action<DrawingContext> draw, int steps = 16)
        {
            levels = new ImageSource[steps + 1];
            for (int i = 1; i <= steps; i++)
            {
                var visual = new DrawingVisual { Opacity = i / (double)steps };
                using (var dc = visual.RenderOpen()) draw(dc);
                var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(visual);
                bitmap.Freeze();
                levels[i] = bitmap;
            }
        }

        static Color C(uint argb) => Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

        /// <summary>Effen rond stipje.</summary>
        public static Sprite Dot(uint color) => new Sprite(12, 12, dc => dc.DrawEllipse(new SolidColorBrush(C(color)), null, new Point(6, 6), 5.6, 5.6));

        /// <summary>Zacht uitlopende gloed, eventueel met een felle kern.</summary>
        public static Sprite Glow(uint color, uint core = 0, double coreSize = 0) => new Sprite(64, 64, dc =>
        {
            dc.DrawEllipse(new RadialGradientBrush(C(color), C(color & 0xFFFFFF)), null, new Point(32, 32), 32, 32);
            if (coreSize > 0) dc.DrawEllipse(new SolidColorBrush(C(core)), null, new Point(32, 32), 32 * coreSize, 32 * coreSize);
        });

        public static Sprite Strip(Brush brush) => new Sprite(1, 256, dc => dc.DrawRectangle(brush, null, new Rect(0, 0, 1, 256)), 96);

        public void Draw(DrawingContext dc, double power, Rect at)
        {
            int level = (int)Math.Round(Math.Max(0, Math.Min(1, power)) * (levels.Length - 1));
            if (level > 0) dc.DrawImage(levels[level], at);
        }

        public void Draw(DrawingContext dc, double power, double x, double y, double rx, double ry) => Draw(dc, power, new Rect(x - rx, y - ry, rx * 2, ry * 2));
    }

    /// <summary>Hoe vaak alles getekend wordt.</summary>
    static class Pace
    {
        /// <summary>Op batterij gaat het tempo omlaag.</summary>
        public static bool OnBattery;
        public static int Fps
        {
            get { int fps = Settings.Current.Fps; return fps < 5 ? 24 : OnBattery ? Math.Min(fps, 12) : fps; }
        }
    }
}
