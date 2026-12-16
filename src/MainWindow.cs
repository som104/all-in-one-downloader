using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using WinForms = System.Windows.Forms;

namespace AllInOneDownloader
{
    public sealed class MainWindow : Window
    {
        private readonly DownloadEngine _engine = new DownloadEngine();
        private readonly ObservableCollection<PlaylistItemEntry> _playlistEntries = new ObservableCollection<PlaylistItemEntry>();
        private MediaMode _currentMode = MediaMode.Audio;
        private string _baseOutputDirectory;
        private bool _updatingOutputBox;
        private bool _isPaused;
        private DownloadRequest _activeOrPausedRequest;
        private CollectionInfo _loadedCollection;

        private static readonly string[] AutoCategoryFolders = new string[]
        {
            "Video", "MP3", "M4A", "OPUS", "FLAC", "WAV", "Keypad Phone"
        };

        private TextBox _urlBox;
        private Border _platformPill;
        private TextBlock _platformPillText;
        private TextBlock _previewBadge;
        private Border _playlistCard;
        private ItemsControl _playlistItemsControl;
        private TextBlock _selectionCountLabel;
        private Button _selectAllBtn;
        private Button _deselectAllBtn;
        private ToggleButton _audioTabBtn;
        private ToggleButton _videoTabBtn;
        private ToggleButton _keypadTabBtn;
        private ComboBox _formatCombo;
        private ComboBox _qualityCombo;
        private CheckBox _fullPlaylistCheck;
        private CheckBox _subfolderCheck;
        private CheckBox _metadataCheck;
        private CheckBox _autoFolderCheck;
        private TextBox _outputDirBox;
        private Button _downloadBtn;
        private Button _pauseBtn;
        private Button _stopBtn;
        private Button _checkBtn;
        private Button _updateBtn;
        private ProgressBar _progressBar;
        private TextBlock _statusLabel;
        private TextBlock _metricsLabel;
        private TextBlock _progressOverlayLabel;
        private Border _stateBadge;
        private TextBlock _stateBadgeText;
        private TextBlock _toolStatusLabel;
        private TextBox _logBox;

        private static readonly Brush BgWindow = MakeBrush(15, 23, 42);
        private static readonly Brush BgCard = MakeBrush(30, 41, 59);
        private static readonly Brush BgInput = MakeBrush(15, 23, 42);
        private static readonly Brush BorderSubtle = MakeBrush(51, 65, 85);
        private static readonly Brush TextPrimary = MakeBrush(248, 250, 252);
        private static readonly Brush TextMuted = MakeBrush(148, 163, 184);
        private static readonly Brush AccentPrimary = MakeBrush(6, 182, 212);
        private static readonly Brush AccentIndigo = MakeBrush(99, 102, 241);
        private static readonly Brush SpotifyGreen = MakeBrush(29, 185, 84);
        private static readonly Brush YouTubeRed = MakeBrush(225, 29, 72);
        private static readonly Brush AccentGreen = MakeBrush(16, 185, 129);
        private static readonly Brush AccentAmber = MakeBrush(245, 158, 11);
        private static readonly Brush BtnSecondary = MakeBrush(51, 65, 85);

        public MainWindow()
        {
            Title = "All In One Downloader (YouTube + Spotify)";
            double workW = SystemParameters.WorkArea.Width;
            double workH = SystemParameters.WorkArea.Height;
            Width = Math.Min(850, Math.Max(700, workW - 40));
            Height = Math.Min(740, Math.Max(560, workH - 24));
            MinWidth = 680;
            MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = BgWindow;
            Foreground = TextPrimary;
            FontFamily = new FontFamily("Segoe UI");

            BuildUi();
            TryLoadWindowIcon();
            WireEngineEvents();
            RefreshToolStatus();
            SwitchMode(MediaMode.Audio);

            Closing += delegate(object sender, CancelEventArgs e)
            {
                if (_engine.IsRunning)
                {
                    MessageBoxResult res = MessageBox.Show(
                        "A download is currently running. Stop it and exit?",
                        "Confirm Exit",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);

                    if (res == MessageBoxResult.No) { e.Cancel = true; return; }
                    _engine.Cancel();
                }
            };
        }

        private void BuildUi()
        {
            var root = new Grid { Margin = new Thickness(14) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var brandRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            brandRow.Children.Add(CreateHeaderLogo());

            var titleStack = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock { Text = "All In One Downloader", FontSize = 21, FontWeight = FontWeights.Bold, Foreground = TextPrimary });
            titleStack.Children.Add(new TextBlock { Text = "YouTube & Spotify Playlist Downloader (MP3, MP4, FLAC, 4K & Keypad 3GP)", FontSize = 12, Foreground = TextMuted, Margin = new Thickness(0, 1, 0, 0) });
            brandRow.Children.Add(titleStack);
            Grid.SetColumn(brandRow, 0);
            headerGrid.Children.Add(brandRow);

            var statusRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _toolStatusLabel = new TextBlock { FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            _updateBtn = CreateStyledButton("Update Engine", BtnSecondary, TextPrimary, 110, 30);
            _updateBtn.FontSize = 11.5;
            _updateBtn.Click += delegate { OnUpdateEngineClicked(); };
            statusRight.Children.Add(_toolStatusLabel);
            statusRight.Children.Add(_updateBtn);
            Grid.SetColumn(statusRight, 1);
            headerGrid.Children.Add(statusRight);
            Grid.SetRow(headerGrid, 0);
            root.Children.Add(headerGrid);

            var urlCard = CreateCard();
            var urlStack = new StackPanel();
            var urlTop = new Grid();
            urlTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            urlTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var urlLbl = CreateSectionLabel("PASTE YOUTUBE OR SPOTIFY LINK (PLAYLIST, ALBUM, VIDEO, OR SONG)");
            urlLbl.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(urlLbl, 0);
            urlTop.Children.Add(urlLbl);

            _platformPillText = new TextBlock { Text = "YOUTUBE / SPOTIFY", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = MakeBrush(15, 23, 42) };
            _platformPill = new Border { Background = AccentPrimary, CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 2, 7, 2), Child = _platformPillText };
            Grid.SetColumn(_platformPill, 1);
            urlTop.Children.Add(_platformPill);
            urlStack.Children.Add(urlTop);

            var urlRow = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            urlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            urlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            urlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _urlBox = new TextBox
            {
                Height = 36, FontSize = 13.5, Padding = new Thickness(10, 7, 10, 7),
                Background = BgInput, Foreground = TextPrimary, CaretBrush = TextPrimary,
                BorderBrush = BorderSubtle, BorderThickness = new Thickness(1), VerticalContentAlignment = VerticalAlignment.Center
            };
            _urlBox.TextChanged += delegate
            {
                if (_isPaused) ClearPausedState();
                _loadedCollection = null;
                UpdatePlatformPill(_urlBox.Text);
                if (_playlistEntries.Count > 0)
                {
                    _playlistEntries.Clear();
                    _playlistCard.Visibility = Visibility.Collapsed;
                    UpdateSelectionCountLabel();
                }
            };
            Grid.SetColumn(_urlBox, 0);
            urlRow.Children.Add(_urlBox);

            var pasteBtn = CreateStyledButton("Paste", BtnSecondary, TextPrimary, 76, 36);
            pasteBtn.Margin = new Thickness(8, 0, 0, 0);
            pasteBtn.Click += delegate
            {
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        string pasted = Clipboard.GetText().Trim();
                        _urlBox.Text = pasted;
                        if (MediaMetadataClient.DetectPlatform(pasted) != SourcePlatform.Unknown) OnCheckInfoClicked(false);
                    }
                }
                catch { }
            };
            Grid.SetColumn(pasteBtn, 1);
            urlRow.Children.Add(pasteBtn);

