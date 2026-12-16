using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

namespace AllInOneSetup
{
    public static class SetupApp
    {
        [STAThread]
        public static void Main(string[] args)
        {
            if (args != null && args.Length > 0 && string.Equals(args[0], "--verify-extract", StringComparison.OrdinalIgnoreCase))
            {
                string target = args.Length > 1 ? args[1] : System.IO.Path.Combine(System.IO.Path.GetTempPath(), "aio_verify");
                SetupWindow.ExtractPayload(target, delegate { });
                return;
            }
            var app = new Application();
            app.Run(new SetupWindow());
        }
    }

    public sealed class SetupWindow : Window
    {
        private TextBox _installDirBox;
        private CheckBox _desktopShortcutCheck;
        private CheckBox _startMenuCheck;
        private CheckBox _launchAfterCheck;
        private ProgressBar _progressBar;
        private TextBlock _statusLabel;
        private Button _installBtn;
        private Button _browseBtn;
        private Button _closeBtn;
        private bool _isInstalling;
        private bool _installDone;
        private string _installedExePath;

        private static readonly Brush BgWindow = MakeBrush(15, 23, 42);
        private static readonly Brush BgCard = MakeBrush(30, 41, 59);
        private static readonly Brush BgInput = MakeBrush(15, 23, 42);
        private static readonly Brush BorderSubtle = MakeBrush(51, 65, 85);
        private static readonly Brush TextPrimary = MakeBrush(248, 250, 252);
        private static readonly Brush TextMuted = MakeBrush(148, 163, 184);
        private static readonly Brush AccentIndigo = MakeBrush(99, 102, 241);
        private static readonly Brush AccentPrimary = MakeBrush(6, 182, 212);
        private static readonly Brush AccentGreen = MakeBrush(16, 185, 129);
        private static readonly Brush AccentRed = MakeBrush(225, 29, 72);
        private static readonly Brush BtnSecondary = MakeBrush(51, 65, 85);

        public SetupWindow()
        {
            Title = "All In One Downloader - Setup";
            Width = 560; Height = 450; ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = BgWindow; Foreground = TextPrimary; FontFamily = new FontFamily("Segoe UI");
            BuildUi(); TryLoadIcon();
        }

        private void BuildUi()
        {
            var root = new Grid { Margin = new Thickness(20) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var brandRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            brandRow.Children.Add(CreateLogo());
            var titleStack = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock { Text = "All In One Downloader Setup", FontSize = 19, FontWeight = FontWeights.Bold, Foreground = TextPrimary });
            titleStack.Children.Add(new TextBlock { Text = "YouTube & Spotify Downloader + Tools (yt-dlp, FFmpeg, Deno) + Desktop Shortcut", FontSize = 12, Foreground = TextMuted, Margin = new Thickness(0, 2, 0, 0) });
            brandRow.Children.Add(titleStack);
            Grid.SetRow(brandRow, 0); root.Children.Add(brandRow);

            var card = new Border { Background = BgCard, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(16), Margin = new Thickness(0, 0, 0, 16) };
            var cardStack = new StackPanel();
            cardStack.Children.Add(new TextBlock { Text = "INSTALL LOCATION", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = TextMuted });

            var dirRow = new Grid { Margin = new Thickness(0, 6, 0, 14) };
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            string defaultDir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "All In One Downloader");
            _installDirBox = new TextBox { Text = defaultDir, Height = 34, FontSize = 12.5, Padding = new Thickness(10, 6, 10, 6), Background = BgInput, Foreground = TextPrimary, CaretBrush = TextPrimary, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1), VerticalContentAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_installDirBox, 0); dirRow.Children.Add(_installDirBox);

            _browseBtn = CreateButton("Browse...", BtnSecondary, TextPrimary, 86, 34);
            _browseBtn.Margin = new Thickness(8, 0, 0, 0); _browseBtn.Click += delegate { OnBrowse(); };
            Grid.SetColumn(_browseBtn, 1); dirRow.Children.Add(_browseBtn);
            cardStack.Children.Add(dirRow);

            _desktopShortcutCheck = CreateCheck("Create Desktop shortcut", true);
            _startMenuCheck = CreateCheck("Add to Windows Start Menu", true);
            _launchAfterCheck = CreateCheck("Launch All In One Downloader after installation", true);
            cardStack.Children.Add(_desktopShortcutCheck); cardStack.Children.Add(_startMenuCheck); cardStack.Children.Add(_launchAfterCheck);

