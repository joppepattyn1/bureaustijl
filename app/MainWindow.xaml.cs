using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Bureaustijl.Live;
using Bureaustijl.Services;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace Bureaustijl
{
    public partial class MainWindow : Window
    {
        static readonly uint[] Palette = { 0xFF000000, 0xFFFFFFFF, 0xFF14533B, 0xFFB3202A, 0xFF0C2A3A, 0xFF1D4ED8, 0xFF6D28D9, 0xFFE0407F, 0xFFF9A8C4, 0xFFD97706, 0xFFF2C230, 0xFF1C8DBB };
        static readonly Dictionary<string, BitmapSource> Thumbs = new Dictionary<string, BitmapSource>();
        readonly DispatcherTimer applyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        List<Screen> screens = new List<Screen>();
        string chosen;
        bool loading = true;

        static Settings S => Settings.Current;
        static BarSettings Bar => S.Look.Bar;

        public MainWindow()
        {
            InitializeComponent();
            VersionText.Text = "Versie " + typeof(MainWindow).Assembly.GetName().Version.ToString(3);
            applyTimer.Tick += (s, e) => { applyTimer.Stop(); Settings.Save(); App.ApplyAll(); ShowStatus(); };
            Taskbar.StatusChanged += ShowStatus;
            Closed += (s, e) => { Taskbar.StatusChanged -= ShowStatus; if (applyTimer.IsEnabled) { applyTimer.Stop(); Settings.Save(); App.ApplyAll(); } };
            SourceInitialized += (s, e) =>
            {
                DarkTitleBar(this);
            };
            if (!Native.IsWindows11)
            {
                AlignChoices.IsEnabled = GradientChoice.IsEnabled = StripesChoice.IsEnabled = VerticalChoice.IsEnabled = CenterChoice.IsEnabled = RainbowChoice.IsEnabled = false;
                AlignNote.Text = "De plaats van de iconen, de kleurverlopen, zuurstok en regenboog werken alleen op Windows 11.";
            }
            FrameOptions.IsEnabled = Native.IsWindows11;
            FrameNote.Visibility = Show(!Native.IsWindows11);
            BuildThemes();
            BuildScenes();
            BuildWindowsOptions();
            BuildFolderTiles();
            ScreensChanged();
            Refresh();
        }

        // ---------- algemeen ----------

        internal static void DarkTitleBar(Window window)
        {
            var handle = new WindowInteropHelper(window).Handle;
            int on = 1, color = 0x001C2010; // in de kleur van het venster (BGR)
            Native.DwmSetWindowAttribute(handle, 20, ref on, 4);
            Native.DwmSetWindowAttribute(handle, 35, ref color, 4);
        }

        /// <summary>De voorbeeldplaatjes zijn alleen nodig zolang het venster open is.</summary>
        internal static void FreeMemory()
        {
            Thumbs.Clear();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        void UpdateClick(object s, RoutedEventArgs e) => ((App)Application.Current).CheckForUpdate(true);
        void FpsClick(object s, RoutedEventArgs e) { S.Fps = int.Parse((string)((FrameworkElement)s).Tag); Changed(); }

        void Navigate(object sender, RoutedEventArgs e)
        {
            if (PageMore == null) return;
            PageThemes.Visibility = Show(NavThemes.IsChecked == true);
            PageBar.Visibility = Show(NavBar.IsChecked == true);
            PageWall.Visibility = Show(NavWall.IsChecked == true);
            PageFiles.Visibility = Show(NavFiles.IsChecked == true);
            PageMore.Visibility = Show(NavMore.IsChecked == true);
            Scroller.ScrollToTop();
        }

        public void OpenPage(int index) => new[] { NavThemes, NavBar, NavWall, NavFiles, NavMore }[index].IsChecked = true;

        static Visibility Show(bool yes) => yes ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Eigen aanpassing: dat is geen kant-en-klaar thema meer, maar "Thema stoppen" blijft wel werken.</summary>
        void Changed() { if (loading) return; Refresh(); applyTimer.Stop(); applyTimer.Start(); }

        void Refresh()
        {
            loading = true;
            var theme = Theme.All.Find(t => t.Id == S.Theme);
            ActiveTheme.Visibility = Show(theme != null);
            ActiveThemeName.Text = theme == null ? "" : theme.Name + " staat aan";

            var align = Bar.Align != BarAlign.Unchanged ? Bar.Align : RegistryTweaks.Get(RegistryTweaks.Advanced, "TaskbarAl", 1) == 0 ? BarAlign.Left : BarAlign.Center;
            Check(AlignChoices, align.ToString());
            Check(ModeChoices, Bar.Mode.ToString());
            Check(DecorChoices, Bar.Decor.ToString());
            Check(PetChoices, Bar.Pet.ToString());
            Check(FitChoices, StaticWallpaper.Position.ToString());
            bool two = Bar.Mode == BarMode.Gradient || Bar.Mode == BarMode.Stripes || Bar.Mode == BarMode.Vertical || Bar.Mode == BarMode.Center;
            Color1Row.Visibility = Show(Bar.Mode != BarMode.Rainbow);
            ColorOptions.Visibility = Show(Bar.Mode != BarMode.Normal);
            Color2Row.Visibility = Show(two);
            Color1Label.Text = two ? "Eerste kleur" : "Kleur";
            OpacitySlider.Value = Bar.Opacity;
            OpacityValue.Text = Bar.Opacity + "%";
            HideLineCheck.IsChecked = Bar.HideLine;
            HideLineCheck.Visibility = StartCheck.Visibility = Show(Native.IsWindows11);
            StartCheck.IsChecked = !S.PlainStart && !S.StartBlocked;
            BuildSwatches(Swatches1, Bar.Color, c => Bar.Color = c);
            BuildSwatches(Swatches2, Bar.Color2, c => Bar.Color2 = c);
            Check(FpsChoices, S.Fps.ToString());
            PauseCheck.IsChecked = S.PauseWhenCovered;
            AutoStartCheck.IsChecked = RegistryTweaks.AutoStart;
            TintCheck.IsChecked = S.Explorer.Tint;
            FollowCheck.IsChecked = S.Explorer.FollowBar;
            TintOptions.Visibility = Show(S.Explorer.Tint);
            FrameColorRow.Visibility = Show(!S.Explorer.FollowBar || Bar.Mode == BarMode.Normal);
            Check(CornerChoices, S.Explorer.Corners.ToString());
            BuildSwatches(SwatchesFiles, S.Explorer.Color, c => S.Explorer.Color = c);
            BuildFilesPreview();
            BuildFolderList();
            BuildPreview(align);
            DrawMap();
            ShowChosen();
            ShowStatus();
            loading = false;
        }

        static void Check(Panel panel, string tag)
        {
            foreach (RadioButton b in panel.Children) b.IsChecked = (string)b.Tag == tag;
        }

        static T TagOf<T>(object sender) => (T)Enum.Parse(typeof(T), (string)((FrameworkElement)sender).Tag);
        static Color ToColor(uint c) => Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c);

        static BitmapSource Thumb(string scene)
        {
            if (!Thumbs.TryGetValue(scene, out var image)) Thumbs[scene] = image = SceneView.Thumbnail(scene, 720, 405);
            return image;
        }

        static Button Tile(UIElement content, string name, Action click)
        {
            var b = new Button { Content = content, Padding = new Thickness(0), Margin = new Thickness(0, 0, 12, 12), HorizontalContentAlignment = HorizontalAlignment.Left };
            AutomationProperties.SetName(b, name);
            b.Click += (s, e) => click();
            return b;
        }

        // ---------- thema's ----------

        void BuildThemes()
        {
            foreach (var theme in Theme.All)
            {
                var picture = new Grid { Height = 138, Background = new ImageBrush(Thumb(theme.Scene)) { Stretch = Stretch.UniformToFill } };
                var bar = MiniBar(theme.Bar, BarAlign.Center, 0.62);
                bar.VerticalAlignment = VerticalAlignment.Bottom;
                picture.Children.Add(bar);
                var box = new StackPanel { Width = 244 };
                box.Children.Add(picture);
                box.Children.Add(new TextBlock { Text = theme.Name, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(14, 12, 14, 0) });
                box.Children.Add(new TextBlock { Text = theme.Text, Style = (Style)FindResource("Note"), Margin = new Thickness(14, 3, 14, 14), Height = 36 });
                var border = new Border { CornerRadius = new CornerRadius(7), Child = box };
                box.SizeChanged += (s, e) => box.Clip = new RectangleGeometry(new Rect(e.NewSize), 7, 7);
                ThemeTiles.Children.Add(Tile(border, "Thema " + theme.Name, () => { theme.Use(); Changed(); }));
            }
        }

        void StopTheme(object sender, RoutedEventArgs e) { Theme.Stop(); Changed(); }

        // ---------- taakbalk ----------

        void AlignClick(object s, RoutedEventArgs e) { Bar.Align = TagOf<BarAlign>(s); Changed(); }
        void DecorClick(object s, RoutedEventArgs e) { Bar.Decor = TagOf<Decor>(s); Changed(); }
        void PetClick(object s, RoutedEventArgs e) { Bar.Pet = TagOf<Pet>(s); Changed(); }
        void HideLineClick(object s, RoutedEventArgs e) { Bar.HideLine = HideLineCheck.IsChecked == true; Changed(); }
        void StartClick(object s, RoutedEventArgs e) { S.PlainStart = StartCheck.IsChecked != true; S.StartBlocked = false; Changed(); }
        void OpacityChanged(object s, RoutedPropertyChangedEventArgs<double> e) { if (loading) return; Bar.Opacity = (int)Math.Round(e.NewValue); Changed(); }

        void ModeClick(object s, RoutedEventArgs e)
        {
            Bar.Mode = TagOf<BarMode>(s);
            // Een onzichtbaar verloop lijkt kapot; begin dan met een zichtbare dekking.
            if (Bar.Mode >= BarMode.Gradient && Bar.Opacity < 20) Bar.Opacity = 80;
            Changed();
        }

        void BuildSwatches(Panel panel, uint current, Action<uint> set)
        {
            panel.Children.Clear();
            foreach (var c in Palette.Contains(current) ? Palette : Palette.Concat(new[] { current }).ToArray())
            {
                var dot = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = new SolidColorBrush(ToColor(c)), BorderThickness = new Thickness(c == current ? 3 : 1), BorderBrush = (Brush)FindResource(c == current ? "Accent" : "Line") };
                var b = Tile(dot, "Kleur " + (c & 0xFFFFFF).ToString("X6"), () => { set(c); Changed(); });
                b.Margin = new Thickness(0, 0, 8, 4);
                b.Background = Brushes.Transparent;
                panel.Children.Add(b);
            }
            var other = new Button { Content = "Andere kleur…", Padding = new Thickness(12, 4, 12, 4), FontSize = 13, Margin = new Thickness(0, 0, 0, 4) };
            other.Click += (s, e) =>
            {
                using (var dialog = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(unchecked((int)current)) })
                    if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK) { set(unchecked((uint)dialog.Color.ToArgb()) | 0xFF000000); Changed(); }
            };
            panel.Children.Add(other);
        }

        void BuildPreview(BarAlign align)
        {
            var theme = Theme.All.Find(t => t.Id == S.Theme);
            PreviewBack.ImageSource = Thumb(theme?.Scene ?? "noorderlicht");
            PreviewHost.Children.Clear();
            var bar = MiniBar(Bar, align, 1);
            bar.VerticalAlignment = VerticalAlignment.Bottom;
            PreviewHost.Children.Add(bar);
        }

        static readonly uint[] Rainbow = { 0xFFE5484D, 0xFFF08A24, 0xFFF2C230, 0xFF3FAE5A, 0xFF2F7FE0, 0xFF8A4FD3 }; // ook in tap.cpp

        static Brush Blend(params Color[] colors)
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            for (int i = 0; i < colors.Length; i++) b.GradientStops.Add(new GradientStop(colors[i], i / (colors.Length - 1.0)));
            return b;
        }

        /// <summary>Nagetekende taakbalk voor de voorbeelden.</summary>
        static Grid MiniBar(BarSettings bar, BarAlign align, double scale)
        {
            Brush back;
            Color With(uint c, double extra = 0) { var x = ToColor(c); x.A = (byte)Math.Min(255, bar.Opacity * 2.55 + extra); return x; }
            switch (bar.Mode)
            {
                case BarMode.Normal: back = new SolidColorBrush(Color.FromArgb(0xE8, 0x1F, 0x24, 0x2B)); break;
                case BarMode.Acrylic: back = new SolidColorBrush(With(bar.Color, 60)); break;
                case BarMode.Gradient: back = new LinearGradientBrush(With(bar.Color), With(bar.Color2), 0); break;
                case BarMode.Vertical: back = new LinearGradientBrush(With(bar.Color), With(bar.Color2), 90); break;
                case BarMode.Center: back = Blend(With(bar.Color), With(bar.Color2), With(bar.Color)); break;
                case BarMode.Rainbow: back = Blend(Rainbow.Select(c => With(c)).ToArray()); break;
                case BarMode.Stripes:
                    back = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, SpreadMethod = GradientSpreadMethod.Repeat, StartPoint = new Point(0, 0), EndPoint = new Point(28, 28),
                        GradientStops = { new GradientStop(With(bar.Color), 0), new GradientStop(With(bar.Color), 0.5), new GradientStop(With(bar.Color2), 0.5), new GradientStop(With(bar.Color2), 1) } };
                    break;
                default: back = new SolidColorBrush(With(bar.Color)); break;
            }
            var root = new Grid { Height = 60 };
            root.Children.Add(new Border { Background = back, Margin = new Thickness(0, 12, 0, 0) });
            var icons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 12, align == BarAlign.Right ? 86 : 10, 0), HorizontalAlignment = align == BarAlign.Left ? HorizontalAlignment.Left : align == BarAlign.Right ? HorizontalAlignment.Right : HorizontalAlignment.Center };
            var start = new UniformGridLogo { Width = 20, Height = 20, Margin = new Thickness(10, 0, 10, 0) };
            icons.Children.Add(start);
            foreach (var c in new[] { 0xFFF2C14Eu, 0xFF3FA7D6u, 0xFF59CD90u, 0xFFEE6352u })
                icons.Children.Add(new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(5), Margin = new Thickness(9, 0, 9, 0), Background = new SolidColorBrush(ToColor(c)) });
            root.Children.Add(icons);
            root.Children.Add(new TextBlock { Text = "20:26", FontSize = 13, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 12, 16, 0) });
            if (bar.Decor != Decor.None)
            {
                var decor = new DecorView(bar.Decor);
                decor.IsVisibleChanged += (s, e) => decor.Running = decor.IsVisible && scale == 1;
                root.Children.Add(decor);
                if (bar.Decor == Decor.Christmas)
                    decor.LayoutUpdated += (s, e) =>
                    {
                        if (!start.IsVisible || !decor.IsAncestorOf(start) && !root.IsAncestorOf(start)) return;
                        var p = start.TransformToAncestor(root).Transform(new Point());
                        decor.Hat = new Rect(p.X - 14, 12, 48, 48);
                    };
            }
            if (bar.Pet != Pet.None && scale == 1)
            {
                var walk = new PetWalk(bar.Pet) { X = 120 };
                var place = new TranslateTransform(walk.X, 13 - PetView.PetHeight);
                var pet = new PetView(bar.Pet, walk) { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, RenderTransform = place };
                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(walk.Interval) };
                timer.Tick += (s, e) => { walk.Step(timer.Interval.TotalSeconds, root.ActualWidth); place.X = walk.X; timer.Interval = TimeSpan.FromSeconds(walk.Interval); pet.InvalidateVisual(); };
                pet.IsVisibleChanged += (s, e) => timer.IsEnabled = pet.IsVisible;
                pet.Unloaded += (s, e) => timer.Stop();
                root.Children.Add(pet);
            }
            if (scale != 1) root.LayoutTransform = new ScaleTransform(scale, scale);
            return root;
        }

        sealed class UniformGridLogo : FrameworkElement
        {
            protected override void OnRender(DrawingContext dc)
            {
                var b = new SolidColorBrush(Color.FromRgb(0x5B, 0xC4, 0xFF));
                foreach (var x in new[] { 0, 10.5 }) foreach (var y in new[] { 0, 10.5 }) dc.DrawRoundedRectangle(b, null, new Rect(x, y, 9.5, 9.5), 1, 1);
            }
        }

        void ShowStatus()
        {
            var text = Taskbar.Status() ?? StartMenu.Status();
            StatusCard.Visibility = Show(text != null);
            StatusText.Text = text ?? "";
            RetryButton.Visibility = Show(S.ModuleBlocked);
            LiveErrorCard.Visibility = Show(LiveWallpaper.LastError != null);
            LiveError.Text = LiveWallpaper.LastError ?? "";
        }

        void RetryModule(object s, RoutedEventArgs e) { S.ModuleBlocked = false; Changed(); }

        // ---------- achtergronden ----------

        Screen Chosen => screens.Find(x => x.Key == chosen) ?? screens.FirstOrDefault();

        public void ScreensChanged()
        {
            screens = Screen.All();
            chosen = (screens.Find(x => x.Key == chosen) ?? screens.Find(x => x.Primary) ?? screens.FirstOrDefault())?.Key;
            CopyToAll.Visibility = Show(screens.Count > 1);
            DrawMap();
            ShowChosen();
        }

        void MapResized(object s, SizeChangedEventArgs e) => DrawMap();

        void DrawMap()
        {
            ScreenMap.Children.Clear();
            if (screens.Count == 0 || ScreenMap.ActualWidth < 10) return;
            double left = screens.Min(x => x.Bounds.Left), top = screens.Min(x => x.Bounds.Top);
            double width = screens.Max(x => x.Bounds.Right) - left, height = screens.Max(x => x.Bounds.Bottom) - top;
            double k = Math.Min(ScreenMap.ActualWidth / width, ScreenMap.ActualHeight / height);
            double dx = (ScreenMap.ActualWidth - width * k) / 2, dy = (ScreenMap.ActualHeight - height * k) / 2;
            foreach (var screen in screens)
            {
                bool active = screen == Chosen;
                var picture = new Border { CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(active ? 3 : 1), BorderBrush = (Brush)FindResource(active ? "Accent" : "Soft"), Background = PreviewOf(screen) };
                picture.Child = new Border { Background = new SolidColorBrush(Color.FromArgb(0xB0, 0, 0, 0)), CornerRadius = new CornerRadius(5), Padding = new Thickness(9, 3, 9, 4), Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = new TextBlock { Text = screen.Number.ToString(), Foreground = Brushes.White, FontWeight = FontWeights.SemiBold } };
                picture.Width = Math.Max(20, screen.Bounds.Width * k - 6); picture.Height = Math.Max(20, screen.Bounds.Height * k - 6);
                var b = Tile(picture, "Scherm " + screen.Number, () => { chosen = screen.Key; DrawMap(); ShowChosen(); });
                b.Margin = new Thickness(0);
                b.Background = Brushes.Transparent;
                Canvas.SetLeft(b, dx + (screen.Bounds.Left - left) * k + 3); Canvas.SetTop(b, dy + (screen.Bounds.Top - top) * k + 3);
                ScreenMap.Children.Add(b);
            }
        }

        Brush PreviewOf(Screen screen)
        {
            var live = S.LiveFor(screen.Key);
            if (live.Kind == LiveKind.Scene) return new ImageBrush(Thumb(live.Source)) { Stretch = Stretch.UniformToFill };
            if (live.Kind == LiveKind.Video) return new LinearGradientBrush(Color.FromRgb(0x2B, 0x4C, 0x7E), Color.FromRgb(0x6D, 0x28, 0xD9), 45);
            var path = StaticWallpaper.Get(screen);
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return (Brush)FindResource("Raised");
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad; image.CreateOptions = BitmapCreateOptions.IgnoreImageCache; image.DecodePixelWidth = 480; image.UriSource = new Uri(path);
                image.EndInit();
                image.Freeze();
                return new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            }
            catch (Exception) { return (Brush)FindResource("Raised"); }
        }

        void ShowChosen()
        {
            var screen = Chosen;
            if (screen == null) return;
            ChosenScreen.Text = $"Scherm {screen.Number}" + (screen.Primary ? " (hoofdscherm)" : "");
            var live = S.LiveFor(screen.Key);
            StopLive.Visibility = Show(live.Kind != LiveKind.None);
            var photo = StaticWallpaper.Get(screen);
            ChosenNow.Text = $"{screen.Bounds.Width} × {screen.Bounds.Height}. Nu: " + (live.Kind == LiveKind.Scene ? "live, " + Scene.All.First(x => x.Id == live.Source).Name
                : live.Kind == LiveKind.Video ? "video, " + Path.GetFileName(live.Source)
                : string.IsNullOrEmpty(photo) ? "je gewone achtergrond" : "foto, " + Path.GetFileName(photo));
        }

        void BuildScenes()
        {
            foreach (var (id, name) in Scene.All)
            {
                var box = new StackPanel { Width = 180 };
                box.Children.Add(new Border { Height = 101, CornerRadius = new CornerRadius(7, 7, 0, 0), Background = new ImageBrush(Thumb(id)) { Stretch = Stretch.UniformToFill } });
                box.Children.Add(new TextBlock { Text = name, Margin = new Thickness(12, 8, 12, 10) });
                SceneTiles.Children.Add(Tile(box, "Live achtergrond " + name, () => SetLive(LiveKind.Scene, id)));
            }
        }

        void SetLive(LiveKind kind, string source)
        {
            if (Chosen == null) return;
            S.Look.Live[Chosen.Key] = new LiveSettings { Kind = kind, Source = source };
            Changed();
        }

        void StopLiveClick(object s, RoutedEventArgs e) => SetLive(LiveKind.None, null);

        void PickVideo(object s, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Title = "Kies een video of gif", Filter = "Video's en gifs|*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.mkv;*.webm;*.gif|Alle bestanden|*.*" };
            if (dialog.ShowDialog(this) == true) SetLive(LiveKind.Video, dialog.FileName);
        }

        void PickPhoto(object s, RoutedEventArgs e)
        {
            var screen = Chosen;
            if (screen == null) return;
            var dialog = new OpenFileDialog { Title = "Kies een foto voor scherm " + screen.Number, Filter = "Foto's|*.jpg;*.jpeg;*.png;*.bmp;*.webp;*.heic;*.tif;*.tiff;*.gif|Alle bestanden|*.*" };
            if (dialog.ShowDialog(this) == true) SetPhoto(screen, dialog.FileName);
        }

        void SetPhoto(Screen screen, string path)
        {
            try
            {
                StaticWallpaper.Set(screen, path);
                S.Look.Live.Remove(screen.Key);
                Changed();
            }
            catch (Exception x) { App.Log(x); MessageBox.Show(this, "Windows kon deze foto niet als achtergrond instellen.\n\n" + x.Message, "Bureaustijl"); }
        }

        void CopyToAllClick(object s, RoutedEventArgs e)
        {
            var from = Chosen;
            var live = S.LiveFor(from.Key);
            var photo = StaticWallpaper.Get(from);
            foreach (var screen in screens.Where(x => x != from))
            {
                if (live.Kind != LiveKind.None) S.Look.Live[screen.Key] = live.Clone();
                else if (!string.IsNullOrEmpty(photo)) SetPhoto(screen, photo);
            }
            Changed();
        }

        void FitClick(object s, RoutedEventArgs e)
        {
            try { StaticWallpaper.Position = int.Parse((string)((FrameworkElement)s).Tag); } catch (Exception x) { App.Log(x); }
            Refresh();
        }

        void PauseClick(object s, RoutedEventArgs e) { S.PauseWhenCovered = PauseCheck.IsChecked == true; Changed(); }

        // ---------- verkenner ----------

        void TintClick(object s, RoutedEventArgs e) { S.Explorer.Tint = TintCheck.IsChecked == true; Changed(); }
        void FollowClick(object s, RoutedEventArgs e) { S.Explorer.FollowBar = FollowCheck.IsChecked == true; Changed(); }
        void CornerClick(object s, RoutedEventArgs e) { S.Explorer.Corners = TagOf<Corners>(s); Changed(); }

        static Image FolderPicture(uint color, double size) => new Image { Source = new DrawingImage(FolderColors.Picture(color)), Width = size, Height = size };

        /// <summary>Nagetekend venster van Verkenner.</summary>
        void BuildFilesPreview()
        {
            bool light = RegistryTweaks.Get(RegistryTweaks.Personalize, "AppsUseLightTheme", 1) != 0, tint = S.Explorer.Tint;
            var ink = new SolidColorBrush(light ? Color.FromRgb(0x1B, 0x1B, 0x1B) : Colors.White);
            var page = new SolidColorBrush(light ? Color.FromRgb(0xFB, 0xFB, 0xFB) : Color.FromRgb(0x20, 0x20, 0x20));
            var title = new SolidColorBrush(tint ? ToColor(ExplorerStyle.TitleColor()) : light ? Color.FromRgb(0xE8, 0xEC, 0xF2) : Color.FromRgb(0x2B, 0x2B, 0x2B));
            var edge = new SolidColorBrush(tint ? ToColor(ExplorerStyle.Color) : Color.FromRgb(0x77, 0x77, 0x77));
            double r = S.Explorer.Corners == Corners.Square ? 0 : S.Explorer.Corners == Corners.Small ? 4 : 8;

            var tab = new Border { Background = page, CornerRadius = new CornerRadius(Math.Min(r, 6), Math.Min(r, 6), 0, 0), Padding = new Thickness(12, 5, 40, 5), Margin = new Thickness(10, 7, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Child = new TextBlock { Text = "Documenten", Foreground = ink, FontSize = 13 } };
            var bar = new DockPanel { Background = title, Height = 36 };
            var buttons = new TextBlock { Text = "–   □   ✕", Foreground = ink, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            DockPanel.SetDock(buttons, Dock.Right);
            bar.Children.Add(buttons);
            bar.Children.Add(tab);
            var folders = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 10, 0, 0) };
            foreach (var (name, color) in new[] { ("School", 0xFF2F7FE0u), ("Foto's", 0xFFF0709Fu), ("Muziek", 0xFF3FAE5Au), ("Werk", 0xFFF08A24u) })
            {
                var one = new StackPanel { Width = 84 };
                one.Children.Add(FolderPicture(color, 52));
                one.Children.Add(new TextBlock { Text = name, Foreground = ink, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center });
                folders.Children.Add(one);
            }
            var inside = new DockPanel { Background = page };
            DockPanel.SetDock(bar, Dock.Top);
            inside.Children.Add(bar);
            inside.Children.Add(folders);
            inside.SizeChanged += (s, e) => inside.Clip = new RectangleGeometry(new Rect(e.NewSize), Math.Max(0, r - 1), Math.Max(0, r - 1));
            FilesPreview.Child = new Border { Width = 470, Margin = new Thickness(0, 16, 0, 16), BorderBrush = edge, BorderThickness = new Thickness(tint ? 2 : 1), CornerRadius = new CornerRadius(r), Child = inside };
        }

        void BuildFolderTiles()
        {
            foreach (var (name, color) in FolderColors.Choices)
            {
                var b = Tile(FolderPicture(color, 46), name + " voor een map kiezen", () => ColorFolder(color));
                b.Padding = new Thickness(7, 3, 7, 3);
                b.Margin = new Thickness(0, 0, 8, 8);
                b.ToolTip = name;
                FolderTiles.Children.Add(b);
            }
        }

        void ColorFolder(uint color)
        {
            string folder;
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = "Welke map wil je deze kleur geven?", ShowNewFolderButton = false })
            {
                if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                folder = dialog.SelectedPath;
            }
            try
            {
                var no = FolderColors.Refuse(folder);
                if (no != null) { MessageBox.Show(this, no, "Bureaustijl"); return; }
                FolderColors.Set(folder, color);
            }
            catch (Exception x) { App.Log(x); MessageBox.Show(this, "Deze map kon geen kleur krijgen.\n\n" + x.Message, "Bureaustijl"); }
            BuildFolderList();
        }

        void BuildFolderList()
        {
            FolderList.Children.Clear();
            foreach (var item in S.Folders.OrderBy(f => f.Key).ToList())
            {
                var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
                var back = new Button { Content = "Terugzetten", FontSize = 13, Padding = new Thickness(12, 5, 12, 5) };
                AutomationProperties.SetName(back, "Kleur terugzetten van " + item.Key);
                back.Click += (s, e) =>
                {
                    try { FolderColors.Restore(item.Key); }
                    catch (Exception x) { App.Log(x); MessageBox.Show(this, "Deze map kon niet worden teruggezet.\n\n" + x.Message, "Bureaustijl"); }
                    BuildFolderList();
                };
                DockPanel.SetDock(back, Dock.Right);
                row.Children.Add(back);
                row.Children.Add(FolderPicture(item.Value.Color, 26));
                row.Children.Add(new TextBlock { Text = item.Key, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 12, 0), TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = item.Key });
                FolderList.Children.Add(row);
            }
        }

        // ---------- meer ----------

        void BuildWindowsOptions()
        {
            Panel into = WindowsOptions;
            void Add(string text, Func<bool> get, Action<bool> set)
            {
                var c = new CheckBox { Content = text, IsChecked = get(), Margin = new Thickness(0, 0, 0, 14) };
                c.Click += (s, e) => { try { set(c.IsChecked == true); } catch (Exception x) { App.Log(x); c.IsChecked = get(); } };
                into.Children.Add(c);
            }
            void AddKey(string text, string key, string name, int standard, int on, int off) =>
                Add(text, () => RegistryTweaks.Get(key, name, standard) == on, v => RegistryTweaks.Set(key, name, v ? on : off));

            Add("Donkere modus", () => RegistryTweaks.Get(RegistryTweaks.Personalize, "SystemUsesLightTheme", 1) == 0, v =>
            {
                RegistryTweaks.Set(RegistryTweaks.Personalize, "SystemUsesLightTheme", v ? 0 : 1);
                RegistryTweaks.Set(RegistryTweaks.Personalize, "AppsUseLightTheme", v ? 0 : 1);
            });
            Add("Taakbalk automatisch verbergen", () => RegistryTweaks.AutoHideTaskbar, v => RegistryTweaks.AutoHideTaskbar = v);
            if (Native.IsWindows11) AddKey("Seconden tonen in de klok", RegistryTweaks.Advanced, "ShowSecondsInSystemClock", 0, 1, 0);
            AddKey("Knop Taakweergave tonen", RegistryTweaks.Advanced, "ShowTaskViewButton", 1, 1, 0);
            Add("Zoeken op de taakbalk tonen", () => RegistryTweaks.Get(RegistryTweaks.Search, "SearchboxTaskbarMode", 1) != 0, v => RegistryTweaks.Set(RegistryTweaks.Search, "SearchboxTaskbarMode", v ? 1 : 0));

            into = FilesOptions;
            void AddFiles(string text, string key, string name, int standard, int on, int off) =>
                Add(text, () => RegistryTweaks.Get(key, name, standard) == on, v => { RegistryTweaks.Set(key, name, v ? on : off); ExplorerStyle.RefreshWindows(); });
            AddFiles("Bestandsextensies tonen, zoals .jpg en .pdf", RegistryTweaks.Advanced, "HideFileExt", 1, 0, 1);
            AddFiles("Verborgen bestanden tonen", RegistryTweaks.Advanced, "Hidden", 2, 1, 2);
            if (Native.IsWindows11) AddFiles("Compacte weergave, met minder ruimte tussen de regels", RegistryTweaks.Advanced, "UseCompactMode", 0, 1, 0);
            AddFiles("Selectievakjes bij bestanden", RegistryTweaks.Advanced, "AutoCheckSelect", 0, 1, 0);
            AddFiles("Openen bij Deze pc", RegistryTweaks.Advanced, "LaunchTo", 2, 1, 2);
            AddFiles("Alle mappen in het linkerpaneel", RegistryTweaks.Advanced, "NavPaneShowAllFolders", 0, 1, 0);
            AddFiles("Onlangs gebruikte bestanden op de startpagina", RegistryTweaks.Explorer, "ShowRecent", 1, 1, 0);
            FilesOptions.Children.Add(new TextBlock { Text = "Zie je geen verschil? Sluit Verkenner dan en open hem opnieuw.", Style = (Style)FindResource("Note") });
        }

        void AutoStartClick(object s, RoutedEventArgs e) => RegistryTweaks.AutoStart = AutoStartCheck.IsChecked == true;
        void QuitClick(object s, RoutedEventArgs e) => ((App)Application.Current).Quit();

        void RestoreClick(object s, RoutedEventArgs e)
        {
            if (MessageBox.Show(this, "Je taakbalk, achtergronden, mapkleuren en Windows-instellingen gaan terug naar hoe ze waren. Doorgaan?", "Alles herstellen", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            applyTimer.Stop();
            S.Look = new Look(); S.BeforeTheme = null; S.Theme = null; S.Explorer = new ExplorerSettings();
            App.ApplyAll();
            var failed = FolderColors.RestoreAll();
            if (failed.Count > 0) MessageBox.Show(this, "Deze mappen konden niet worden teruggezet:\n\n" + string.Join("\n", failed), "Bureaustijl");
            try { RegistryTweaks.RestoreAll(); StaticWallpaper.Restore(); ExplorerStyle.RefreshWindows(); } catch (Exception x) { App.Log(x); MessageBox.Show(this, "Niet alles kon worden teruggezet.\n\n" + x.Message, "Bureaustijl"); }
            Settings.Save();
            foreach (var panel in new[] { WindowsOptions, FilesOptions }) while (panel.Children.Count > 1) panel.Children.RemoveAt(1);
            BuildWindowsOptions();
            Refresh();
        }
    }
}
