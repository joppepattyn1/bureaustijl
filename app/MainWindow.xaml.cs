using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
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
        static readonly uint[] Presets = { 0xFF000000, 0xFFFFFFFF, 0xFF14533B, 0xFFB3202A, 0xFF0C2A3A, 0xFF1D4ED8, 0xFF6D28D9, 0xFFE0407F, 0xFFF9A8C4, 0xFFD97706, 0xFFF2C230, 0xFF1C8DBB };
        static readonly Dictionary<string, BitmapSource> Thumbs = new Dictionary<string, BitmapSource>();
        readonly DispatcherTimer applyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        List<Screen> screens = new List<Screen>();
        string chosen;
        bool loading = true, light = Palette.Light;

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
            Activated += (s, e) => { if (light != Palette.Light) Recolor(); };
            if (!Native.IsWindows11)
            {
                AlignChoices.IsEnabled = GradientChoice.IsEnabled = StripesChoice.IsEnabled = VerticalChoice.IsEnabled = CenterChoice.IsEnabled = RainbowChoice.IsEnabled = false;
                AlignNote.Text = "De plaats van de iconen, de kleurverlopen, zuurstok en regenboog werken alleen op Windows 11.";
            }
            FrameOptions.IsEnabled = Native.IsWindows11;
            FrameNote.Visibility = Show(!Native.IsWindows11);
            DressChoices();
            BuildThemes();
            BuildStills();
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
            var bg = ((SolidColorBrush)Application.Current.Resources["Bg"]).Color;
            int on = Palette.Light ? 0 : 1, color = bg.B << 16 | bg.G << 8 | bg.R; // in de kleur van het venster
            Native.DwmSetWindowAttribute(handle, 20, ref on, 4);
            Native.DwmSetWindowAttribute(handle, 35, ref color, 4);
        }

        /// <summary>Windows is van licht naar donker gegaan of andersom.</summary>
        void Recolor()
        {
            light = Palette.Light;
            Refresh();
            DarkTitleBar(this);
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
            if (NavWall.IsChecked == true) PaintStills();
        }

        public void OpenPage(int index) => new[] { NavThemes, NavBar, NavWall, NavFiles, NavMore }[index].IsChecked = true;

        static Visibility Show(bool yes) => yes ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Eigen aanpassing: dat is geen kant-en-klaar thema meer, maar "Thema stoppen" blijft wel werken.</summary>
        void Changed() { if (loading) return; Refresh(); applyTimer.Stop(); applyTimer.Start(); }

        void Refresh()
        {
            loading = true;
            Palette.Apply();
            BuildHero();
            BuildModePictures();

            var align = CurrentAlign;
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
            ThroughCheck.IsChecked = !S.Explorer.ShortTint;
            FollowCheck.IsChecked = S.Explorer.FollowBar;
            TintOptions.Visibility = Show(S.Explorer.Tint);
            FrameColorRow.Visibility = Show(!S.Explorer.FollowBar || Bar.Mode == BarMode.Normal);
            Check(CornerChoices, S.Explorer.Corners.ToString());
            BuildSwatches(SwatchesFiles, S.Explorer.Color, c => S.Explorer.Color = c);
            BuildFilesPreview();
            BuildFolderList();
            BuildPreview(align);
            foreach (var tile in themeTiles) tile.IsChecked = (string)tile.Tag == S.Theme;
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
            var b = new Button { Content = content, Style = (Style)Application.Current.FindResource("Bare"), Margin = new Thickness(0, 0, 12, 12) };
            AutomationProperties.SetName(b, name);
            b.Click += (s, e) => click();
            return b;
        }

        // ---------- thema's ----------

        static readonly (string Title, string[] Ids)[] ThemeGroups =
        {
            ("Feestdagen", new[] { "kerst", "zuurstok", "oudennieuw", "valentijn", "feest", "halloween" }),
            ("Natuur en seizoenen", new[] { "lente", "strand", "oceaan", "herfst", "winter", "vuurvliegjes" }),
            ("Nacht en neon", new[] { "regen", "neon", "synthwave", "ruimte" }),
        };
        readonly List<RadioButton> themeTiles = new List<RadioButton>();

        void BuildThemes()
        {
            foreach (var (title, ids) in ThemeGroups)
            {
                ThemeTiles.Children.Add(new TextBlock { Text = title, Style = (Style)FindResource("H2"), Margin = new Thickness(0, 0, 0, 10) });
                var row = new WrapPanel { Margin = new Thickness(-4, 0, -20, 14) };
                foreach (var id in ids)
                {
                    var theme = Theme.All.Find(t => t.Id == id);
                    var picture = Rounded(new Grid { Width = 281, Height = 158, Background = new ImageBrush(Thumb(theme.Scene)) { Stretch = Stretch.UniformToFill } }, 7);
                    var bar = MiniBar(theme.Bar, BarAlign.Center, 0.62);
                    bar.VerticalAlignment = VerticalAlignment.Bottom;
                    picture.Children.Add(bar);
                    var tile = PictureChoice(new RadioButton { Tag = id, GroupName = "thema", ToolTip = theme.Text }, theme.Name, picture);
                    tile.FontSize = 14;
                    tile.Click += (s, e) => { theme.Use(); Changed(); };
                    themeTiles.Add(tile);
                    row.Children.Add(tile);
                }
                ThemeTiles.Children.Add(row);
            }
        }

        /// <summary>Bovenaan staat hoe je bureaublad er nu uitziet.</summary>
        void BuildHero()
        {
            var theme = Theme.All.Find(t => t.Id == S.Theme);
            HeroName.Text = theme?.Name ?? "Je eigen stijl";
            HeroText.Text = theme != null ? theme.Text + "." : "Kies hieronder een thema. Stop je ermee, dan komt je eigen stijl terug.";
            HeroStop.Visibility = Show(theme != null);
            var main = screens.Find(x => x.Primary) ?? screens.FirstOrDefault();
            HeroPicture.Background = theme != null ? new ImageBrush(Thumb(theme.Scene)) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Bottom } : main != null ? PreviewOf(main) : (Brush)FindResource("Raised");
            HeroBar.Children.Clear();
            HeroBar.Children.Add(Rounded(MiniBar(Bar, CurrentAlign, 1), 12, true));
        }

        static BarAlign CurrentAlign => Bar.Align != BarAlign.Unchanged ? Bar.Align : RegistryTweaks.Get(RegistryTweaks.Advanced, "TaskbarAl", 1) == 0 ? BarAlign.Left : BarAlign.Center;

        /// <summary>Snijdt de hoeken af; met onlyBottom alleen de onderste, en mag er bovenuit getekend worden.</summary>
        static T Rounded<T>(T element, double radius, bool onlyBottom = false) where T : FrameworkElement
        {
            element.SizeChanged += (s, e) => element.Clip = new RectangleGeometry(new Rect(0, onlyBottom ? -60 : 0, e.NewSize.Width, e.NewSize.Height + (onlyBottom ? 60 : 0)), radius, radius);
            return element;
        }

        RadioButton PictureChoice(RadioButton choice, string name, UIElement picture)
        {
            choice.Style = (Style)FindResource("Picture");
            AutomationProperties.SetName(choice, name);
            choice.Content = picture;
            return choice;
        }

        /// <summary>Geeft de keuzes voor versiering en huisdier een plaatje in plaats van alleen een woord.</summary>
        void DressChoices()
        {
            var desk = new SolidColorBrush(Color.FromRgb(0x7D, 0x93, 0xB2));
            var bar = new SolidColorBrush(Color.FromRgb(0x2A, 0x30, 0x3C));
            foreach (RadioButton choice in DecorChoices.Children)
            {
                var picture = Rounded(new Grid { Width = 152, Height = 56, Background = desk }, 7);
                picture.Children.Add(new Border { Background = bar, Margin = new Thickness(0, 12, 0, 0) });
                var decor = (Decor)Enum.Parse(typeof(Decor), (string)choice.Tag);
                if (decor != Decor.None) picture.Children.Add(new DecorView(decor));
                PictureChoice(choice, (string)choice.Content, picture);
            }
            foreach (RadioButton choice in PetChoices.Children)
            {
                var picture = Rounded(new Grid { Width = 124, Height = 76, Background = desk }, 7);
                picture.Children.Add(new Border { Background = bar, Height = 20, VerticalAlignment = VerticalAlignment.Bottom });
                var pet = (Pet)Enum.Parse(typeof(Pet), (string)choice.Tag);
                if (pet != Pet.None) picture.Children.Add(new PetView(pet, new PetWalk(pet)) { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 19), LayoutTransform = new ScaleTransform(1.35, 1.35) });
                PictureChoice(choice, (string)choice.Content, picture);
            }
            foreach (RadioButton choice in ModeChoices.Children) PictureChoice(choice, (string)choice.Content, null);
        }

        /// <summary>De kleurstijlen tonen je eigen kleuren.</summary>
        void BuildModePictures()
        {
            foreach (RadioButton choice in ModeChoices.Children)
            {
                var sample = Bar.Clone();
                sample.Mode = (BarMode)Enum.Parse(typeof(BarMode), (string)choice.Tag);
                if (sample.Mode >= BarMode.Gradient) sample.Opacity = Math.Max(sample.Opacity, 60);
                var picture = Rounded(new Grid { Width = 195, Height = 60, Background = new ImageBrush(Thumb("noorderlicht")) { Stretch = Stretch.UniformToFill } }, 7);
                picture.Children.Add(new Border { Background = BarBrush(sample), Height = 34, VerticalAlignment = VerticalAlignment.Bottom });
                choice.Content = picture;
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
            foreach (var c in Presets.Contains(current) ? Presets : Presets.Concat(new[] { current }).ToArray())
            {
                var dot = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = new SolidColorBrush(ToColor(c)), BorderThickness = new Thickness(c == current ? 3 : 1), BorderBrush = (Brush)FindResource(c == current ? "Accent" : "Line") };
                var b = Tile(dot, "Kleur " + (c & 0xFFFFFF).ToString("X6"), () => { set(c); Changed(); });
                b.Margin = new Thickness(0, 0, 8, 4);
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
            PreviewHost.Children.Add(Rounded(bar, 12, true));
        }

        static readonly uint[] Rainbow = { 0xFFE5484D, 0xFFF08A24, 0xFFF2C230, 0xFF3FAE5A, 0xFF2F7FE0, 0xFF8A4FD3 }; // ook in tap.cpp

        static Brush Blend(params Color[] colors)
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            for (int i = 0; i < colors.Length; i++) b.GradientStops.Add(new GradientStop(colors[i], i / (colors.Length - 1.0)));
            return b;
        }

        static Brush BarBrush(BarSettings bar)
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
            return back;
        }

        /// <summary>Nagetekende taakbalk voor de voorbeelden.</summary>
        static Grid MiniBar(BarSettings bar, BarAlign align, double scale)
        {
            var back = BarBrush(bar);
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
            Check(SceneTiles, live.Kind == LiveKind.Scene ? live.Source : null);
            var photo = StaticWallpaper.Get(screen);
            var still = live.Kind == LiveKind.None ? StillWallpaper.IdOf(photo) : null;
            Check(StillTiles, still);
            ChosenNow.Text = $"{screen.Bounds.Width} × {screen.Bounds.Height}. Nu: " + (live.Kind == LiveKind.Scene ? "live, " + Scene.All.First(x => x.Id == live.Source).Name
                : live.Kind == LiveKind.Video ? "video, " + Path.GetFileName(live.Source)
                : still != null ? "vast, " + StillArt.All.First(x => x.Id == still).Name
                : string.IsNullOrEmpty(photo) ? "je gewone achtergrond" : "foto, " + Path.GetFileName(photo));
        }

        void BuildStills()
        {
            foreach (var (id, name) in StillArt.All)
            {
                var picture = new Border { Width = 195, Height = 110, CornerRadius = new CornerRadius(7), Background = (Brush)FindResource("Raised") };
                var tile = PictureChoice(new RadioButton { Tag = id, GroupName = "vast" }, name, picture);
                tile.Click += (s, e) => SetStill(id);
                StillTiles.Children.Add(tile);
                stillPictures.Add((id, picture));
            }
        }

        readonly List<(string Id, Border Picture)> stillPictures = new List<(string, Border)>();

        /// <summary>De voorbeelden worden pas getekend als je de pagina opent, zodat het programma vlot start.</summary>
        async void PaintStills()
        {
            var todo = stillPictures.ToArray();
            stillPictures.Clear();
            foreach (var (id, picture) in todo)
                try { picture.Background = new ImageBrush(await Task.Run(() => StillWallpaper.Picture(id, 585, 330))) { Stretch = Stretch.UniformToFill }; }
                catch (Exception x) { App.Log(x); }
        }

        readonly Dictionary<string, int> requests = new Dictionary<string, int>(); // laatste keuze per scherm
        int making;

        int NewRequest(string screen) { requests.TryGetValue(screen, out int n); return requests[screen] = n + 1; }

        async void SetStill(string id)
        {
            var screen = Chosen;
            if (screen == null) return;
            int request = NewRequest(screen.Key);
            ChosenNow.Text = "De achtergrond wordt op maat gemaakt…";
            making++;
            try
            {
                var path = await Task.Run(() => StillWallpaper.Make(id, screen.Bounds.Width, screen.Bounds.Height));
                if (request != requests[screen.Key]) return; // intussen is er iets anders gekozen
                SetPhoto(screen, path);
            }
            catch (Exception x) { App.Log(x); ShowChosen(); MessageBox.Show(this, "Deze achtergrond kon niet worden gemaakt.\n\n" + x.Message, "Bureaustijl"); }
            finally { making--; }
            var used = screens.Select(StaticWallpaper.Get).ToList();
            if (making == 0 && !used.Contains(null)) StillWallpaper.Clean(used);
        }

        void BuildScenes()
        {
            foreach (var (id, name) in Scene.All)
            {
                var tile = PictureChoice(new RadioButton { Tag = id, GroupName = "live" }, name, new Border { Width = 195, Height = 110, CornerRadius = new CornerRadius(7), Background = new ImageBrush(Thumb(id)) { Stretch = Stretch.UniformToFill } });
                tile.Click += (s, e) => SetLive(LiveKind.Scene, id);
                SceneTiles.Children.Add(tile);
            }
        }

        void SetLive(LiveKind kind, string source)
        {
            if (Chosen == null) return;
            NewRequest(Chosen.Key);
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
            if (dialog.ShowDialog(this) == true) { NewRequest(screen.Key); SetPhoto(screen, dialog.FileName); }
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

        async void CopyToAllClick(object s, RoutedEventArgs e)
        {
            var from = Chosen;
            var live = S.LiveFor(from.Key);
            var photo = StaticWallpaper.Get(from);
            var still = StillWallpaper.IdOf(photo);
            making++;
            foreach (var screen in screens.Where(x => x != from).ToList())
            {
                int request = NewRequest(screen.Key);
                if (live.Kind != LiveKind.None) S.Look.Live[screen.Key] = live.Clone();
                else if (still != null)
                    try
                    {
                        var path = await Task.Run(() => StillWallpaper.Make(still, screen.Bounds.Width, screen.Bounds.Height));
                        if (request == requests[screen.Key]) SetPhoto(screen, path);
                    }
                    catch (Exception x) { App.Log(x); }
                else if (!string.IsNullOrEmpty(photo)) SetPhoto(screen, photo);
            }
            making--;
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
        void ThroughClick(object s, RoutedEventArgs e) { S.Explorer.ShortTint = ThroughCheck.IsChecked != true; Changed(); }
        void CornerClick(object s, RoutedEventArgs e) { S.Explorer.Corners = TagOf<Corners>(s); Changed(); }

        static Image FolderPicture(uint color, double size) => new Image { Source = new DrawingImage(FolderColors.Picture(color)), Width = size, Height = size };

        static Color Blend(Color a, Color b, double part) => Color.FromRgb((byte)(a.R + (b.R - a.R) * part), (byte)(a.G + (b.G - a.G) * part), (byte)(a.B + (b.B - a.B) * part));

        /// <summary>Nagetekend venster van Verkenner.</summary>
        void BuildFilesPreview()
        {
            bool light = RegistryTweaks.Get(RegistryTweaks.Personalize, "AppsUseLightTheme", 1) != 0, tint = S.Explorer.Tint;
            var ink = new SolidColorBrush(light ? Color.FromRgb(0x1B, 0x1B, 0x1B) : Colors.White);
            var page = new SolidColorBrush(light ? Color.FromRgb(0xFB, 0xFB, 0xFB) : Color.FromRgb(0x20, 0x20, 0x20));
            var title = new SolidColorBrush(tint ? ToColor(ExplorerStyle.TitleColor()) : light ? Color.FromRgb(0xE8, 0xEC, 0xF2) : Color.FromRgb(0x2B, 0x2B, 0x2B));
            var edge = new SolidColorBrush(tint ? ToColor(ExplorerStyle.Color) : Color.FromRgb(0x77, 0x77, 0x77));
            double r = S.Explorer.Corners == Corners.Square ? 0 : S.Explorer.Corners == Corners.Small ? 4 : 8;

            // De adresbalk is een halfdoorzichtig laagje: loopt de kleur door, dan schemert die erdoorheen.
            var plain = light ? Color.FromRgb(0xF7, 0xF7, 0xF7) : Color.FromRgb(0x2C, 0x2C, 0x2C);
            var strip = new SolidColorBrush(tint && !S.Explorer.ShortTint ? Blend(title.Color, plain, light ? 0.7 : 0.6) : plain);
            var tab = new Border { Background = strip, CornerRadius = new CornerRadius(Math.Min(r, 6), Math.Min(r, 6), 0, 0), Padding = new Thickness(12, 5, 40, 5), Margin = new Thickness(10, 7, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Child = new TextBlock { Text = "Documenten", Foreground = ink, FontSize = 13 } };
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
            var address = new Border { Background = strip, Height = 34, Padding = new Thickness(12, 5, 12, 5), Child = new Border { Background = page, CornerRadius = new CornerRadius(4), Padding = new Thickness(10, 0, 0, 0), Child = new TextBlock { Text = "Deze pc  ›  Documenten", Foreground = ink, FontSize = 12, VerticalAlignment = VerticalAlignment.Center } } };
            DockPanel.SetDock(address, Dock.Top);
            inside.Children.Add(address);
            inside.Children.Add(folders);
            FilesPreview.Background = new ImageBrush(Thumb(Theme.All.Find(t => t.Id == S.Theme)?.Scene ?? "noorderlicht")) { Stretch = Stretch.UniformToFill };
            inside.SizeChanged += (s, e) => inside.Clip = new RectangleGeometry(new Rect(e.NewSize), Math.Max(0, r - 1), Math.Max(0, r - 1));
            FilesPreview.Child = new Border { Width = 520, Margin = new Thickness(0, 16, 0, 0), BorderBrush = edge, BorderThickness = new Thickness(tint ? 2 : 1), CornerRadius = new CornerRadius(r), Child = inside };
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
                var c = new CheckBox { Content = text, IsChecked = get(), Margin = new Thickness(0, into.Children.Count > 1 ? 10 : 0, 0, 0) };
                c.Click += (s, e) => { try { set(c.IsChecked == true); } catch (Exception x) { App.Log(x); c.IsChecked = get(); } };
                into.Children.Add(c);
            }
            void AddKey(string text, string key, string name, int standard, int on, int off) =>
                Add(text, () => RegistryTweaks.Get(key, name, standard) == on, v => RegistryTweaks.Set(key, name, v ? on : off));

            Add("Donkere modus", () => RegistryTweaks.Get(RegistryTweaks.Personalize, "SystemUsesLightTheme", 1) == 0, v =>
            {
                RegistryTweaks.Set(RegistryTweaks.Personalize, "SystemUsesLightTheme", v ? 0 : 1);
                RegistryTweaks.Set(RegistryTweaks.Personalize, "AppsUseLightTheme", v ? 0 : 1);
                Recolor();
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