            _checkBtn = CreateStyledButton("Check Info", AccentPrimary, MakeBrush(15, 23, 42), 96, 36);
            _checkBtn.Margin = new Thickness(8, 0, 0, 0);
            _checkBtn.Click += delegate { OnCheckInfoClicked(false); };
            Grid.SetColumn(_checkBtn, 2);
            urlRow.Children.Add(_checkBtn);
            urlStack.Children.Add(urlRow);

            _previewBadge = new TextBlock { Text = "Tip: Paste any YouTube or public Spotify link and click Download.", FontSize = 12, Foreground = TextMuted, Margin = new Thickness(0, 7, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            urlStack.Children.Add(_previewBadge);
            urlCard.Child = urlStack;
            Grid.SetRow(urlCard, 1);
            root.Children.Add(urlCard);

            _playlistCard = CreateCard();
            _playlistCard.Visibility = Visibility.Collapsed;
            var selStack = new StackPanel();
            var selHeader = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            selHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            selHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            selHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var selTitleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            selTitleStack.Children.Add(CreateSectionLabel("SELECT SONGS / VIDEOS & LIVE % PROGRESS"));
            _selectionCountLabel = new TextBlock { Text = "  (0 / 0 selected)", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = AccentPrimary, VerticalAlignment = VerticalAlignment.Center };
            selTitleStack.Children.Add(_selectionCountLabel);
            Grid.SetColumn(selTitleStack, 0);
            selHeader.Children.Add(selTitleStack);

            _selectAllBtn = CreateStyledButton("Select All", BtnSecondary, TextPrimary, 84, 26);
            _selectAllBtn.FontSize = 11;
            _selectAllBtn.Margin = new Thickness(6, 0, 0, 0);
            _selectAllBtn.Click += delegate { SetAllPlaylistItemsSelected(true); };
            Grid.SetColumn(_selectAllBtn, 1);
            selHeader.Children.Add(_selectAllBtn);

            _deselectAllBtn = CreateStyledButton("Deselect All", BtnSecondary, TextPrimary, 92, 26);
            _deselectAllBtn.FontSize = 11;
            _deselectAllBtn.Margin = new Thickness(6, 0, 0, 0);
            _deselectAllBtn.Click += delegate { SetAllPlaylistItemsSelected(false); };
            Grid.SetColumn(_deselectAllBtn, 2);
            selHeader.Children.Add(_deselectAllBtn);
            selStack.Children.Add(selHeader);

            _playlistItemsControl = new ItemsControl { ItemsSource = _playlistEntries, ItemTemplate = CreatePlaylistItemTemplate(), Padding = new Thickness(4) };
            var playlistScroll = new ScrollViewer { Height = 122, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Background = BgInput, Content = _playlistItemsControl };
            selStack.Children.Add(new Border { Background = BgInput, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = playlistScroll });
            _playlistCard.Child = selStack;
            Grid.SetRow(_playlistCard, 2);
            root.Children.Add(_playlistCard);

            var formatCard = CreateCard();
            var formatStack = new StackPanel();
            var modeGrid = new Grid();
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _audioTabBtn = CreateModeTab("Audio Only (MP3, M4A, WAV)");
            _audioTabBtn.Click += delegate { SwitchMode(MediaMode.Audio); };
            Grid.SetColumn(_audioTabBtn, 0);
            modeGrid.Children.Add(_audioTabBtn);

            _videoTabBtn = CreateModeTab("Video (MP4, MKV, WEBM)");
            _videoTabBtn.Click += delegate { SwitchMode(MediaMode.Video); };
            Grid.SetColumn(_videoTabBtn, 2);
            modeGrid.Children.Add(_videoTabBtn);

            _keypadTabBtn = CreateModeTab("Keypad Phone (3GP, 240p, AMR)");
            _keypadTabBtn.Click += delegate { SwitchMode(MediaMode.Keypad); };
            Grid.SetColumn(_keypadTabBtn, 4);
            modeGrid.Children.Add(_keypadTabBtn);
            formatStack.Children.Add(modeGrid);

            var comboGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            comboGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            comboGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            comboGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var fmtCol = new StackPanel();
            fmtCol.Children.Add(CreateSectionLabel("FORMAT"));
            _formatCombo = new ComboBox { Height = 34, FontSize = 13, Margin = new Thickness(0, 5, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
            _formatCombo.SelectionChanged += delegate { PopulateQualities(); };
            fmtCol.Children.Add(_formatCombo);
            Grid.SetColumn(fmtCol, 0);
            comboGrid.Children.Add(fmtCol);

            var qualCol = new StackPanel();
            qualCol.Children.Add(CreateSectionLabel("QUALITY"));
            _qualityCombo = new ComboBox { Height = 34, FontSize = 13, Margin = new Thickness(0, 5, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
            qualCol.Children.Add(_qualityCombo);
            Grid.SetColumn(qualCol, 2);
            comboGrid.Children.Add(qualCol);
            formatStack.Children.Add(comboGrid);

            var optPanel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            _fullPlaylistCheck = CreateCheckBox("Download full playlist (if link contains a playlist)", true);
            _subfolderCheck = CreateCheckBox("Save playlist in its own subfolder", true);
            _metadataCheck = CreateCheckBox("Embed cover art & metadata", true);
            _fullPlaylistCheck.Checked += delegate { _subfolderCheck.IsEnabled = true; };
            _fullPlaylistCheck.Unchecked += delegate { _subfolderCheck.IsEnabled = false; };
            optPanel.Children.Add(_fullPlaylistCheck);
            optPanel.Children.Add(_subfolderCheck);
            optPanel.Children.Add(_metadataCheck);
            formatStack.Children.Add(optPanel);
            formatCard.Child = formatStack;
            Grid.SetRow(formatCard, 3);
            root.Children.Add(formatCard);

            var actionCard = CreateCard();
            var actionStack = new StackPanel();
            var saveHeader = new Grid();
            saveHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            saveHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var saveLbl = CreateSectionLabel("SAVE FOLDER");
            saveLbl.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(saveLbl, 0);
            saveHeader.Children.Add(saveLbl);

            _autoFolderCheck = new CheckBox { Content = "Auto folder by format (MP3 / Video / Keypad Phone)", IsChecked = true, Foreground = TextMuted, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
            _autoFolderCheck.Checked += delegate { UpdateOutputFolderForSelection(); };
            _autoFolderCheck.Unchecked += delegate { if (!string.IsNullOrEmpty(_baseOutputDirectory)) { _updatingOutputBox = true; _outputDirBox.Text = _baseOutputDirectory; _updatingOutputBox = false; } };
            Grid.SetColumn(_autoFolderCheck, 1);
            saveHeader.Children.Add(_autoFolderCheck);
            actionStack.Children.Add(saveHeader);

            var folderRow = new Grid { Margin = new Thickness(0, 4, 0, 8) };
            folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _baseOutputDirectory = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "All In One Downloads");
            _outputDirBox = new TextBox { Text = _baseOutputDirectory, Height = 34, FontSize = 12.5, Padding = new Thickness(10, 6, 10, 6), Background = BgInput, Foreground = TextPrimary, CaretBrush = TextPrimary, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1), VerticalContentAlignment = VerticalAlignment.Center };
            _outputDirBox.TextChanged += delegate { if (_updatingOutputBox) return; string typed = (_outputDirBox.Text ?? string.Empty).Trim(); if (!string.IsNullOrEmpty(typed)) _baseOutputDirectory = StripAutoCategorySuffix(typed); };
            Grid.SetColumn(_outputDirBox, 0);
            folderRow.Children.Add(_outputDirBox);

            var browseBtn = CreateStyledButton("Browse...", BtnSecondary, TextPrimary, 86, 34);
            browseBtn.Margin = new Thickness(8, 0, 0, 0);
            browseBtn.Click += delegate { OnBrowseFolderClicked(); };
            Grid.SetColumn(browseBtn, 1);
            folderRow.Children.Add(browseBtn);

            var openFolderBtn = CreateStyledButton("Open", BtnSecondary, TextPrimary, 72, 34);
            openFolderBtn.Margin = new Thickness(8, 0, 0, 0);
            openFolderBtn.Click += delegate { OnOpenFolderClicked(); };
            Grid.SetColumn(openFolderBtn, 2);
            folderRow.Children.Add(openFolderBtn);
            actionStack.Children.Add(folderRow);

            var btnRow = new Grid();
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _downloadBtn = CreateStyledButton("1-Click Download Now", AccentIndigo, TextPrimary, double.NaN, 42);
            _downloadBtn.FontSize = 15;
            _downloadBtn.FontWeight = FontWeights.Bold;
            _downloadBtn.Click += delegate { OnDownloadClicked(); };
            Grid.SetColumn(_downloadBtn, 0);
            btnRow.Children.Add(_downloadBtn);

            _pauseBtn = CreateStyledButton("Pause", BtnSecondary, TextPrimary, 105, 42);
            _pauseBtn.FontSize = 13.5;
            _pauseBtn.IsEnabled = false;
            _pauseBtn.Click += delegate { OnPauseClicked(); };
            Grid.SetColumn(_pauseBtn, 2);
            btnRow.Children.Add(_pauseBtn);

            _stopBtn = CreateStyledButton("Stop", BtnSecondary, TextPrimary, 92, 42);
            _stopBtn.FontSize = 13.5;
            _stopBtn.IsEnabled = false;
            _stopBtn.Click += delegate
            {
                if (_engine.IsRunning) { _engine.Cancel(); AppendLog("Stopping download..."); }
                else if (_isPaused) { ClearPausedState(); _progressOverlayLabel.Text = "Stopped"; _statusLabel.Text = "Download stopped by user."; _metricsLabel.Text = "0.0%  |  Stopped"; SetStateBadge("STOPPED", YouTubeRed); AppendLog("=== Download stopped by user. ==="); }
            };
            Grid.SetColumn(_stopBtn, 4);
            btnRow.Children.Add(_stopBtn);
            actionStack.Children.Add(btnRow);
            actionCard.Child = actionStack;
            Grid.SetRow(actionCard, 4);
            root.Children.Add(actionCard);

            var progCard = CreateCard();
            progCard.Margin = new Thickness(0);
            var progGrid = new Grid();
            progGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            progGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            progGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            progGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var statusHeader = new Grid();
            statusHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            statusHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statusHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _stateBadgeText = new TextBlock { Text = "READY", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = MakeBrush(15, 23, 42) };
            _stateBadge = new Border { Background = TextMuted, CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 2, 7, 2), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Child = _stateBadgeText };
            Grid.SetColumn(_stateBadge, 0);
            statusHeader.Children.Add(_stateBadge);

            _statusLabel = new TextBlock { Text = "Ready to download from YouTube or Spotify.", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = TextPrimary, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(_statusLabel, 1);
            statusHeader.Children.Add(_statusLabel);

            _metricsLabel = new TextBlock { Text = "0.0%  |  --  |  ETA --", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = AccentPrimary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            Grid.SetColumn(_metricsLabel, 2);
            statusHeader.Children.Add(_metricsLabel);
            Grid.SetRow(statusHeader, 0);
            progGrid.Children.Add(statusHeader);

            var progWrap = new Grid { Margin = new Thickness(0, 8, 0, 10) };
            _progressBar = new ProgressBar { Minimum = 0, Maximum = 100, Value = 0, Height = 18, Background = BgInput, Foreground = AccentGreen, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1) };
            progWrap.Children.Add(_progressBar);
            _progressOverlayLabel = new TextBlock { Text = "0%", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            progWrap.Children.Add(_progressOverlayLabel);
            Grid.SetRow(progWrap, 1);
            progGrid.Children.Add(progWrap);

            var logHeader = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            logHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            logHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            logHeader.Children.Add(CreateSectionLabel("ACTIVITY LOG"));
            var clearBtn = new Button { Content = "Clear", Background = Brushes.Transparent, Foreground = TextMuted, BorderThickness = new Thickness(0), FontSize = 11.5, Cursor = System.Windows.Input.Cursors.Hand };
            clearBtn.Click += delegate { _logBox.Clear(); };
            Grid.SetColumn(clearBtn, 1);
            logHeader.Children.Add(clearBtn);
            Grid.SetRow(logHeader, 2);
            progGrid.Children.Add(logHeader);

            _logBox = new TextBox { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 76, Background = BgInput, Foreground = MakeBrush(203, 213, 225), BorderBrush = BorderSubtle, BorderThickness = new Thickness(1), FontFamily = new FontFamily("Consolas"), FontSize = 11.5, Padding = new Thickness(8) };
            Grid.SetRow(_logBox, 3);
            progGrid.Children.Add(_logBox);

            progCard.Child = progGrid;
            Grid.SetRow(progCard, 5);
            root.Children.Add(progCard);

            Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = root };
        }

        private void UpdatePlatformPill(string url)
        {
            SourcePlatform p = MediaMetadataClient.DetectPlatform(url);
            if (p == SourcePlatform.Spotify) { _platformPill.Background = SpotifyGreen; _platformPillText.Text = "SPOTIFY DETECTED"; }
            else if (p == SourcePlatform.YouTube) { _platformPill.Background = YouTubeRed; _platformPillText.Text = "YOUTUBE DETECTED"; }
            else { _platformPill.Background = AccentPrimary; _platformPillText.Text = "YOUTUBE / SPOTIFY"; }
        }

        private void SwitchMode(MediaMode mode)
        {
            if (_isPaused) ClearPausedState();
            _currentMode = mode;
            _audioTabBtn.IsChecked = (mode == MediaMode.Audio);
            _videoTabBtn.IsChecked = (mode == MediaMode.Video);
            _keypadTabBtn.IsChecked = (mode == MediaMode.Keypad);
            UpdateModeTabVisual(_audioTabBtn, mode == MediaMode.Audio);
            UpdateModeTabVisual(_videoTabBtn, mode == MediaMode.Video);
            UpdateModeTabVisual(_keypadTabBtn, mode == MediaMode.Keypad);
            List<FormatOption> formats = FormatCatalog.GetFormats(mode);
            _formatCombo.ItemsSource = formats;
            if (formats.Count > 0) _formatCombo.SelectedIndex = 0;
            PopulateQualities();
        }

        private void PopulateQualities()
        {
            var fmt = _formatCombo.SelectedItem as FormatOption;
            List<QualityOption> qualities = FormatCatalog.GetQualities(fmt);
            _qualityCombo.ItemsSource = qualities;
            if (qualities.Count > 0) _qualityCombo.SelectedIndex = 0;
            UpdateOutputFolderForSelection();
        }

        private void UpdateOutputFolderForSelection()
        {
            if (_outputDirBox == null || string.IsNullOrEmpty(_baseOutputDirectory)) return;
            if (_autoFolderCheck != null && _autoFolderCheck.IsChecked != true) return;
            var fmt = _formatCombo != null ? _formatCombo.SelectedItem as FormatOption : null;
            string category = GetCategoryFolderName(_currentMode, fmt);
            _updatingOutputBox = true;
            _outputDirBox.Text = System.IO.Path.Combine(_baseOutputDirectory, category);
            _updatingOutputBox = false;
        }

        private static string GetCategoryFolderName(MediaMode mode, FormatOption fmt)
        {
            if (mode == MediaMode.Video) return "Video";
            if (mode == MediaMode.Keypad) return "Keypad Phone";
            if (fmt != null && !string.IsNullOrEmpty(fmt.Id) && fmt.Id != "mp3") return fmt.Id.ToUpperInvariant();
            return "MP3";
        }

        private static string StripAutoCategorySuffix(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return path;
            string trimmed = path.Trim().TrimEnd('\\', '/');
            if (string.IsNullOrEmpty(trimmed)) return path;
            string leaf = System.IO.Path.GetFileName(trimmed);
            foreach (string cat in AutoCategoryFolders)
            {
                if (string.Equals(leaf, cat, StringComparison.OrdinalIgnoreCase))
                {
                    string parent = System.IO.Path.GetDirectoryName(trimmed);
                    if (!string.IsNullOrEmpty(parent)) return parent;
                }
            }
            return trimmed;
        }

        private void RefreshToolStatus()
        {
            ToolPaths tools = DownloadEngine.LocateTools();
            if (tools.HasYtDlp && tools.HasFfmpeg && tools.HasDeno) { _toolStatusLabel.Text = "Engine: Ready (yt-dlp + FFmpeg + Deno)"; _toolStatusLabel.Foreground = AccentGreen; }
            else if (tools.HasYtDlp && tools.HasFfmpeg) { _toolStatusLabel.Text = "Engine: yt-dlp + FFmpeg Ready"; _toolStatusLabel.Foreground = AccentGreen; }
            else if (tools.HasYtDlp) { _toolStatusLabel.Text = "FFmpeg missing (MP3/1080p/3GP needs FFmpeg)"; _toolStatusLabel.Foreground = AccentAmber; }
            else { _toolStatusLabel.Text = "yt-dlp.exe missing in tools\\"; _toolStatusLabel.Foreground = YouTubeRed; }
        }

        private void WireEngineEvents()
        {
            _engine.LogReceived += delegate(string line) { Dispatcher.BeginInvoke(new Action(delegate { AppendLog(line); })); };
            _engine.ProgressChanged += delegate(DownloadProgressInfo info)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _progressBar.IsIndeterminate = info.IsIndeterminate;
                    if (!info.IsIndeterminate) { _progressBar.Value = info.Percent; _progressOverlayLabel.Text = string.Format("{0:0.0}%", info.Percent); }
                    else { _progressOverlayLabel.Text = info.Speed ?? "Working..."; }
                    _statusLabel.Text = info.StatusText;
                    _metricsLabel.Text = (!string.IsNullOrEmpty(info.DownloadedSize) && !string.IsNullOrEmpty(info.TotalSize))
                        ? string.Format("{0:0.0}%  |  {1} / {2}  |  {3}  |  ETA {4}", info.Percent, info.DownloadedSize, info.TotalSize, info.Speed ?? "--", info.Eta ?? "--")
                        : string.Format("{0:0.0}%  |  {1}  |  ETA {2}", info.Percent, info.Speed ?? "--", info.Eta ?? "--");

                    if (_activeOrPausedRequest != null && _activeOrPausedRequest.ItemsToDownload != null && info.ListIndex >= 0 && info.ListIndex < _activeOrPausedRequest.ItemsToDownload.Count)
                    {
                        PlaylistItemEntry entry = _activeOrPausedRequest.ItemsToDownload[info.ListIndex];
                        entry.ProgressValue = info.IsIndeterminate && info.ItemBadgeKind == "downloading" ? 5 : info.Percent;
                        entry.ProgressText = info.ItemBadgeText ?? string.Empty;
                        entry.ProgressBrush = ResolveItemBrush(info.ItemBadgeKind);
                    }
                }));
            };

            _engine.DownloadCompleted += delegate(bool success, string message)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _progressBar.IsIndeterminate = false;
                    RefreshToolStatus();
                    _statusLabel.Text = message;

                    if (_engine.WasPaused)
                    {
                        _isPaused = true; SetPausedUiState();
                        _progressOverlayLabel.Text = string.Format("Paused ({0:0.0}%)", _progressBar.Value);
                        _metricsLabel.Text = string.Format("{0:0.0}%  |  Paused", _progressBar.Value);
                        SetStateBadge("PAUSED", AccentAmber); AppendLog("=== " + message + " ===");
                        return;
                    }

                    _isPaused = false; _activeOrPausedRequest = null; SetRunningState(false);
                    if (success)
                    {
                        _progressBar.Value = 100;
                        if (message.IndexOf("skipped", StringComparison.OrdinalIgnoreCase) >= 0) { _progressOverlayLabel.Text = "Finished (Some Skipped)"; _metricsLabel.Text = "100%  |  Partial"; SetStateBadge("DONE", AccentAmber); }
                        else { _progressOverlayLabel.Text = "100% Completed"; _metricsLabel.Text = "100%  |  Done"; SetStateBadge("DONE", AccentGreen); }
                    }
                    else { _progressOverlayLabel.Text = "Stopped"; SetStateBadge("STOPPED", YouTubeRed); }
                    AppendLog("=== " + message + " ===");
                }));
            };
        }

        private static Brush ResolveItemBrush(string kind)
        {
            if (kind == "done") return AccentGreen;
            if (kind == "converting" || kind == "paused") return AccentAmber;
            if (kind == "failed") return YouTubeRed;
            if (kind == "downloading") return AccentPrimary;
            return TextMuted;
        }

        private void OnCheckInfoClicked(bool startDownloadAfter)
        {
            string url = (_urlBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(url)) { MessageBox.Show("Please paste a YouTube or public Spotify link first.", "No Link", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            if (MediaMetadataClient.DetectPlatform(url) == SourcePlatform.Unknown) { MessageBox.Show("Please enter a valid YouTube or Spotify link.", "Unsupported Link", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

            bool allowPlaylist = _fullPlaylistCheck.IsChecked == true;
            ToolPaths tools = DownloadEngine.LocateTools();
            _checkBtn.IsEnabled = false;
            if (startDownloadAfter) _downloadBtn.IsEnabled = false;
            _previewBadge.Text = "Reading playlist / track info...";
            _previewBadge.Foreground = AccentPrimary;

            var t = new Thread(delegate()
            {
                try
                {
                    CollectionInfo info = MediaMetadataClient.FetchCollection(url, allowPlaylist, tools.YtDlpPath);
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _checkBtn.IsEnabled = true;
                        if (startDownloadAfter) _downloadBtn.IsEnabled = true;
                        _loadedCollection = info;
                        _playlistEntries.Clear();
                        foreach (PlaylistItemEntry entry in info.Items)
                        {
                            entry.PropertyChanged += delegate(object s, PropertyChangedEventArgs ev) { if (ev.PropertyName == "IsSelected") UpdateSelectionCountLabel(); };
                            _playlistEntries.Add(entry);
                        }
                        if (_playlistEntries.Count > 0) _playlistCard.Visibility = Visibility.Visible;
                        UpdateSelectionCountLabel();

                        string pn = info.Platform == SourcePlatform.Spotify ? "Spotify" : "YouTube";
                        if (info.IsCollection)
                        {
                            _previewBadge.Text = string.Format("{0} {1}: \"{2}\" — {3} songs/videos found", pn, info.EntityType == "album" ? "Album" : "Playlist", info.Title, info.Items.Count);
                            _statusLabel.Text = string.Format("Loaded {0} items. Uncheck any you don't want, then click Download.", info.Items.Count);
                            AppendLog(string.Format("=== Loaded {0} {1}: {2} ({3} items) ===", pn, info.EntityType, info.Title, info.Items.Count));
                        }
                        else
                        {
                            _previewBadge.Text = string.Format("{0}: \"{1}\"", pn, info.Items[0].DisplayTitle);
                            _statusLabel.Text = "Ready. Click Download to start.";
                            AppendLog(string.Format("=== Loaded {0}: {1} ===", pn, info.Items[0].DisplayTitle));
                        }
                        _previewBadge.Foreground = AccentGreen;
                        if (startDownloadAfter) StartDownloadFromLoadedItems();
                    }));
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _checkBtn.IsEnabled = true;
                        if (startDownloadAfter) _downloadBtn.IsEnabled = true;
                        _previewBadge.Text = "Could not load link: " + ex.Message;
                        _previewBadge.Foreground = AccentAmber;
                        if (startDownloadAfter) MessageBox.Show(ex.Message, "Link Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }));
                }
            });
            t.IsBackground = true; t.Start();
        }

        private void OnDownloadClicked()
        {
            if (_isPaused && _activeOrPausedRequest != null) { OnResumeClicked(); return; }
            string url = (_urlBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(url)) { MessageBox.Show("Please paste a YouTube or Spotify URL first.", "URL Required", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            if (MediaMetadataClient.DetectPlatform(url) == SourcePlatform.Unknown) { MessageBox.Show("Please enter a valid YouTube or Spotify URL.", "Unsupported URL", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            if (_loadedCollection == null || _playlistEntries.Count == 0) { OnCheckInfoClicked(true); return; }
            StartDownloadFromLoadedItems();
        }

        private void StartDownloadFromLoadedItems()
        {
            string outDir = (_outputDirBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(outDir)) { MessageBox.Show("Please choose a save folder.", "Folder Required", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var fmt = _formatCombo.SelectedItem as FormatOption;
            var qual = _qualityCombo.SelectedItem as QualityOption;
            if (fmt == null || qual == null) { MessageBox.Show("Please select a format and quality.", "Format Required", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

            var chosenItems = new List<PlaylistItemEntry>();
            foreach (PlaylistItemEntry entry in _playlistEntries)
            {
                if (entry.IsSelected) { entry.ProgressValue = 0; entry.ProgressText = "Waiting"; entry.ProgressBrush = TextMuted; chosenItems.Add(entry); }
                else { entry.ProgressValue = 0; entry.ProgressText = string.Empty; }
            }
            if (chosenItems.Count == 0) { MessageBox.Show("Please select at least 1 song/video from the list.", "Nothing Selected", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

            var req = new DownloadRequest
            {
                Platform = _loadedCollection != null ? _loadedCollection.Platform : SourcePlatform.Unknown,
                Url = (_urlBox.Text ?? string.Empty).Trim(),
                PlaylistTitle = _loadedCollection != null ? _loadedCollection.Title : "Downloads",
                IsCollection = _loadedCollection != null && _loadedCollection.IsCollection,
                OutputDirectory = outDir, Format = fmt, Quality = qual,
                CreatePlaylistSubfolder = _subfolderCheck.IsChecked == true,
                EmbedMetadataAndThumbnail = _metadataCheck.IsChecked == true,
                ItemsToDownload = chosenItems, ResumeStartListIndex = 0
            };

            try
            {
                _isPaused = false; _activeOrPausedRequest = req;
                _progressBar.Value = 0; _progressBar.IsIndeterminate = true; _progressOverlayLabel.Text = "Starting...";
                _statusLabel.Text = string.Format("Starting download ({0} item(s))...", chosenItems.Count);
                _metricsLabel.Text = "Connecting...  |  Please wait";
                SetStateBadge("DOWNLOADING", AccentPrimary); SetRunningState(true);
                _engine.StartDownload(req);
            }
            catch (Exception ex)
            {
                _activeOrPausedRequest = null; _progressBar.IsIndeterminate = false; _progressOverlayLabel.Text = "Error";
                SetStateBadge("ERROR", YouTubeRed); SetRunningState(false);
                MessageBox.Show(ex.Message, "Cannot Start Download", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnPauseClicked()
        {
            if (_engine.IsRunning)
            {
                _pauseBtn.IsEnabled = false; _pauseBtn.Content = "Pausing...";
                _statusLabel.Text = "Pausing download...";
                AppendLog("Pausing download (progress preserved for Resume)...");
                _engine.Pause();
            }
        }

        private void OnResumeClicked()
        {
            if (_activeOrPausedRequest == null) return;
            _activeOrPausedRequest.ResumeStartListIndex = _engine.LastActiveListIndex;
            try
            {
                _isPaused = false; _progressBar.IsIndeterminate = true; _progressOverlayLabel.Text = "Resuming...";
                _statusLabel.Text = string.Format("Resuming from item {0} of {1}...", _activeOrPausedRequest.ResumeStartListIndex + 1, _activeOrPausedRequest.ItemsToDownload.Count);
                _metricsLabel.Text = "Resuming...  |  Please wait";
                SetStateBadge("DOWNLOADING", AccentPrimary); SetRunningState(true);
                AppendLog("=== Resuming download ===");
                _engine.StartDownload(_activeOrPausedRequest);
            }
            catch (Exception ex)
            {
                _progressBar.IsIndeterminate = false; SetStateBadge("ERROR", YouTubeRed); SetRunningState(false);
                MessageBox.Show(ex.Message, "Cannot Resume Download", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ClearPausedState() { _isPaused = false; _activeOrPausedRequest = null; SetRunningState(false); }

        private void OnUpdateEngineClicked()
        {
            try { _progressBar.Value = 0; _progressBar.IsIndeterminate = true; _progressOverlayLabel.Text = "Updating engine..."; _statusLabel.Text = "Checking for yt-dlp updates..."; SetStateBadge("UPDATING", AccentPrimary); SetRunningState(true); _engine.UpdateYtDlp(); }
            catch (Exception ex) { _progressBar.IsIndeterminate = false; SetStateBadge("ERROR", YouTubeRed); SetRunningState(false); MessageBox.Show(ex.Message, "Update Failed", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void OnBrowseFolderClicked()
        {
            using (var dlg = new WinForms.FolderBrowserDialog())
            {
                dlg.Description = "Select folder where playlists and songs will be saved";
                if (Directory.Exists(_outputDirBox.Text)) dlg.SelectedPath = _outputDirBox.Text;
                if (dlg.ShowDialog() == WinForms.DialogResult.OK)
                {
                    _baseOutputDirectory = StripAutoCategorySuffix(dlg.SelectedPath);
                    if (_autoFolderCheck != null && _autoFolderCheck.IsChecked == true) UpdateOutputFolderForSelection();
                    else { _updatingOutputBox = true; _outputDirBox.Text = dlg.SelectedPath; _updatingOutputBox = false; }
                }
            }
        }

        private void OnOpenFolderClicked()
        {
            string dir = (_outputDirBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(dir)) return;
            try { if (!Directory.Exists(dir)) Directory.CreateDirectory(dir); Process.Start("explorer.exe", dir); }
            catch (Exception ex) { MessageBox.Show("Unable to open folder: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void SetRunningState(bool running)
        {
            _downloadBtn.IsEnabled = !running;
            _downloadBtn.Content = running ? "Downloading... (See Live % Above & Below)" : "1-Click Download Now";
            _downloadBtn.Background = AccentIndigo; _downloadBtn.Foreground = TextPrimary;
            _pauseBtn.IsEnabled = running; _pauseBtn.Content = "Pause";
            _pauseBtn.Background = running ? AccentAmber : BtnSecondary;
            _pauseBtn.Foreground = running ? MakeBrush(15, 23, 42) : TextPrimary;
            _stopBtn.IsEnabled = running; _updateBtn.IsEnabled = !running; _checkBtn.IsEnabled = !running;
            _audioTabBtn.IsEnabled = !running; _videoTabBtn.IsEnabled = !running; _keypadTabBtn.IsEnabled = !running;
            _formatCombo.IsEnabled = !running; _qualityCombo.IsEnabled = !running; _fullPlaylistCheck.IsEnabled = !running;
            _autoFolderCheck.IsEnabled = !running; _outputDirBox.IsEnabled = !running;
            _selectAllBtn.IsEnabled = !running; _deselectAllBtn.IsEnabled = !running;
            _playlistItemsControl.IsHitTestVisible = !running;
        }

        private void SetPausedUiState()
        {
            _downloadBtn.IsEnabled = true; _downloadBtn.Content = "Resume Download";
            _downloadBtn.Background = AccentGreen; _downloadBtn.Foreground = MakeBrush(15, 23, 42);
            _pauseBtn.IsEnabled = false; _pauseBtn.Content = "Pause"; _pauseBtn.Background = BtnSecondary; _pauseBtn.Foreground = TextPrimary;
            _stopBtn.IsEnabled = true; _updateBtn.IsEnabled = true; _checkBtn.IsEnabled = true;
            _audioTabBtn.IsEnabled = true; _videoTabBtn.IsEnabled = true; _keypadTabBtn.IsEnabled = true;
            _formatCombo.IsEnabled = true; _qualityCombo.IsEnabled = true; _fullPlaylistCheck.IsEnabled = true;
            _autoFolderCheck.IsEnabled = true; _outputDirBox.IsEnabled = true;
            _selectAllBtn.IsEnabled = true; _deselectAllBtn.IsEnabled = true;
            _playlistItemsControl.IsHitTestVisible = true;
        }

        private void SetStateBadge(string text, Brush bg) { _stateBadgeText.Text = text; _stateBadge.Background = bg; }
        private void SetAllPlaylistItemsSelected(bool selected) { foreach (PlaylistItemEntry e in _playlistEntries) e.IsSelected = selected; UpdateSelectionCountLabel(); }
        private void UpdateSelectionCountLabel() { int s = 0; foreach (PlaylistItemEntry e in _playlistEntries) if (e.IsSelected) s++; _selectionCountLabel.Text = string.Format("  ({0} / {1} selected)", s, _playlistEntries.Count); }

        private void TryLoadWindowIcon()
        {
            try
            {
                string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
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

        private void AppendLog(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            if (_logBox.Text.Length > 40000) _logBox.Text = _logBox.Text.Substring(_logBox.Text.Length - 20000);
            _logBox.AppendText(line + Environment.NewLine);
            _logBox.ScrollToEnd();
        }

        private static Border CreateHeaderLogo()
        {
            var grad = new LinearGradientBrush(Color.FromRgb(99, 102, 241), Color.FromRgb(6, 182, 212), 45.0); grad.Freeze();
            var logoBox = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(10), Background = grad, BorderBrush = MakeBrush(165, 243, 252), BorderThickness = new Thickness(1) };
            var canvas = new Canvas { Width = 40, Height = 40 };
            canvas.Children.Add(new System.Windows.Shapes.Path { Fill = Brushes.White, Data = Geometry.Parse("M 11,9 L 21,15.5 L 11,22 Z") });
            canvas.Children.Add(new System.Windows.Shapes.Path { Stroke = Brushes.White, StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Data = Geometry.Parse("M 23,11 Q 27,15.5 23,20 M 26.5,8.5 Q 32,15.5 26.5,22.5") });
            canvas.Children.Add(new System.Windows.Shapes.Path { Fill = Brushes.White, Data = Geometry.Parse("M 15,26 L 25,26 L 20,30 Z M 11,31.5 L 29,31.5 L 29,34 L 11,34 Z") });
            logoBox.Child = canvas;
            return logoBox;
        }

        private static DataTemplate CreatePlaylistItemTemplate()
        {
            var template = new DataTemplate(typeof(PlaylistItemEntry));
            var gridFactory = new FrameworkElementFactory(typeof(Grid));
            gridFactory.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 2, 6, 2));
            foreach (var w in new GridLength[] { GridLength.Auto, new GridLength(32), new GridLength(1, GridUnitType.Star), GridLength.Auto, new GridLength(76) })
            {
                var col = new FrameworkElementFactory(typeof(ColumnDefinition));
                col.SetValue(ColumnDefinition.WidthProperty, w);
                gridFactory.AppendChild(col);
            }

            var checkFactory = new FrameworkElementFactory(typeof(CheckBox));
            checkFactory.SetValue(Grid.ColumnProperty, 0); checkFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); checkFactory.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
            checkFactory.SetBinding(ToggleButton.IsCheckedProperty, new Binding("IsSelected") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            gridFactory.AppendChild(checkFactory);

            var idxFactory = new FrameworkElementFactory(typeof(TextBlock));
            idxFactory.SetValue(Grid.ColumnProperty, 1); idxFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); idxFactory.SetValue(TextBlock.ForegroundProperty, AccentPrimary); idxFactory.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold); idxFactory.SetValue(TextBlock.FontSizeProperty, 12.0);
            idxFactory.SetBinding(TextBlock.TextProperty, new Binding("DisplayIndex"));
            gridFactory.AppendChild(idxFactory);

            var titleFactory = new FrameworkElementFactory(typeof(TextBlock));
            titleFactory.SetValue(Grid.ColumnProperty, 2); titleFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); titleFactory.SetValue(TextBlock.ForegroundProperty, TextPrimary); titleFactory.SetValue(TextBlock.FontSizeProperty, 12.5); titleFactory.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            titleFactory.SetBinding(TextBlock.TextProperty, new Binding("DisplayTitle"));
            gridFactory.AppendChild(titleFactory);

            var durFactory = new FrameworkElementFactory(typeof(TextBlock));
            durFactory.SetValue(Grid.ColumnProperty, 3); durFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); durFactory.SetValue(FrameworkElement.MarginProperty, new Thickness(8, 0, 8, 0)); durFactory.SetValue(TextBlock.ForegroundProperty, TextMuted); durFactory.SetValue(TextBlock.FontSizeProperty, 11.5);
            durFactory.SetBinding(TextBlock.TextProperty, new Binding("Duration"));
            gridFactory.AppendChild(durFactory);

            var progBoxFactory = new FrameworkElementFactory(typeof(Grid));
            progBoxFactory.SetValue(Grid.ColumnProperty, 4); progBoxFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            var miniBarFactory = new FrameworkElementFactory(typeof(ProgressBar));
            miniBarFactory.SetValue(RangeBase.MinimumProperty, 0.0); miniBarFactory.SetValue(RangeBase.MaximumProperty, 100.0); miniBarFactory.SetValue(FrameworkElement.HeightProperty, 16.0);
            miniBarFactory.SetValue(Control.BackgroundProperty, MakeBrush(30, 41, 59)); miniBarFactory.SetValue(Control.BorderBrushProperty, BorderSubtle); miniBarFactory.SetValue(Control.BorderThicknessProperty, new Thickness(1));
            miniBarFactory.SetBinding(RangeBase.ValueProperty, new Binding("ProgressValue"));
            miniBarFactory.SetBinding(Control.ForegroundProperty, new Binding("ProgressBrush"));
            progBoxFactory.AppendChild(miniBarFactory);

            var miniTextFactory = new FrameworkElementFactory(typeof(TextBlock));
            miniTextFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center); miniTextFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); miniTextFactory.SetValue(TextBlock.ForegroundProperty, TextPrimary); miniTextFactory.SetValue(TextBlock.FontSizeProperty, 10.0); miniTextFactory.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
            miniTextFactory.SetBinding(TextBlock.TextProperty, new Binding("ProgressText"));
            progBoxFactory.AppendChild(miniTextFactory);

            gridFactory.AppendChild(progBoxFactory);
            template.VisualTree = gridFactory;
            return template;
        }

        private static Border CreateCard() { return new Border { Background = BgCard, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(11), Margin = new Thickness(0, 0, 0, 8) }; }
        private static TextBlock CreateSectionLabel(string text) { return new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = TextMuted }; }
        private static CheckBox CreateCheckBox(string label, bool isChecked) { return new CheckBox { Content = label, IsChecked = isChecked, Foreground = TextPrimary, FontSize = 12.5, Margin = new Thickness(0, 0, 18, 4), VerticalContentAlignment = VerticalAlignment.Center }; }

        private static ToggleButton CreateModeTab(string text)
        {
            var btn = new ToggleButton { Content = text, Height = 36, FontSize = 13, FontWeight = FontWeights.SemiBold, BorderThickness = new Thickness(1), Cursor = System.Windows.Input.Cursors.Hand };
            btn.Template = CreateRoundedTemplate(6);
            return btn;
        }

        private static void UpdateModeTabVisual(ToggleButton btn, bool active)
        {
            if (active) { btn.Background = AccentPrimary; btn.Foreground = MakeBrush(15, 23, 42); btn.BorderBrush = AccentPrimary; }
            else { btn.Background = BgInput; btn.Foreground = TextMuted; btn.BorderBrush = BorderSubtle; }
        }

        private static Button CreateStyledButton(string text, Brush bg, Brush fg, double width, double height)
        {
            var btn = new Button { Content = text, Background = bg, Foreground = fg, Height = height, BorderThickness = new Thickness(0), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Cursor = System.Windows.Input.Cursors.Hand, Padding = new Thickness(12, 0, 12, 0) };
            if (!double.IsNaN(width)) btn.Width = width;
            btn.Template = CreateRoundedTemplate(6);
            return btn;
        }

        private static ControlTemplate CreateRoundedTemplate(double radius)
        {
            var template = new ControlTemplate(typeof(ButtonBase));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentFactory);
            template.VisualTree = borderFactory;
            var disabledTrigger = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabledTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45));
            template.Triggers.Add(disabledTrigger);
            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.88));
            template.Triggers.Add(hoverTrigger);
            return template;
        }

        private static Brush MakeBrush(byte r, byte g, byte b) { var brush = new SolidColorBrush(Color.FromRgb(r, g, b)); brush.Freeze(); return brush; }
    }
}
