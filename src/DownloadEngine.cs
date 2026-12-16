using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace AllInOneDownloader
{
    public sealed class ToolPaths
    {
        public string YtDlpPath { get; set; }
        public string FfmpegDirectory { get; set; }
        public string DenoPath { get; set; }
        public bool HasYtDlp { get { return !string.IsNullOrEmpty(YtDlpPath) && File.Exists(YtDlpPath); } }
        public bool HasFfmpeg { get { return !string.IsNullOrEmpty(FfmpegDirectory) && File.Exists(Path.Combine(FfmpegDirectory, "ffmpeg.exe")); } }
        public bool HasDeno { get { return !string.IsNullOrEmpty(DenoPath) && File.Exists(DenoPath); } }
    }

    public sealed class DownloadEngine
    {
        private Process _activeProcess;
        private int _activeFfmpegPid = -1;
        private readonly object _procLock = new object();
        private volatile bool _cancelRequested;
        private volatile bool _pauseRequested;
        private volatile bool _isBusy;
        private int _lastActiveListIndex;

        public event Action<string> LogReceived;
        public event Action<DownloadProgressInfo> ProgressChanged;
        public event Action<bool, string> DownloadCompleted;

        public bool WasPaused { get; private set; }
        public int LastActiveListIndex { get { return _lastActiveListIndex; } }
        public bool IsRunning { get { return _isBusy; } }

        public static string GetSharedToolsDirectory()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "AllInOneDownloader", "tools");
        }

        public static ToolPaths LocateTools()
        {
            var result = new ToolPaths();
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string localToolsDir = Path.Combine(baseDir, "tools");
            string sharedToolsDir = GetSharedToolsDirectory();

            result.YtDlpPath = FindFirstExisting(new string[]
            {
                Path.Combine(localToolsDir, "yt-dlp.exe"),
                Path.Combine(baseDir, "yt-dlp.exe"),
                Path.Combine(sharedToolsDir, "yt-dlp.exe"),
                FindInPath("yt-dlp.exe")
            });

            string ffPath = FindFirstExisting(new string[]
            {
                Path.Combine(localToolsDir, "ffmpeg.exe"),
                Path.Combine(baseDir, "ffmpeg.exe"),
                Path.Combine(sharedToolsDir, "ffmpeg.exe"),
                FindInPath("ffmpeg.exe")
            });
            if (!string.IsNullOrEmpty(ffPath)) result.FfmpegDirectory = Path.GetDirectoryName(ffPath);

            result.DenoPath = FindFirstExisting(new string[]
            {
                Path.Combine(localToolsDir, "deno.exe"),
                Path.Combine(baseDir, "deno.exe"),
                Path.Combine(sharedToolsDir, "deno.exe"),
                FindInPath("deno.exe")
            });

            return result;
        }

        private static string FindFirstExisting(string[] candidates)
        {
            foreach (string path in candidates) { if (!string.IsNullOrEmpty(path) && File.Exists(path)) return path; }
            return null;
        }

        private static string FindInPath(string exeName)
        {
            string pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (string.IsNullOrEmpty(pathEnv)) return null;
            foreach (string dir in pathEnv.Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(dir)) continue;
                try { string c = Path.Combine(dir.Trim(), exeName); if (File.Exists(c)) return c; } catch { }
            }
            return null;
        }

        public void StartDownload(DownloadRequest request)
        {
            if (_isBusy) throw new InvalidOperationException("A download is already in progress.");
            ToolPaths tools = LocateTools();
            if (!tools.HasYtDlp) throw new FileNotFoundException("yt-dlp.exe was not found in the tools folder.");
            if (request.Format != null && request.Format.RequiresKeypadTranscode && !tools.HasFfmpeg)
                throw new FileNotFoundException("ffmpeg.exe is required to convert media for Keypad phones.");
            if (request.ItemsToDownload == null || request.ItemsToDownload.Count == 0)
                throw new InvalidOperationException("No songs/videos selected to download.");

            _isBusy = true;
            _cancelRequested = false;
            _pauseRequested = false;
            WasPaused = false;
            _lastActiveListIndex = Math.Max(0, request.ResumeStartListIndex);

            var thread = new Thread(delegate() { RunItemsLoop(request, tools); });
            thread.IsBackground = true;
            thread.Start();
        }

        public void UpdateYtDlp()
        {
            if (_isBusy) throw new InvalidOperationException("Cannot update while a download is running.");
            ToolPaths tools = LocateTools();
            _isBusy = true; _cancelRequested = false; _pauseRequested = false; WasPaused = false;

            var thread = new Thread(delegate()
            {
                try
                {
                    if (!tools.HasYtDlp)
                    {
                        string targetDir = GetSharedToolsDirectory();
                        if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                        string targetExe = Path.Combine(targetDir, "yt-dlp.exe");
                        EmitLog("Downloading yt-dlp.exe to: " + targetExe);
                        System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072;
                        using (var wc = new System.Net.WebClient())
                        {
                            wc.DownloadFile("https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe", targetExe);
                        }
                        _isBusy = false;
                        RaiseCompleted(true, "yt-dlp.exe installed successfully!");
                        return;
                    }
                    int exitCode = RunSingleProcess(tools.YtDlpPath, "-U", null);
                    _isBusy = false;
                    RaiseCompleted(exitCode == 0, exitCode == 0 ? "Engine updated successfully!" : "Engine update finished with code " + exitCode);
                }
                catch (Exception ex) { _isBusy = false; RaiseCompleted(false, "Update failed: " + ex.Message); }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        public void Pause() { _pauseRequested = true; _cancelRequested = false; TerminateActiveProcesses(); }
        public void Cancel() { _pauseRequested = false; _cancelRequested = true; TerminateActiveProcesses(); }

        private void TerminateActiveProcesses()
        {
            int pid = -1, ffPid = -1;
            lock (_procLock)
            {
                if (_activeProcess != null && !_activeProcess.HasExited) pid = _activeProcess.Id;
                ffPid = _activeFfmpegPid;
            }
            if (ffPid > 0) KillProcessTree(ffPid);
            if (pid > 0) KillProcessTree(pid);
        }

        private void RunItemsLoop(DownloadRequest req, ToolPaths tools)
        {
            int totalItems = req.ItemsToDownload.Count;
            int completedCount = 0;
            int failedCount = 0;

            try
            {
                string targetFolder = req.OutputDirectory;
                if (req.IsCollection && req.CreatePlaylistSubfolder && !string.IsNullOrWhiteSpace(req.PlaylistTitle))
                {
                    targetFolder = Path.Combine(req.OutputDirectory, DownloadArgumentBuilder.SanitizeFileName(req.PlaylistTitle));
                }
                if (!Directory.Exists(targetFolder)) Directory.CreateDirectory(targetFolder);

                int startIdx = Math.Max(0, req.ResumeStartListIndex);
                for (int i = startIdx; i < totalItems; i++)
                {
                    if (_cancelRequested || _pauseRequested) break;
                    _lastActiveListIndex = i;
                    PlaylistItemEntry item = req.ItemsToDownload[i];
                    int displayNum = i + 1;

                    string fileBase = req.IsCollection ? string.Format("{0:00} - {1}", item.Index, item.DisplayTitle) : item.DisplayTitle;
                    string safeName = DownloadArgumentBuilder.SanitizeFileName(fileBase);
                    string basePathNoExt = Path.Combine(targetFolder, safeName);
                    string expectedFinalPath = basePathNoExt + req.Format.OutputExtension;

                    if (File.Exists(expectedFinalPath))
                    {
                        EmitLog(string.Format("[{0}/{1}] Already exists (skipped): {2}", displayNum, totalItems, safeName));
                        RaiseProgress(new DownloadProgressInfo
                        {
                            ListIndex = i, Percent = 100, IsIndeterminate = false, Speed = "Skipped", Eta = "00:00",
                            CurrentItem = displayNum, TotalItems = totalItems, CurrentTitle = item.DisplayTitle,
                            StatusText = string.Format("Already saved [{0} of {1}]: {2}", displayNum, totalItems, item.DisplayTitle),
                            ItemBadgeText = "100% ✓", ItemBadgeKind = "done"
                        });
                        completedCount++;
                        continue;
                    }

                    RaiseProgress(new DownloadProgressInfo
                    {
                        ListIndex = i, Percent = 0, IsIndeterminate = true, Speed = "Connecting", Eta = "--",
                        CurrentItem = displayNum, TotalItems = totalItems, CurrentTitle = item.DisplayTitle,
                        StatusText = string.Format("Connecting [{0} of {1}]: {2}", displayNum, totalItems, item.DisplayTitle),
                        ItemBadgeText = "0%", ItemBadgeKind = "downloading"
                    });
                    EmitLog(string.Format("=== [{0}/{1}] {2} ===", displayNum, totalItems, item.DisplayTitle));

                    string args = DownloadArgumentBuilder.BuildTrackArguments(req, item, basePathNoExt, tools.FfmpegDirectory, tools.DenoPath);
                    string downloadedFilePath = null;

                    int exitCode = RunSingleProcess(tools.YtDlpPath, args, delegate(string line)
                    {
                        if (line.StartsWith("@@DONE@@", StringComparison.Ordinal)) { downloadedFilePath = line.Substring(8).Trim(); return; }
                        HandleItemLine(line, i, displayNum, totalItems, item.DisplayTitle);
                    });

                    if (_pauseRequested)
                    {
                        RaiseProgress(new DownloadProgressInfo
                        {
                            ListIndex = i, Percent = item.ProgressValue, IsIndeterminate = false, Speed = "Paused", Eta = "--",
                            CurrentItem = displayNum, TotalItems = totalItems, CurrentTitle = item.DisplayTitle,
                            StatusText = "Download paused.", ItemBadgeText = "Paused", ItemBadgeKind = "paused"
                        });
                        break;
                    }
                    if (_cancelRequested) break;

                    bool itemSuccess = false;
                    if (exitCode == 0 && req.Format.RequiresKeypadTranscode)
                    {
                        if (string.IsNullOrEmpty(downloadedFilePath))
                        {
                            string candidate = basePathNoExt + (req.Format.Id == "amr" ? ".m4a" : ".mp4");
                            if (File.Exists(candidate)) downloadedFilePath = candidate;
                        }
                        if (!string.IsNullOrEmpty(downloadedFilePath) && File.Exists(downloadedFilePath))
                        {
                            itemSuccess = TranscodeForKeypad(downloadedFilePath, req, tools.FfmpegDirectory, i, displayNum, totalItems, item.DisplayTitle);
                        }
                        else EmitLog("[Keypad] Intermediate file not found for: " + item.DisplayTitle);
                    }
                    else if (exitCode == 0) itemSuccess = true;

                    if (_pauseRequested || _cancelRequested) break;

                    if (itemSuccess)
                    {
                        completedCount++;
                        RaiseProgress(new DownloadProgressInfo
                        {
                            ListIndex = i, Percent = 100, IsIndeterminate = false, Speed = "Done", Eta = "00:00",
                            CurrentItem = displayNum, TotalItems = totalItems, CurrentTitle = item.DisplayTitle,
                            StatusText = string.Format("Saved [{0} of {1}]: {2}", displayNum, totalItems, item.DisplayTitle),
                            ItemBadgeText = "100% ✓", ItemBadgeKind = "done"
                        });
                    }
                    else
                    {
                        failedCount++;
                        EmitLog(string.Format("[Notice] Failed/skipped [{0}/{1}]: {2}", displayNum, totalItems, item.DisplayTitle));
                        RaiseProgress(new DownloadProgressInfo
                        {
                            ListIndex = i, Percent = 0, IsIndeterminate = false, Speed = "Skipped", Eta = "--",
                            CurrentItem = displayNum, TotalItems = totalItems, CurrentTitle = item.DisplayTitle,
                            StatusText = string.Format("Skipped [{0} of {1}]: {2}", displayNum, totalItems, item.DisplayTitle),
                            ItemBadgeText = "Failed", ItemBadgeKind = "failed"
                        });
                    }
                }
            }
            catch (Exception ex) { EmitLog("Error: " + ex.Message); _isBusy = false; RaiseCompleted(false, "Error: " + ex.Message); return; }

            _isBusy = false;
            if (_pauseRequested) { WasPaused = true; RaiseCompleted(false, "Download paused. Click Resume Download to continue."); }
            else if (_cancelRequested) { WasPaused = false; RaiseCompleted(false, "Download stopped by user."); }
            else if (failedCount > 0) { WasPaused = false; RaiseCompleted(true, string.Format("Finished ({0} saved, {1} skipped - check log).", completedCount, failedCount)); }
            else { WasPaused = false; RaiseCompleted(true, string.Format("Completed successfully! ({0} item(s) saved)", completedCount)); }
        }

        private int RunSingleProcess(string exePath, string arguments, Action<string> lineHandler)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath, Arguments = arguments, UseShellExecute = false,
                RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";

            var proc = new Process { StartInfo = psi };
            proc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                if (lineHandler != null) lineHandler(e.Data); else EmitLog(e.Data);
            };
            proc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                EmitLog("[Notice] " + e.Data);
            };

            lock (_procLock) { _activeProcess = proc; }
            try
            {
                proc.Start(); proc.BeginOutputReadLine(); proc.BeginErrorReadLine(); proc.WaitForExit();
                return proc.ExitCode;
            }
            finally { lock (_procLock) { _activeProcess = null; } proc.Dispose(); }
        }

        private void HandleItemLine(string line, int listIndex, int displayNum, int totalItems, string itemTitle)
        {
            if (line.StartsWith("@@PROG@@", StringComparison.Ordinal))
            {
                string[] parts = line.Substring(8).Split(new[] { "@@SEP@@" }, StringSplitOptions.None);
                if (parts.Length >= 5)
                {
                    double pct = ParsePercent(parts[0]);
                    RaiseProgress(new DownloadProgressInfo
                    {
                        ListIndex = listIndex, Percent = pct, IsIndeterminate = false,
                        DownloadedSize = CleanNA(parts[1], string.Empty), TotalSize = CleanNA(parts[2], string.Empty),
                        Speed = CleanNA(parts[3], "--"), Eta = CleanNA(parts[4], "--"),
                        CurrentItem = displayNum, TotalItems = totalItems, CurrentTitle = itemTitle,
                        StatusText = string.Format("Downloading [{0} of {1}]: {2}", displayNum, totalItems, itemTitle),
                        ItemBadgeText = string.Format("{0:0}%", pct), ItemBadgeKind = "downloading"
                    });
                }
                return;
            }

            if (line.Contains("[ExtractAudio]") || line.Contains("[Merger]") || line.Contains("[EmbedThumbnail]") || line.Contains("[Metadata]"))
            {
                RaiseProgress(new DownloadProgressInfo
                {
                    ListIndex = listIndex, Percent = 100, IsIndeterminate = true, Speed = "FFmpeg", Eta = "--",
                    CurrentItem = displayNum, TotalItems = totalItems, CurrentTitle = itemTitle,
                    StatusText = string.Format("Converting / saving [{0} of {1}]: {2}", displayNum, totalItems, itemTitle),
                    ItemBadgeText = "FFmpeg", ItemBadgeKind = "converting"
                });
            }
            EmitLog(line);
        }

        private bool TranscodeForKeypad(string sourcePath, DownloadRequest req, string ffmpegDir, int listIndex, int displayNum, int totalItems, string itemTitle)
        {
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath) || string.IsNullOrEmpty(ffmpegDir)) return false;
            string ffmpegExe = Path.Combine(ffmpegDir, "ffmpeg.exe");
            if (!File.Exists(ffmpegExe)) return false;

            string fmtId = req.Format.Id;
            string qualId = req.Quality != null ? req.Quality.Id : string.Empty;
            string finalPath, tempOutPath, ffArgs;
            bool replaceSource = false;

            if (fmtId == "3gp")
            {
                finalPath = Path.ChangeExtension(sourcePath, ".3gp");
                tempOutPath = finalPath;
                ffArgs = (qualId == "3gp_144p")
                    ? string.Format("-y -v error -i {0} -c:v h263 -s 176x144 -b:v 128k -r 15 -c:a libopencore_amrnb -ar 8000 -ac 1 -b:a 12.2k {1}", DownloadArgumentBuilder.Quote(sourcePath), DownloadArgumentBuilder.Quote(tempOutPath))
                    : string.Format("-y -v error -i {0} -c:v mpeg4 -b:v 256k -vf \"scale=320:240:force_original_aspect_ratio=decrease,pad=320:240:(ow-iw)/2:(oh-ih)/2\" -r 20 -c:a aac -b:a 64k -ac 2 -ar 44100 {1}", DownloadArgumentBuilder.Quote(sourcePath), DownloadArgumentBuilder.Quote(tempOutPath));
            }
            else if (fmtId == "kp_mp4")
            {
                finalPath = Path.ChangeExtension(sourcePath, ".mp4");
                tempOutPath = sourcePath + ".kp_tmp.mp4";
                replaceSource = true;
                string height = (qualId == "kp_mp4_360p") ? "360" : "240";
                ffArgs = string.Format("-y -v error -i {0} -c:v libx264 -profile:v baseline -level 3.0 -pix_fmt yuv420p -vf \"scale=-2:{1}\" -r 24 -c:a aac -b:a 96k -ac 2 -ar 44100 -movflags +faststart {2}", DownloadArgumentBuilder.Quote(sourcePath), height, DownloadArgumentBuilder.Quote(tempOutPath));
            }
            else if (fmtId == "amr")
            {
                finalPath = Path.ChangeExtension(sourcePath, ".amr");
                tempOutPath = finalPath;
                ffArgs = string.Format("-y -v error -i {0} -vn -c:a libopencore_amrnb -ar 8000 -ac 1 -b:a 12.2k {1}", DownloadArgumentBuilder.Quote(sourcePath), DownloadArgumentBuilder.Quote(tempOutPath));
            }
            else return false;

            RaiseProgress(new DownloadProgressInfo
            {
                ListIndex = listIndex, Percent = 100, IsIndeterminate = true, Speed = "Keypad FFmpeg", Eta = "--",
                CurrentItem = displayNum, TotalItems = totalItems, CurrentTitle = itemTitle,
                StatusText = string.Format("Converting for Keypad [{0} of {1}]: {2}", displayNum, totalItems, Path.GetFileName(finalPath)),
                ItemBadgeText = "Keypad...", ItemBadgeKind = "converting"
            });

            try
            {
                var psi = new ProcessStartInfo { FileName = ffmpegExe, Arguments = ffArgs, UseShellExecute = false, RedirectStandardError = true, CreateNoWindow = true, StandardErrorEncoding = Encoding.UTF8 };
                using (var ffProc = Process.Start(psi))
                {
                    lock (_procLock) { _activeFfmpegPid = ffProc.Id; }
                    string err = ffProc.StandardError.ReadToEnd();
                    ffProc.WaitForExit();
                    lock (_procLock) { _activeFfmpegPid = -1; }

                    if (_cancelRequested || _pauseRequested) { try { if (replaceSource && File.Exists(tempOutPath)) File.Delete(tempOutPath); } catch { } return false; }

                    if (ffProc.ExitCode == 0 && File.Exists(tempOutPath))
                    {
                        if (replaceSource) { try { if (File.Exists(finalPath)) File.Delete(finalPath); } catch { } File.Move(tempOutPath, finalPath); }
                        else if (!string.Equals(sourcePath, finalPath, StringComparison.OrdinalIgnoreCase)) { try { File.Delete(sourcePath); } catch { } }
                        EmitLog("[Keypad] Saved: " + finalPath);
                        return true;
                    }
                    EmitLog("[Keypad] Conversion failed: " + (string.IsNullOrWhiteSpace(err) ? "exit code " + ffProc.ExitCode : err.Trim()));
                    return false;
                }
            }
            catch (Exception ex) { lock (_procLock) { _activeFfmpegPid = -1; } EmitLog("[Keypad] Error: " + ex.Message); return false; }
        }

        private static double ParsePercent(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return 0;
            double val;
            if (double.TryParse(raw.Replace("%", "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out val))
                return Math.Max(0, Math.Min(100, val));
            return 0;
        }

        private static string CleanNA(string raw, string fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            string t = raw.Trim();
            return (t == "NA" || t == "Unknown") ? fallback : t;
        }

        private static void KillProcessTree(int pid)
        {
            try
            {
                using (Process p = Process.Start(new ProcessStartInfo { FileName = "taskkill.exe", Arguments = string.Format("/PID {0} /T /F", pid), UseShellExecute = false, CreateNoWindow = true }))
                {
                    if (p != null) p.WaitForExit(3000);
                }
            }
            catch { }
        }

        private void EmitLog(string message) { Action<string> h = LogReceived; if (h != null) h(message); }
        private void RaiseProgress(DownloadProgressInfo info) { Action<DownloadProgressInfo> h = ProgressChanged; if (h != null) h(info); }
        private void RaiseCompleted(bool success, string message) { Action<bool, string> h = DownloadCompleted; if (h != null) h(success, message); }
    }
}
