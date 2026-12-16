using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Windows.Media;

namespace AllInOneDownloader
{
    public enum SourcePlatform { Unknown, YouTube, Spotify }
    public enum MediaMode { Audio, Video, Keypad }

    public sealed class FormatOption
    {
        public string Id { get; private set; }
        public string DisplayName { get; private set; }
        public MediaMode Mode { get; private set; }
        public bool SupportsThumbnail { get; private set; }
        public bool SupportsMetadata { get; private set; }
        public bool RequiresKeypadTranscode { get; private set; }
        public string OutputExtension { get; private set; }

        public FormatOption(string id, string displayName, MediaMode mode, bool supportsThumbnail, bool supportsMetadata, string outputExtension)
            : this(id, displayName, mode, supportsThumbnail, supportsMetadata, false, outputExtension) { }

        public FormatOption(string id, string displayName, MediaMode mode, bool supportsThumbnail, bool supportsMetadata, bool requiresKeypadTranscode, string outputExtension)
        {
            Id = id;
            DisplayName = displayName;
            Mode = mode;
            SupportsThumbnail = supportsThumbnail;
            SupportsMetadata = supportsMetadata;
            RequiresKeypadTranscode = requiresKeypadTranscode;
            OutputExtension = outputExtension;
        }

        public override string ToString() { return DisplayName; }
    }

    public sealed class QualityOption
    {
        public string Id { get; private set; }
        public string DisplayName { get; private set; }
        public QualityOption(string id, string displayName) { Id = id; DisplayName = displayName; }
        public override string ToString() { return DisplayName; }
    }

    public sealed class PlaylistItemEntry : INotifyPropertyChanged
    {
        private bool _isSelected = true;
        private string _progressText = string.Empty;
        private double _progressValue;
        private Brush _progressBrush = DefaultMutedBrush;
        private static readonly Brush DefaultMutedBrush = CreateFrozenBrush(148, 163, 184);

        public int Index { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string DirectUrl { get; set; }
        public string Duration { get; set; }

        public bool IsSelected
        {
            get { return _isSelected; }
            set { if (_isSelected != value) { _isSelected = value; Notify("IsSelected"); } }
        }

        public string ProgressText
        {
            get { return _progressText; }
            set { string next = value ?? string.Empty; if (_progressText != next) { _progressText = next; Notify("ProgressText"); } }
        }

        public double ProgressValue
        {
            get { return _progressValue; }
            set { if (Math.Abs(_progressValue - value) > 0.05) { _progressValue = value; Notify("ProgressValue"); } }
        }

        public Brush ProgressBrush
        {
            get { return _progressBrush; }
            set { if (_progressBrush != value) { _progressBrush = value; Notify("ProgressBrush"); } }
        }

        public string DisplayIndex { get { return string.Format("{0:00}.", Index); } }

        public string DisplayTitle
        {
            get { return !string.IsNullOrEmpty(Artist) ? string.Format("{0} — {1}", Title, Artist) : (Title ?? string.Empty); }
        }

        public string ResolveTargetUrlOrSearch(MediaMode mode)
        {
            if (!string.IsNullOrEmpty(DirectUrl)) return DirectUrl;
            string baseText = string.IsNullOrEmpty(Artist) ? Title : (Title + " " + Artist);
            return (mode == MediaMode.Video || mode == MediaMode.Keypad)
                ? "ytsearch1:" + baseText + " official video"
                : "ytsearch1:" + baseText + " official audio";
        }

        private void Notify(string propName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propName));
        }