            _statusLabel = new TextBlock { Text = "Ready to install. No administrator password required.", FontSize = 12, Foreground = TextMuted, Margin = new Thickness(0, 14, 0, 6), TextTrimming = TextTrimming.CharacterEllipsis };
            cardStack.Children.Add(_statusLabel);
            _progressBar = new ProgressBar { Minimum = 0, Maximum = 100, Value = 0, Height = 14, Background = BgInput, Foreground = AccentPrimary, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1) };
            cardStack.Children.Add(_progressBar);
            card.Child = cardStack;
            Grid.SetRow(card, 1); root.Children.Add(card);

            var btnRow = new Grid();
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _installBtn = CreateButton("Install Now", AccentIndigo, TextPrimary, double.NaN, 40);
            _installBtn.FontSize = 14.5; _installBtn.FontWeight = FontWeights.Bold; _installBtn.Click += delegate { OnInstallOrFinish(); };
            Grid.SetColumn(_installBtn, 0); btnRow.Children.Add(_installBtn);

            _closeBtn = CreateButton("Cancel", BtnSecondary, TextPrimary, 96, 40);
            _closeBtn.Click += delegate { Close(); };
            Grid.SetColumn(_closeBtn, 2); btnRow.Children.Add(_closeBtn);
            Grid.SetRow(btnRow, 2); root.Children.Add(btnRow);
            Content = root;
        }

        private void OnBrowse()
        {
            using (var dlg = new WinForms.FolderBrowserDialog())
            {
                dlg.Description = "Choose where to install All In One Downloader";
                if (Directory.Exists(_installDirBox.Text)) dlg.SelectedPath = _installDirBox.Text;
                if (dlg.ShowDialog() == WinForms.DialogResult.OK) _installDirBox.Text = System.IO.Path.Combine(dlg.SelectedPath, "All In One Downloader");
            }
        }

        private void OnInstallOrFinish()
        {
            if (_installDone)
            {
                if (_launchAfterCheck.IsChecked == true && !string.IsNullOrEmpty(_installedExePath) && File.Exists(_installedExePath))
                    Process.Start(new ProcessStartInfo { FileName = _installedExePath, WorkingDirectory = System.IO.Path.GetDirectoryName(_installedExePath), UseShellExecute = true });
                Close(); return;
            }
            if (_isInstalling) return;
            string installDir = (_installDirBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(installDir)) { MessageBox.Show("Please select an installation folder.", "Setup", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

            bool makeDesktop = _desktopShortcutCheck.IsChecked == true;
            bool makeStartMenu = _startMenuCheck.IsChecked == true;
            _isInstalling = true; _installBtn.IsEnabled = false; _browseBtn.IsEnabled = false; _closeBtn.IsEnabled = false;
            _installDirBox.IsEnabled = false; _desktopShortcutCheck.IsEnabled = false; _startMenuCheck.IsEnabled = false; _launchAfterCheck.IsEnabled = false;

            var thread = new Thread(delegate()
            {
                try
                {
                    foreach (Process p in Process.GetProcessesByName("AllInOneDownloader"))
                    {
                        try { p.CloseMainWindow(); if (!p.WaitForExit(1500)) p.Kill(); } catch { }
                    }
                    ExtractPayload(installDir, delegate(double pct, string status) { Dispatcher.BeginInvoke(new Action(delegate { _progressBar.Value = pct; _statusLabel.Text = status; })); });
                    string exePath = System.IO.Path.Combine(installDir, "AllInOneDownloader.exe");
                    string uninstallExe = System.IO.Path.Combine(installDir, "Uninstall.exe");

                    if (makeDesktop) CreateWindowsShortcut(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "All In One Downloader.lnk"), exePath, installDir, "Download YouTube & Spotify playlists in MP3, MP4 & Keypad 3GP");
                    if (makeStartMenu) CreateWindowsShortcut(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "All In One Downloader.lnk"), exePath, installDir, "Download YouTube & Spotify playlists in MP3, MP4 & Keypad 3GP");
                    RegisterUninstaller(installDir, exePath, uninstallExe);

                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _isInstalling = false; _installDone = true; _installedExePath = exePath;
                        _progressBar.Value = 100; _statusLabel.Text = "Installation complete! Desktop shortcut created."; _statusLabel.Foreground = AccentGreen;
                        _installBtn.Content = "Finish"; _installBtn.Background = AccentGreen; _installBtn.Foreground = MakeBrush(15, 23, 42); _installBtn.IsEnabled = true;
                        _closeBtn.Content = "Close"; _closeBtn.IsEnabled = true;
                    }));
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _isInstalling = false; _installBtn.IsEnabled = true; _browseBtn.IsEnabled = true; _closeBtn.IsEnabled = true;
                        _installDirBox.IsEnabled = true; _desktopShortcutCheck.IsEnabled = true; _startMenuCheck.IsEnabled = true; _launchAfterCheck.IsEnabled = true;
                        _statusLabel.Text = "Install failed: " + ex.Message; _statusLabel.Foreground = AccentRed;
                        MessageBox.Show("Installation failed:\n" + ex.Message, "Setup Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }));
                }
            });
            thread.IsBackground = true; thread.Start();
        }

        public static void ExtractPayload(string installDir, Action<double, string> onProgress)
        {
            if (!Directory.Exists(installDir)) Directory.CreateDirectory(installDir);
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream resStream = asm.GetManifestResourceStream("payload.zip"))
            {
                if (resStream == null) throw new InvalidOperationException("Embedded installer payload is missing.");
                using (var archive = new ZipArchive(resStream, ZipArchiveMode.Read))
                {
                    long totalBytes = 0; foreach (ZipArchiveEntry e in archive.Entries) totalBytes += e.Length;
                    if (totalBytes <= 0) totalBytes = 1;
                    long doneBytes = 0; byte[] buffer = new byte[65536];
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string destPath = System.IO.Path.Combine(installDir, entry.FullName.Replace('/', System.IO.Path.DirectorySeparatorChar));
                        if (string.IsNullOrEmpty(entry.Name)) { Directory.CreateDirectory(destPath); continue; }
                        string parent = System.IO.Path.GetDirectoryName(destPath);
                        if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent)) Directory.CreateDirectory(parent);
                        onProgress((doneBytes * 95.0) / totalBytes, "Installing: " + entry.Name);
                        using (Stream entryStream = entry.Open())
                        using (FileStream fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            int read; while ((read = entryStream.Read(buffer, 0, buffer.Length)) > 0) { fs.Write(buffer, 0, read); doneBytes += read; }
                        }
                        onProgress((doneBytes * 95.0) / totalBytes, "Installed: " + entry.Name);
                    }
                }
            }
        }

        public static void CreateWindowsShortcut(string shortcutPath, string targetExe, string workingDir, string description)
        {
            string dir = System.IO.Path.GetDirectoryName(shortcutPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
            Type scType = shortcut.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetExe });
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir });
            scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { targetExe + ",0" });
            scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
        }

        private static void RegisterUninstaller(string installDir, string exePath, string uninstallExe)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\AllInOneDownloader"))
                {
                    if (key == null) return;
                    key.SetValue("DisplayName", "All In One Downloader"); key.SetValue("DisplayVersion", "1.0.0");
                    key.SetValue("Publisher", "AllInOneDownloader"); key.SetValue("InstallLocation", installDir);
                    key.SetValue("DisplayIcon", exePath); key.SetValue("UninstallString", "\"" + uninstallExe + "\"");
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord); key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        private void TryLoadIcon()
        {
            try
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    using (System.Drawing.Icon sysIcon = System.Drawing.Icon.ExtractAssociatedIcon(exePath))
                    {
                        if (sysIcon != null) Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(sysIcon.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                    }
                }
            }
            catch { }
        }

        private static Border CreateLogo()
        {
            var grad = new LinearGradientBrush(Color.FromRgb(99, 102, 241), Color.FromRgb(6, 182, 212), 45.0); grad.Freeze();
            var box = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(10), Background = grad, BorderBrush = MakeBrush(165, 243, 252), BorderThickness = new Thickness(1) };
            var canvas = new Canvas { Width = 40, Height = 40 };
            canvas.Children.Add(new System.Windows.Shapes.Path { Fill = Brushes.White, Data = Geometry.Parse("M 11,9 L 21,15.5 L 11,22 Z") });
            canvas.Children.Add(new System.Windows.Shapes.Path { Stroke = Brushes.White, StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Data = Geometry.Parse("M 23,11 Q 27,15.5 23,20 M 26.5,8.5 Q 32,15.5 26.5,22.5") });
            canvas.Children.Add(new System.Windows.Shapes.Path { Fill = Brushes.White, Data = Geometry.Parse("M 15,26 L 25,26 L 20,30 Z M 11,31.5 L 29,31.5 L 29,34 L 11,34 Z") });
            box.Child = canvas; return box;
        }

        private static CheckBox CreateCheck(string text, bool isChecked) { return new CheckBox { Content = text, IsChecked = isChecked, Foreground = TextPrimary, FontSize = 12.5, Margin = new Thickness(0, 0, 0, 7), VerticalContentAlignment = VerticalAlignment.Center }; }

        private static Button CreateButton(string text, Brush bg, Brush fg, double width, double height)
        {
            var btn = new Button { Content = text, Background = bg, Foreground = fg, Height = height, BorderThickness = new Thickness(0), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Cursor = System.Windows.Input.Cursors.Hand, Padding = new Thickness(14, 0, 14, 0) };
            if (!double.IsNaN(width)) btn.Width = width;
            var template = new ControlTemplate(typeof(ButtonBase));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp); template.VisualTree = bd;
            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45)); template.Triggers.Add(disabled);
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.88)); template.Triggers.Add(hover);
            btn.Template = template; return btn;
        }

        private static Brush MakeBrush(byte r, byte g, byte b) { var bsh = new SolidColorBrush(Color.FromRgb(r, g, b)); bsh.Freeze(); return bsh; }
    }
}
