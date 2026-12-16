using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace AllInOneUninstall
{
    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            MessageBoxResult res = MessageBox.Show(
                "Are you sure you want to uninstall All In One Downloader?\n\n(Your downloaded songs and videos will NOT be deleted.)",
                "Uninstall All In One Downloader",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (res != MessageBoxResult.Yes) return;

            try
            {
                foreach (Process p in Process.GetProcessesByName("AllInOneDownloader"))
                {
                    try { p.CloseMainWindow(); if (!p.WaitForExit(1500)) p.Kill(); } catch { }
                }

                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "All In One Downloader.lnk");
                if (File.Exists(desktopLnk)) File.Delete(desktopLnk);

                string startMenuLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "All In One Downloader.lnk");
                if (File.Exists(startMenuLnk)) File.Delete(startMenuLnk);

                try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\AllInOneDownloader", false); } catch { }

                string installDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
                if (Directory.Exists(installDir))
                {
                    string cmdArgs = string.Format("/C ping 127.0.0.1 -n 2 > nul & rmdir /S /Q \"{0}\"", installDir);
                    Process.Start(new ProcessStartInfo { FileName = "cmd.exe", Arguments = cmdArgs, UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
                }

                MessageBox.Show("All In One Downloader has been uninstalled.", "Uninstall Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { MessageBox.Show("Uninstall error: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }
}