        private static Brush CreateFrozenBrush(byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromRgb(r, g, b));
            br.Freeze();
            return br;
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }

    public sealed class CollectionInfo
    {
        public SourcePlatform Platform { get; set; }
        public string EntityType { get; set; }
        public string Title { get; set; }
        public bool IsCollection { get; set; }
        public List<PlaylistItemEntry> Items { get; set; }
        public CollectionInfo() { Items = new List<PlaylistItemEntry>(); }
    }

    public sealed class DownloadRequest
    {
        public SourcePlatform Platform { get; set; }
        public string Url { get; set; }
        public string PlaylistTitle { get; set; }
        public bool IsCollection { get; set; }
        public string OutputDirectory { get; set; }
        public FormatOption Format { get; set; }
        public QualityOption Quality { get; set; }
        public bool CreatePlaylistSubfolder { get; set; }
        public bool EmbedMetadataAndThumbnail { get; set; }
        public List<PlaylistItemEntry> ItemsToDownload { get; set; }
        public int ResumeStartListIndex { get; set; }
    }

    public sealed class DownloadProgressInfo
    {
        public int ListIndex { get; set; }
        public double Percent { get; set; }
        public bool IsIndeterminate { get; set; }
        public string DownloadedSize { get; set; }
        public string TotalSize { get; set; }
        public string Speed { get; set; }
        public string Eta { get; set; }
        public int CurrentItem { get; set; }
        public int TotalItems { get; set; }
        public string CurrentTitle { get; set; }
        public string StatusText { get; set; }
        public string ItemBadgeText { get; set; }
        public string ItemBadgeKind { get; set; }
    }

    public static class FormatCatalog
    {
        public static List<FormatOption> GetFormats(MediaMode mode)
        {
            var list = new List<FormatOption>();
            if (mode == MediaMode.Audio)
            {
                list.Add(new FormatOption("mp3", "MP3 (Universal Audio)", MediaMode.Audio, true, true, ".mp3"));
                list.Add(new FormatOption("m4a", "M4A / AAC (Apple & Mobile)", MediaMode.Audio, true, true, ".m4a"));
                list.Add(new FormatOption("opus", "OPUS (Compact High Quality)", MediaMode.Audio, true, true, ".opus"));
                list.Add(new FormatOption("flac", "FLAC (Lossless Audio)", MediaMode.Audio, true, true, ".flac"));
                list.Add(new FormatOption("wav", "WAV (Uncompressed PCM)", MediaMode.Audio, false, true, ".wav"));
            }
            else if (mode == MediaMode.Keypad)
            {
                list.Add(new FormatOption("3gp", "3GP Video (Nokia / Itel / Classic Keypad)", MediaMode.Keypad, false, false, true, ".3gp"));
                list.Add(new FormatOption("kp_mp4", "MP4 Video (JioPhone / Nokia 4G / KaiOS)", MediaMode.Keypad, false, true, true, ".mp4"));
                list.Add(new FormatOption("kp_mp3", "MP3 Audio (Small Size for Keypad)", MediaMode.Keypad, false, true, false, ".mp3"));
                list.Add(new FormatOption("amr", "AMR Audio (Ultra Tiny Basic Phone)", MediaMode.Keypad, false, false, true, ".amr"));
            }
            else
            {
                list.Add(new FormatOption("mp4", "MP4 (Best Compatibility)", MediaMode.Video, true, true, ".mp4"));
                list.Add(new FormatOption("mkv", "MKV (Matroska Container)", MediaMode.Video, true, true, ".mkv"));
                list.Add(new FormatOption("webm", "WEBM (Native Web Stream)", MediaMode.Video, false, true, ".webm"));
            }
            return list;
        }

        public static List<QualityOption> GetQualities(FormatOption format)
        {
            var list = new List<QualityOption>();
            if (format == null) return list;

            if (format.Mode == MediaMode.Audio)
            {
                if (format.Id == "wav" || format.Id == "flac") list.Add(new QualityOption("0", "Best Lossless Quality"));
                else if (format.Id == "opus")
                {
                    list.Add(new QualityOption("0", "Best Available"));
                    list.Add(new QualityOption("160K", "High (160 kbps)"));
                    list.Add(new QualityOption("128K", "Standard (128 kbps)"));
                }
                else
                {
                    list.Add(new QualityOption("320K", "Best (320 kbps)"));
                    list.Add(new QualityOption("192K", "High (192 kbps)"));
                    list.Add(new QualityOption("128K", "Standard (128 kbps)"));
                }
            }
            else if (format.Mode == MediaMode.Keypad)
            {
                if (format.Id == "3gp")
                {
                    list.Add(new QualityOption("3gp_240p", "240p (320x240 MPEG4 + AAC - Recommended)"));
                    list.Add(new QualityOption("3gp_144p", "144p (176x144 H.263 + AMR - Ultra Compatible)"));
                }
                else if (format.Id == "kp_mp4")
                {
                    list.Add(new QualityOption("kp_mp4_240p", "240p (Baseline H.264 - Smooth Playback)"));
                    list.Add(new QualityOption("kp_mp4_360p", "360p (Baseline H.264 - Higher Clarity)"));
                }
                else if (format.Id == "kp_mp3")
                {
                    list.Add(new QualityOption("64K", "64 kbps (Ultra Small File)"));
                    list.Add(new QualityOption("96K", "96 kbps (Clear & Compact)"));
                    list.Add(new QualityOption("128K", "128 kbps (Standard)"));
                }
                else list.Add(new QualityOption("amr_12k", "12.2 kbps (Ultra Small Voice/Music)"));
            }
            else
            {
                list.Add(new QualityOption("best", "Best Available (Up to 4K/8K)"));
                list.Add(new QualityOption("2160", "2160p (4K Ultra HD)"));
                list.Add(new QualityOption("1440", "1440p (2K QHD)"));
                list.Add(new QualityOption("1080", "1080p (Full HD)"));
                list.Add(new QualityOption("720", "720p (HD)"));
                list.Add(new QualityOption("480", "480p (SD)"));
                list.Add(new QualityOption("360", "360p (Low Data)"));
            }
            return list;
        }
    }

    public static class DownloadArgumentBuilder
    {
        public static string BuildTrackArguments(DownloadRequest req, PlaylistItemEntry item, string baseTargetPathNoExt, string ffmpegDir, string denoPath)
        {
            var args = new List<string>();
            args.Add("--newline");
            args.Add("--no-warnings");
            args.Add("--no-playlist");
            args.Add("--continue");
            args.Add("--no-overwrites");
            args.Add("--windows-filenames");
            args.Add("--encoding");
            args.Add("utf-8");
            args.Add("--retries"); args.Add("10");
            args.Add("--fragment-retries"); args.Add("10");
            args.Add("--extractor-retries"); args.Add("5");
            args.Add("--retry-sleep"); args.Add("2");
            args.Add("--socket-timeout"); args.Add("20");

            if (!string.IsNullOrEmpty(denoPath) && File.Exists(denoPath))
            {
                args.Add("--js-runtimes");
                args.Add("deno:" + Quote(denoPath));
            }

            args.Add("--progress-template");
            args.Add("\"download:@@PROG@@%(progress._percent_str)s@@SEP@@%(progress._downloaded_bytes_str)s@@SEP@@%(progress._total_bytes_str)s@@SEP@@%(progress._speed_str)s@@SEP@@%(progress._eta_str)s\"");

            if (!string.IsNullOrEmpty(ffmpegDir) && Directory.Exists(ffmpegDir))
            {
                args.Add("--ffmpeg-location");
                args.Add(Quote(ffmpegDir));
            }

            args.Add("-o");
            args.Add(Quote(baseTargetPathNoExt + ".%(ext)s"));

            if (req.Format.Mode == MediaMode.Audio || req.Format.Id == "kp_mp3")
            {
                args.Add("-x");
                args.Add("--audio-format");
                args.Add(req.Format.Id == "kp_mp3" ? "mp3" : req.Format.Id);
                args.Add("--audio-quality");
                args.Add(req.Quality.Id);
            }
            else if (req.Format.RequiresKeypadTranscode)
            {
                args.Add("--no-quiet");
                args.Add("--print");
                args.Add("\"after_move:@@DONE@@%(filepath)s\"");
                if (req.Format.Id == "amr") { args.Add("-x"); args.Add("--audio-format"); args.Add("m4a"); }
                else { args.Add("-f"); args.Add(Quote(BuildVideoFormatSelector("mp4", "360"))); args.Add("--merge-output-format"); args.Add("mp4"); }
            }
            else
            {
                args.Add("-f");
                args.Add(Quote(BuildVideoFormatSelector(req.Format.Id, req.Quality.Id)));
                args.Add("--merge-output-format");
                args.Add(req.Format.Id);
            }

            if (req.EmbedMetadataAndThumbnail)
            {
                if (req.Format.SupportsMetadata) args.Add("--embed-metadata");
                if (req.Format.SupportsThumbnail) args.Add("--embed-thumbnail");
            }

            args.Add(Quote(item.ResolveTargetUrlOrSearch(req.Format.Mode)));
            return string.Join(" ", args.ToArray());
        }

        private static string BuildVideoFormatSelector(string container, string maxHeight)
        {
            string hf = (maxHeight == "best") ? "" : string.Format("[height<={0}]", maxHeight);
            if (container == "mp4") return string.Format("bestvideo{0}[ext=mp4]+bestaudio[ext=m4a]/bestvideo{0}+bestaudio/best{0}/best", hf);
            if (container == "webm") return string.Format("bestvideo{0}[ext=webm]+bestaudio[ext=webm]/bestvideo{0}+bestaudio/best{0}/best", hf);
            return string.Format("bestvideo{0}+bestaudio/best{0}/best", hf);
        }

        public static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Unknown";
            string cleaned = name.Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) cleaned = cleaned.Replace(c, '_');
            cleaned = cleaned.Trim('.', ' ');
            if (cleaned.Length > 120) cleaned = cleaned.Substring(0, 120).Trim();
            return string.IsNullOrEmpty(cleaned) ? "Unknown" : cleaned;
        }

        public static string Quote(string value)
        {
            if (value == null) return "\"\"";
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }
    }
}
