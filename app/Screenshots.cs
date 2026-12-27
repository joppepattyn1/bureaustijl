using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Bureaustijl.Live;

namespace Bureaustijl
{
    /// <summary>Voor het testen: slaat alle pagina's en scenes als afbeelding op, zonder iets aan Windows te veranderen.</summary>
    static class Screenshots
    {
        public static void Save(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (var (id, _) in Scene.All) Write(SceneView.Thumbnail(id, 1280, 720), Path.Combine(folder, "scene-" + id + ".png"));
            Settings.Current.Look.Bar = Theme.All[0].Bar.Clone();
            Settings.Current.Look.Bar.Align = BarAlign.Right;
            Settings.Current.Theme = "kerst";
            var window = new MainWindow { WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0 };
            window.Show();
            for (int i = 0; i < 4; i++)
            {
                window.OpenPage(i);
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var root = (FrameworkElement)window.Content;
                var page = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                var v = new DrawingVisual();
                using (var dc = v.RenderOpen())
                {
                    var area = new Rect(0, 0, root.ActualWidth, root.ActualHeight);
                    dc.DrawRectangle(window.Background, null, area);
                    dc.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None }, null, area);
                }
                page.Render(v);
                Write(page, Path.Combine(folder, "pagina-" + i + ".png"));
            }
            window.Close();
        }

        static void Write(BitmapSource image, string path)
        {
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using (var f = File.Create(path)) png.Save(f);
        }
    }
}
