using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Bureaustijl.Live;

namespace Bureaustijl
{
    /// <summary>Voor het testen: meet hoeveel processortijd elke achtergrond en versiering kost.</summary>
    static class Bench
    {
        static (int w, int h) Size = Environment.GetEnvironmentVariable("KLEIN") != null ? (320, 180) : (1600, 900);
        public static void Run(string file)
        {
            using (var log = new StreamWriter(file))
            {
                if (Environment.GetEnvironmentVariable("BALK") == null) foreach (var (id, _) in Scene.All)
                {
                    var view = new SceneView(id);
                    Measure(log, id, view, Size.w, Size.h, false, () => view.Running = true, () => view.Running = false);
                }
                foreach (Decor kind in Enum.GetValues(typeof(Decor)))
                {
                    if (kind == Decor.None) continue;
                    var decor = new DecorView(kind);
                    Measure(log, "balk " + kind, decor, 1600, 60, true, () => decor.Running = true, () => decor.Running = false);
                }
            }
        }

        static void Measure(StreamWriter log, string name, FrameworkElement view, int w, int h, bool clear, Action start, Action stop)
        {
            var window = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = clear, Background = clear ? Brushes.Transparent : Brushes.Black, Left = 0, Top = 0, Width = w, Height = h, Content = view };
            window.Show();
            start();
            Wait(1.2);
            var process = Process.GetCurrentProcess();
            var before = process.TotalProcessorTime;
            var clock = Stopwatch.StartNew();
            Wait(4);
            process.Refresh();
            int frames = (view as SceneView)?.Frames ?? 0;
            double percent = (process.TotalProcessorTime - before).TotalSeconds / clock.Elapsed.TotalSeconds * 100;
            log.WriteLine($"{name,-14} {percent,6:0.0}% van een processorkern, {frames} beelden sinds het begin");
            log.Flush();
            stop();
            window.Close();
        }

        static void Wait(double seconds)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            timer.Tick += (s, e) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }
    }
}
