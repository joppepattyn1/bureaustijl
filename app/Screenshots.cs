using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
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
            foreach (Decor decor in Enum.GetValues(typeof(Decor))) if (decor != Decor.None) Write(Strip(decor), Path.Combine(folder, "versiering-" + decor + ".png"));
            foreach (var (id, _) in StillArt.All) File.Copy(Services.StillWallpaper.Make(id, 1366, 768), Path.Combine(folder, "vast-" + id + ".png"), true);
            Write(Pets(), Path.Combine(folder, "huisdieren.png"));
            Settings.Current.Look.Bar = Theme.All[0].Bar.Clone();
            Settings.Current.Look.Bar.Align = BarAlign.Right;
            Settings.Current.Look.Bar.Pet = Pet.Cat;
            Settings.Current.Theme = "kerst";
            Settings.Current.Explorer.Tint = true;
            Settings.Current.Folders[@"C:\Users\voorbeeld\Documenten\Foto's"] = new FolderBackup { Color = 0xFFF0709F };
            var window = new MainWindow { WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0 };
            window.Show();
            double tall = double.TryParse(Environment.GetEnvironmentVariable("HOOG"), out double h) ? h : 820;
            window.Height = tall;
            for (int i = 0; i < 5; i++)
            {
                window.OpenPage(i);
                if (i == 2) { var wait = new DispatcherFrame(); var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) }; timer.Tick += (s, e) => { timer.Stop(); wait.Continue = false; }; timer.Start(); Dispatcher.PushFrame(wait); }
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

        static readonly Brush Desk = new SolidColorBrush(Color.FromRgb(0x5A, 0x74, 0x92)), Bar = new SolidColorBrush(Color.FromRgb(0x20, 0x26, 0x30));

        static BitmapSource Strip(Decor decor)
        {
            var view = new DecorView(decor);
            view.Measure(new Size(600, 60)); view.Arrange(new Rect(0, 0, 600, 60));
            return Render(600, 60, 2, dc => { dc.DrawRectangle(Desk, null, new Rect(0, 0, 600, 60)); dc.DrawRectangle(Bar, null, new Rect(0, 12, 600, 48)); }, view);
        }

        static BitmapSource Pets()
        {
            var panel = new StackPanel();
            for (int row = 0; row < 3; row++)
            {
                var line = new StackPanel { Orientation = Orientation.Horizontal };
                foreach (var kind in new[] { Pet.Cat, Pet.Dog, Pet.Duck, Pet.Penguin, Pet.Ghost })
                    line.Children.Add(new PetView(kind, new PetWalk(kind) { Frame = row, Sitting = row == 2, ToLeft = row == 1 }) { Margin = new Thickness(6) });
                panel.Children.Add(line);
            }
            panel.Measure(new Size(260, 126)); panel.Arrange(new Rect(0, 0, 260, 126));
            return Render(260, 126, 4, dc => dc.DrawRectangle(Desk, null, new Rect(0, 0, 260, 126)), panel);
        }

        static BitmapSource Render(int w, int h, int scale, Action<DrawingContext> back, Visual front)
        {
            var image = new RenderTargetBitmap(w * scale, h * scale, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen()) back(dc);
            image.Render(v); image.Render(front);
            return image;
        }

        static void Write(BitmapSource image, string path)
        {
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using (var f = File.Create(path)) png.Save(f);
        }
    }
}
