using System;
using System.IO;
using System.Windows;
using Bureaustijl.Services;

namespace Bureaustijl
{
    public partial class UpdateWindow : Window
    {
        readonly Update update;
        bool busy;

        internal UpdateWindow(Update update)
        {
            this.update = update;
            InitializeComponent();
            Heading.Text = "Versie " + update.Version.ToString(3) + " is er";
            CurrentText.Text = "Je gebruikt nu versie " + Updater.Current.ToString(3) + ".";
            NotesText.Text = update.Notes;
            SourceInitialized += (s, e) => MainWindow.DarkTitleBar(this);
            Closing += (s, e) => e.Cancel = busy;
        }

        void LaterClick(object sender, RoutedEventArgs e) => Close();

        internal async void NowClick(object sender, RoutedEventArgs e)
        {
            busy = true;
            NowButton.IsEnabled = LaterButton.IsEnabled = false;
            Status("De update wordt opgehaald en gecontroleerd…");
            try
            {
                await System.Threading.Tasks.Task.Run(() => Updater.Install(update));
                busy = false;
                ((App)Application.Current).Quit();
            }
            catch (Exception x)
            {
                App.Log(x);
                busy = false;
                NowButton.IsEnabled = LaterButton.IsEnabled = true;
                NowButton.Content = "Opnieuw proberen";
                Status(x is UnauthorizedAccessException
                    ? "Bureaustijl mag in deze map niets vervangen. Zet het programma in een gewone map, zoals Documenten, en probeer het opnieuw."
                    : "Updaten is niet gelukt. Je huidige versie blijft gewoon werken.\n" + x.Message);
            }
        }

        void Status(string text) { StatusLine.Text = text; StatusLine.Visibility = Visibility.Visible; }
    }
}
