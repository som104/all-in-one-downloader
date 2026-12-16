using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace AllInOneDownloader
{
    public static class MediaMetadataClient
    {
        private static readonly Regex SpotifyUrlRegex = new Regex(
            @"(?:open\.spotify\.com/(?:intl-[a-zA-Z-]+/)?|spotify:)(playlist|album|track)[/:]([A-Za-z0-9]+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex YouTubeUrlRegex = new Regex(
            @"(?:youtube\.com|youtu\.be|music\.youtube\.com)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex NextDataRegex = new Regex(
            "<script\\s+id=\"__NEXT_DATA__\"\\s+type=\"application/json\"[^>]*>(.*?)</script>",
            RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

        public static SourcePlatform DetectPlatform(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return SourcePlatform.Unknown;
            if (SpotifyUrlRegex.IsMatch(url)) return SourcePlatform.Spotify;
            if (YouTubeUrlRegex.IsMatch(url)) return SourcePlatform.YouTube;
            return SourcePlatform.Unknown;
        }

        public static CollectionInfo FetchCollection(string url, bool allowPlaylist, string ytDlpPath)
        {
            SourcePlatform platform = DetectPlatform(url);
            if (platform == SourcePlatform.Spotify) return FetchSpotifyCollection(url);
            if (platform == SourcePlatform.YouTube) return FetchYouTubeCollection(url, allowPlaylist, ytDlpPath);
            throw new ArgumentException("Please paste a valid YouTube or Spotify link.");
        }

        private static CollectionInfo FetchYouTubeCollection(string url, bool allowPlaylist, string ytDlpPath)
        {
            if (string.IsNullOrEmpty(ytDlpPath) || !File.Exists(ytDlpPath))
            {
                throw new FileNotFoundException("yt-dlp.exe was not found in the tools folder.");
            }

            var args = new StringBuilder();
            args.Append("--flat-playlist --no-warnings --ignore-errors --encoding utf-8 ");
            args.Append(allowPlaylist ? "--yes-playlist " : "--no-playlist ");
            args.Append("--print \"%(playlist_title|NA)s@@SEP@@%(playlist_count|1)s@@SEP@@%(playlist_index|1)s@@SEP@@%(title|Unknown)s@@SEP@@%(duration_string|?)s@@SEP@@%(id|NA)s@@SEP@@%(webpage_url|NA)s\" ");
            args.Append(DownloadArgumentBuilder.Quote(url.Trim()));

            var psi = new ProcessStartInfo
            {
                FileName = ytDlpPath,
                Arguments = args.ToString(),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";

            using (var proc = Process.Start(psi))
            {
                string stdout = proc.StandardOutput.ReadToEnd();
                string stderr = proc.StandardError.ReadToEnd();
                proc.WaitForExit(45000);

                if (!proc.HasExited)
                {
                    try { proc.Kill(); } catch { }
                    throw new TimeoutException("Timed out while reading YouTube playlist.");
                }

                string[] lines = string.IsNullOrWhiteSpace(stdout)
                    ? new string[0]
                    : stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

                if (lines.Length == 0)
                {
                    string errMsg = string.IsNullOrWhiteSpace(stderr) ? "Could not fetch YouTube info." : stderr.Trim();
                    throw new InvalidOperationException(errMsg);
                }

                string plTitle = "NA";
                int declaredCount = 0;
                string firstTitle = "YouTube Video";
                var items = new List<PlaylistItemEntry>();

                for (int i = 0; i < lines.Length; i++)
                {
                    string[] parts = lines[i].Split(new[] { "@@SEP@@" }, StringSplitOptions.None);
                    if (i == 0)
                    {
                        plTitle = parts.Length > 0 ? parts[0].Trim() : "NA";
                        int parsedCount;
                        if (parts.Length > 1 && int.TryParse(parts[1].Trim(), out parsedCount) && parsedCount > 0) declaredCount = parsedCount;
                        firstTitle = parts.Length > 3 ? parts[3].Trim() : "YouTube Video";
                    }

                    string idxStr = parts.Length > 2 ? parts[2].Trim() : string.Empty;
                    int idxNum;
                    if (!int.TryParse(idxStr, out idxNum) || idxNum <= 0) idxNum = i + 1;

                    string title = parts.Length > 3 ? parts[3].Trim() : "Video";
                    string dur = parts.Length > 4 ? parts[4].Trim() : "?";
                    if (string.IsNullOrEmpty(dur) || dur == "NA") dur = "?";

                    string vidId = parts.Length > 5 ? parts[5].Trim() : "NA";
                    string webUrl = parts.Length > 6 ? parts[6].Trim() : "NA";

                    string directUrl = (!string.IsNullOrEmpty(vidId) && vidId != "NA")
                        ? "https://www.youtube.com/watch?v=" + vidId
                        : ((!string.IsNullOrEmpty(webUrl) && webUrl != "NA") ? webUrl : url.Trim());

                    items.Add(new PlaylistItemEntry
                    {
                        Index = idxNum,
                        Title = title,
                        Duration = dur,
                        DirectUrl = directUrl,
                        IsSelected = true
                    });
                }

                int totalCount = Math.Max(items.Count, declaredCount);
                bool isCollection = !string.IsNullOrEmpty(plTitle) && plTitle != "NA" && (totalCount > 1 || (allowPlaylist && url.IndexOf("list=", StringComparison.OrdinalIgnoreCase) >= 0));

                return new CollectionInfo
                {
                    Platform = SourcePlatform.YouTube,
                    EntityType = isCollection ? "playlist" : "video",
                    Title = isCollection ? plTitle : firstTitle,
                    IsCollection = isCollection,
                    Items = items
                };
            }
        }

        private static CollectionInfo FetchSpotifyCollection(string url)
        {
            Match m = SpotifyUrlRegex.Match(url.Trim());
            if (!m.Success) throw new ArgumentException("Invalid Spotify link.");

            string entityType = m.Groups[1].Value.ToLowerInvariant();
            string entityId = m.Groups[2].Value;
            string embedUrl = string.Format("https://open.spotify.com/embed/{0}/{1}", entityType, entityId);

            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            string html;
            using (var wc = new WebClient())
            {
                wc.Encoding = Encoding.UTF8;
                wc.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36";
                html = wc.DownloadString(embedUrl);
            }

            Match jsonMatch = NextDataRegex.Match(html);
            if (!jsonMatch.Success) throw new InvalidOperationException("Could not read Spotify playlist data. Make sure the playlist is Public.");

            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var root = serializer.DeserializeObject(jsonMatch.Groups[1].Value) as Dictionary<string, object>;
            var entity = NavigateDict(root, new string[] { "props", "pageProps", "state", "data", "entity" });
            if (entity == null) throw new InvalidOperationException("Spotify playlist/track is private or unavailable.");

            string title = GetString(entity, "title");
            if (string.IsNullOrEmpty(title)) title = GetString(entity, "name");
            if (string.IsNullOrEmpty(title)) title = "Spotify " + entityType;

            var result = new CollectionInfo
            {
                Platform = SourcePlatform.Spotify,
                EntityType = entityType,
                Title = title,
                IsCollection = (entityType == "playlist" || entityType == "album")
            };

            if (entityType == "track")
            {
                result.Items.Add(new PlaylistItemEntry
                {
                    Index = 1,
                    Title = title,
                    Artist = ExtractArtistsString(entity),
                    Duration = FormatDurationMs(GetLong(entity, "duration")),
                    IsSelected = true
                });
            }
            else
            {
                object trackListObj;
                if (entity.TryGetValue("trackList", out trackListObj))
                {
                    var trackArr = trackListObj as object[];
                    if (trackArr == null && trackListObj is ArrayList) trackArr = ((ArrayList)trackListObj).ToArray();

                    if (trackArr != null)
                    {
                        int idx = 1;
                        foreach (object itemObj in trackArr)
                        {
                            var itemDict = itemObj as Dictionary<string, object>;
                            if (itemDict == null) continue;

                            string tTitle = GetString(itemDict, "title");
                            if (string.IsNullOrEmpty(tTitle)) tTitle = GetString(itemDict, "name");
                            if (string.IsNullOrEmpty(tTitle)) continue;

                            string tArtist = GetString(itemDict, "subtitle");
                            if (string.IsNullOrEmpty(tArtist)) tArtist = ExtractArtistsString(itemDict);

                            result.Items.Add(new PlaylistItemEntry
                            {
                                Index = idx++,
                                Title = tTitle,
                                Artist = tArtist,
                                Duration = FormatDurationMs(GetLong(itemDict, "duration")),
                                IsSelected = true
                            });
                        }
                    }
                }
            }

            if (result.Items.Count == 0) throw new InvalidOperationException("No tracks found. Make sure this Spotify playlist is Public.");
            return result;
        }

        private static Dictionary<string, object> NavigateDict(Dictionary<string, object> root, string[] keys)
        {
            Dictionary<string, object> cur = root;
            foreach (string key in keys)
            {
                if (cur == null) return null;
                object next;
                if (!cur.TryGetValue(key, out next)) return null;
                cur = next as Dictionary<string, object>;
            }
            return cur;
        }

        private static string ExtractArtistsString(Dictionary<string, object> dict)
        {
            object artistsObj;
            if (!dict.TryGetValue("artists", out artistsObj)) return string.Empty;
            var names = new List<string>();
            var arr = artistsObj as object[];
            if (arr == null && artistsObj is ArrayList) arr = ((ArrayList)artistsObj).ToArray();
            if (arr != null)
            {
                foreach (object a in arr)
                {
                    var aDict = a as Dictionary<string, object>;
                    if (aDict != null) { string name = GetString(aDict, "name"); if (!string.IsNullOrEmpty(name)) names.Add(name); }
                }
            }
            return string.Join(", ", names.ToArray());
        }

        private static string GetString(Dictionary<string, object> dict, string key)
        {
            object val;
            if (dict != null && dict.TryGetValue(key, out val) && val != null) return val.ToString().Trim();
            return string.Empty;
        }

        private static long GetLong(Dictionary<string, object> dict, string key)
        {
            object val;
            if (dict != null && dict.TryGetValue(key, out val) && val != null) { long res; if (long.TryParse(val.ToString(), out res)) return res; }
            return 0;
        }

        private static string FormatDurationMs(long ms)
        {
            if (ms <= 0) return "?";
            long totalSec = ms / 1000;
            long hours = totalSec / 3600;
            long mins = (totalSec % 3600) / 60;
            long secs = totalSec % 60;
            return hours > 0 ? string.Format("{0}:{1:00}:{2:00}", hours, mins, secs) : string.Format("{0}:{1:00}", mins, secs);
        }
    }
}
