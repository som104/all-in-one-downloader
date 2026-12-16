using System;
using System.Windows;
using System.Windows.Threading;

namespace AllInOneDownloader
{
    public static class AppEntry
    {
        [STAThread]
        public static void Main()
        {
            var app = new Application();
            app.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e)
            {
                MessageBox.Show(
                    "Unexpected error:\n" + e.Exception.Message,
                    "All In One Downloader",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                e.Handled = true;
            };

            var window = new MainWindow();
            app.Run(window);
        }
    }
}
