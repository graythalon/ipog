using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PodFlow.Storage
{
    public class ArtworkSearchCandidate
    {
        public string ImageUrl { get; set; }
        public string PreviewUrl { get; set; }
        public string AlbumName { get; set; }
        public string ArtistName { get; set; }
        public string TrackName { get; set; }
        public string Source { get; set; }
        public byte[] CachedBytes { get; set; }

        public string DisplayLabel
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(AlbumName) && !string.IsNullOrWhiteSpace(ArtistName))
                    return string.Format("{0} - {1}", AlbumName, ArtistName);
                return AlbumName ?? TrackName ?? Source ?? "";
            }
        }
    }

    /// <summary>
    /// Zero-API-key online album cover art fetcher using Apple iTunes Search API + Deezer public API fallback.
    /// Automatically normalizes downloaded covers into crisp square JPEGs ready for iPod Classic ArtworkDB.
    /// </summary>
    public static class OnlineArtworkFetcher
    {
        static OnlineArtworkFetcher()
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                ServicePointManager.DefaultConnectionLimit = 12;
            }
            catch { }
        }

        public static string CleanQueryPart(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string s = text.Trim();
            if (s.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("Unknown Album", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("Unknown Title", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("Various Artists", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("Videos", StringComparison.OrdinalIgnoreCase))
            {
                return "";
            }

            // Strip common filename/youtube/video release noise: (Official Video), [HQ], 1080p, S01E02, file extensions
            s = Regex.Replace(s, @"\.(mp3|m4a|m4v|mp4|mkv|avi|mov|webm|wmv|wav|flac|aac)$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"[\._]+", " ");
            s = Regex.Replace(s, @"\b(480p|720p|1080p|2160p|4k|x264|x265|h264|hevc|bluray|bdrip|webrip|web-dl|dvdrip|ipod)\b", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bS\d{1,2}E\d{1,2}\b", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"[\(\[](official|lyric|audio|video|hd|hq|remaster(ed)?|deluxe|explicit|clean|bonus)[^\)\]]*[\)\]]", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"[\(\[](feat\.?|ft\.?)[^\)\]]*[\)\]]", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s;
        }

        public static string BuildSearchQuery(string artist, string album, string songTitle)
        {
            string a = CleanQueryPart(artist);
            string alb = CleanQueryPart(album);
            string trk = CleanQueryPart(songTitle);

            if (!string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(alb))
                return a + " " + alb;
            if (!string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(trk))
                return a + " " + trk;
            if (!string.IsNullOrEmpty(alb))
                return alb;
            if (!string.IsNullOrEmpty(trk))
                return trk;
            return a;
        }

        public static async Task<List<ArtworkSearchCandidate>> SearchAsync(string artist, string album, string songTitle, CancellationToken ct = default(CancellationToken))
        {
            List<ArtworkSearchCandidate> results = new List<ArtworkSearchCandidate>();
            HashSet<string> seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string cleanArtist = CleanQueryPart(artist);
            string cleanAlbum = CleanQueryPart(album);
            string cleanTitle = CleanQueryPart(songTitle);

            string primaryQuery = BuildSearchQuery(cleanArtist, cleanAlbum, cleanTitle);
            if (string.IsNullOrWhiteSpace(primaryQuery)) return results;

            // 1. iTunes Search API (Album search first if album name exists, else Song search)
            bool hasAlbum = !string.IsNullOrEmpty(cleanAlbum);
            await QueryItunesAsync(primaryQuery, "music", hasAlbum ? "album" : "song", results, seenUrls, ct);

            // If album search gave few/no hits, also try artist + song title on iTunes
            if (results.Count < 3 && !string.IsNullOrEmpty(cleanTitle))
            {
                string songQuery = !string.IsNullOrEmpty(cleanArtist) ? (cleanArtist + " " + cleanTitle) : cleanTitle;
                if (!songQuery.Equals(primaryQuery, StringComparison.OrdinalIgnoreCase))
                {
                    await QueryItunesAsync(songQuery, "music", "song", results, seenUrls, ct);
                }
                else if (hasAlbum)
                {
                    await QueryItunesAsync(primaryQuery, "music", "song", results, seenUrls, ct);
                }
            }

            // 2. Deezer Public API fallback if iTunes returned < 3 matches
            if (results.Count < 3 && !ct.IsCancellationRequested)
            {
                await QueryDeezerAsync(primaryQuery, hasAlbum, results, seenUrls, ct);
            }

            return results;
        }

        /// <summary>
        /// Searches Apple iTunes for Movies, TV Shows, Music Videos, or Video Podcasts posters.
        /// </summary>
        public static async Task<List<ArtworkSearchCandidate>> SearchVideoAsync(string title, string artistOrShow, string category, CancellationToken ct = default(CancellationToken))
        {
            List<ArtworkSearchCandidate> results = new List<ArtworkSearchCandidate>();
            HashSet<string> seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string cleanTitle = CleanQueryPart(title);
            string cleanShow = CleanQueryPart(artistOrShow);
            string cat = (category ?? "movie").Trim().ToLowerInvariant();

            string primary = !string.IsNullOrEmpty(cleanShow) && (cat == "tvshow" || cat == "videopodcast")
                ? cleanShow
                : (!string.IsNullOrEmpty(cleanTitle) ? cleanTitle : cleanShow);
            if (cat == "musicvideo" && !string.IsNullOrEmpty(cleanShow) && !string.IsNullOrEmpty(cleanTitle))
                primary = cleanShow + " " + cleanTitle;

            if (string.IsNullOrWhiteSpace(primary)) return results;

            if (cat == "tvshow")
            {
                await QueryItunesAsync(primary, "tvShow", "tvSeason", results, seenUrls, ct);
                if (results.Count < 3 && !string.IsNullOrEmpty(cleanTitle) && !cleanTitle.Equals(primary, StringComparison.OrdinalIgnoreCase))
                    await QueryItunesAsync(cleanTitle, "tvShow", "tvSeason", results, seenUrls, ct);
                if (results.Count < 3)
                    await QueryItunesAsync(primary, "movie", "movie", results, seenUrls, ct);
            }
            else if (cat == "musicvideo")
            {
                await QueryItunesAsync(primary, "musicVideo", "musicVideo", results, seenUrls, ct);
                if (results.Count < 4)
                    await QueryItunesAsync(primary, "music", "song", results, seenUrls, ct);
                if (results.Count < 4 && !ct.IsCancellationRequested)
                    await QueryDeezerAsync(primary, false, results, seenUrls, ct);
            }
            else if (cat == "videopodcast")
            {
                await QueryItunesAsync(primary, "podcast", "podcast", results, seenUrls, ct);
                if (results.Count < 3 && !string.IsNullOrEmpty(cleanTitle) && !cleanTitle.Equals(primary, StringComparison.OrdinalIgnoreCase))
                    await QueryItunesAsync(cleanTitle, "podcast", "podcast", results, seenUrls, ct);
            }
            else
            {
                await QueryItunesAsync(primary, "movie", "movie", results, seenUrls, ct);
                if (results.Count < 3)
                    await QueryItunesAsync(primary, "tvShow", "tvSeason", results, seenUrls, ct);
                if (results.Count < 3)
                    await QueryItunesAsync(primary, "musicVideo", "musicVideo", results, seenUrls, ct);
            }

            // Stable sort: boost exact/prefix title matches while strictly preserving iTunes popularity order on ties
            if (results.Count > 1 && !string.IsNullOrEmpty(primary))
            {
                List<KeyValuePair<int, ArtworkSearchCandidate>> indexed = new List<KeyValuePair<int, ArtworkSearchCandidate>>(results.Count);
                for (int i = 0; i < results.Count; i++)
                    indexed.Add(new KeyValuePair<int, ArtworkSearchCandidate>(i, results[i]));

                indexed.Sort((a, b) =>
                {
                    int sa = ScoreVideoCandidate(a.Value, primary, cleanTitle, cleanShow);
                    int sb = ScoreVideoCandidate(b.Value, primary, cleanTitle, cleanShow);
                    int cmp = sb.CompareTo(sa);
                    return cmp != 0 ? cmp : a.Key.CompareTo(b.Key);
                });

                results.Clear();
                foreach (var kv in indexed) results.Add(kv.Value);
            }

            return results;
        }

        private static int ScoreVideoCandidate(ArtworkSearchCandidate c, string primary, string cleanTitle, string cleanShow)
        {
            if (c == null) return 0;
            string t = (c.TrackName ?? "").Trim();
            string a = (c.AlbumName ?? "").Trim();
            string art = (c.ArtistName ?? "").Trim();
            string q = !string.IsNullOrEmpty(cleanTitle) ? cleanTitle : primary;

            int score = 0;
            if (t.Equals(q, StringComparison.OrdinalIgnoreCase) || a.Equals(q, StringComparison.OrdinalIgnoreCase)) score += 100;
            else if (t.Equals(primary, StringComparison.OrdinalIgnoreCase) || a.Equals(primary, StringComparison.OrdinalIgnoreCase)) score += 90;
            else if (t.StartsWith(q, StringComparison.OrdinalIgnoreCase) || a.StartsWith(q, StringComparison.OrdinalIgnoreCase)) score += 60;
            else if (t.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || a.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) score += 30;

            if (!string.IsNullOrEmpty(cleanShow) && art.IndexOf(cleanShow, StringComparison.OrdinalIgnoreCase) >= 0)
                score += 40;
            return score;
        }

        public static async Task<List<ArtworkSearchCandidate>> SearchCustomQueryAsync(string rawQuery, CancellationToken ct = default(CancellationToken), bool isVideo = false, string videoCategory = null)
        {
            List<ArtworkSearchCandidate> results = new List<ArtworkSearchCandidate>();
            HashSet<string> seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(rawQuery)) return results;
            string q = rawQuery.Trim();

            if (isVideo)
            {
                string cat = (videoCategory ?? "movie").Trim().ToLowerInvariant();
                if (cat == "tvshow")
                {
                    await QueryItunesAsync(q, "tvShow", "tvSeason", results, seenUrls, ct);
                    if (results.Count < 6 && !ct.IsCancellationRequested)
                        await QueryItunesAsync(q, "movie", "movie", results, seenUrls, ct);
                }
                else if (cat == "musicvideo")
                {
                    await QueryItunesAsync(q, "musicVideo", "musicVideo", results, seenUrls, ct);
                    if (results.Count < 6 && !ct.IsCancellationRequested)
                        await QueryItunesAsync(q, "music", "song", results, seenUrls, ct);
                }
                else if (cat == "videopodcast")
                {
                    await QueryItunesAsync(q, "podcast", "podcast", results, seenUrls, ct);
                    if (results.Count < 6 && !ct.IsCancellationRequested)
                        await QueryItunesAsync(q, "tvShow", "tvSeason", results, seenUrls, ct);
                }
                else
                {
                    await QueryItunesAsync(q, "movie", "movie", results, seenUrls, ct);
                    if (results.Count < 6 && !ct.IsCancellationRequested)
                        await QueryItunesAsync(q, "tvShow", "tvSeason", results, seenUrls, ct);
                    if (results.Count < 6 && !ct.IsCancellationRequested)
                        await QueryItunesAsync(q, "musicVideo", "musicVideo", results, seenUrls, ct);
                }
                if (results.Count < 6 && !ct.IsCancellationRequested)
                    await QueryItunesAsync(q, "all", "", results, seenUrls, ct);
                return results;
            }

            await QueryItunesAsync(q, "music", "album", results, seenUrls, ct);
            if (results.Count < 6 && !ct.IsCancellationRequested)
                await QueryItunesAsync(q, "music", "song", results, seenUrls, ct);
            if (results.Count < 6 && !ct.IsCancellationRequested)
                await QueryDeezerAsync(q, true, results, seenUrls, ct);

            return results;
        }

        private static async Task QueryItunesAsync(string query, string media, string entity, List<ArtworkSearchCandidate> dest, HashSet<string> seenUrls, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return;
            try
            {
                string entityParam = !string.IsNullOrEmpty(entity) ? ("&entity=" + Uri.EscapeDataString(entity)) : "";
                string url = string.Format("https://itunes.apple.com/search?term={0}&media={1}{2}&limit=8",
                    Uri.EscapeDataString(query), Uri.EscapeDataString(media ?? "music"), entityParam);
                string json = await FetchStringAsync(url, 8000, ct);
                if (string.IsNullOrEmpty(json)) return;

                JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
                var root = js.Deserialize<Dictionary<string, object>>(json);
                if (root == null || !root.ContainsKey("results")) return;

                object[] items = root["results"] as object[];
                if (items == null)
                {
                    var listObj = root["results"] as System.Collections.ArrayList;
                    if (listObj != null) items = listObj.ToArray();
                }
                if (items == null) return;

                foreach (object obj in items)
                {
                    var dict = obj as Dictionary<string, object>;
                    if (dict == null) continue;

                    string art100 = GetStr(dict, "artworkUrl100");
                    if (string.IsNullOrEmpty(art100)) continue;

                    string art600 = art100.Replace("100x100bb", "600x600bb").Replace("100x100", "600x600");
                    if (seenUrls.Contains(art600)) continue;
                    seenUrls.Add(art600);

                    string colName = GetStr(dict, "collectionName");
                    string trkName = GetStr(dict, "trackName");
                    string artName = GetStr(dict, "artistName");
                    if (string.IsNullOrEmpty(colName)) colName = trkName;

                    dest.Add(new ArtworkSearchCandidate
                    {
                        ImageUrl = art600,
                        PreviewUrl = art100.Replace("100x100bb", "300x300bb"),
                        AlbumName = colName,
                        ArtistName = artName,
                        TrackName = trkName,
                        Source = "iTunes"
                    });
                    if (dest.Count >= 12) break;
                }
            }
            catch { }
        }

        private static async Task QueryDeezerAsync(string query, bool preferAlbum, List<ArtworkSearchCandidate> dest, HashSet<string> seenUrls, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return;
            try
            {
                string endpoint = preferAlbum ? "https://api.deezer.com/search/album?q={0}&limit=6" : "https://api.deezer.com/search?q={0}&limit=6";
                string url = string.Format(endpoint, Uri.EscapeDataString(query));
                string json = await FetchStringAsync(url, 8000, ct);
                if (string.IsNullOrEmpty(json)) return;

                JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
                var root = js.Deserialize<Dictionary<string, object>>(json);
                if (root == null || !root.ContainsKey("data")) return;

                var listObj = root["data"] as System.Collections.ArrayList;
                if (listObj == null) return;

                foreach (object obj in listObj)
                {
                    var dict = obj as Dictionary<string, object>;
                    if (dict == null) continue;

                    string cover = GetStr(dict, "cover_big");
                    string albTitle = GetStr(dict, "title");
                    string artName = "";

                    if (dict.ContainsKey("artist") && dict["artist"] is Dictionary<string, object>)
                        artName = GetStr((Dictionary<string, object>)dict["artist"], "name");

                    if (string.IsNullOrEmpty(cover) && dict.ContainsKey("album") && dict["album"] is Dictionary<string, object>)
                    {
                        var albDict = (Dictionary<string, object>)dict["album"];
                        cover = GetStr(albDict, "cover_big");
                        if (string.IsNullOrEmpty(albTitle)) albTitle = GetStr(albDict, "title");
                    }

                    if (string.IsNullOrEmpty(cover) || seenUrls.Contains(cover)) continue;
                    seenUrls.Add(cover);

                    dest.Add(new ArtworkSearchCandidate
                    {
                        ImageUrl = cover,
                        PreviewUrl = cover,
                        AlbumName = albTitle,
                        ArtistName = artName,
                        Source = "Deezer"
                    });
                    if (dest.Count >= 10) break;
                }
            }
            catch { }
        }

        private static string GetStr(Dictionary<string, object> dict, string key)
        {
            object val;
            if (dict != null && dict.TryGetValue(key, out val) && val != null) return val.ToString();
            return "";
        }

        private static async Task<string> FetchStringAsync(string url, int timeoutMs, CancellationToken ct)
        {
            return await Task.Run(() =>
            {
                if (ct.IsCancellationRequested) return null;
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "GET";
                    req.Timeout = timeoutMs;
                    req.ReadWriteTimeout = timeoutMs;
                    req.UserAgent = "PodFlow/2.0 (Windows)";
                    req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (Stream s = resp.GetResponseStream())
                    using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                    {
                        return sr.ReadToEnd();
                    }
                }
                catch { return null; }
            }, ct);
        }

        public static async Task<byte[]> DownloadImageBytesAsync(string url, CancellationToken ct = default(CancellationToken))
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            return await Task.Run(() =>
            {
                if (ct.IsCancellationRequested) return null;
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "GET";
                    req.Timeout = 10000;
                    req.ReadWriteTimeout = 10000;
                    req.UserAgent = "PodFlow/2.0 (Windows)";

                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (Stream s = resp.GetResponseStream())
                    using (MemoryStream ms = new MemoryStream())
                    {
                        byte[] buf = new byte[16384];
                        int read;
                        while ((read = s.Read(buf, 0, buf.Length)) > 0)
                        {
                            if (ct.IsCancellationRequested) return null;
                            ms.Write(buf, 0, read);
                            if (ms.Length > 10 * 1024 * 1024) break;
                        }
                        byte[] raw = ms.ToArray();
                        return NormalizeCoverImage(raw);
                    }
                }
                catch { return null; }
            }, ct);
        }

        /// <summary>
        /// Validates and normalizes any user-picked or downloaded image (JPG/PNG/BMP/GIF)
        /// into a crisp max-600x600 JPEG ready for fast previewing and iPod .ithmb encoding.
        /// </summary>
        public static byte[] NormalizeCoverImage(byte[] rawBytes)
        {
            if (rawBytes == null || rawBytes.Length < 64) return null;
            try
            {
                using (MemoryStream inMs = new MemoryStream(rawBytes))
                using (Image img = Image.FromStream(inMs))
                {
                    int target = Math.Min(600, Math.Max(img.Width, img.Height));
                    if (target < 100) target = Math.Max(img.Width, img.Height);

                    int w, h;
                    if (img.Width >= img.Height)
                    {
                        w = target;
                        h = Math.Max(1, (int)Math.Round((double)img.Height * target / img.Width));
                    }
                    else
                    {
                        h = target;
                        w = Math.Max(1, (int)Math.Round((double)img.Width * target / img.Height));
                    }

                    using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb))
                    {
                        using (Graphics g = Graphics.FromImage(bmp))
                        {
                            g.Clear(Color.Black);
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.SmoothingMode = SmoothingMode.HighQuality;
                            g.DrawImage(img, 0, 0, w, h);
                        }

                        using (MemoryStream outMs = new MemoryStream())
                        {
                            ImageCodecInfo jpegCodec = GetJpegCodec();
                            if (jpegCodec != null)
                            {
                                EncoderParameters ep = new EncoderParameters(1);
                                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
                                bmp.Save(outMs, jpegCodec, ep);
                            }
                            else
                            {
                                bmp.Save(outMs, ImageFormat.Jpeg);
                            }
                            return outMs.ToArray();
                        }
                    }
                }
            }
            catch { return null; }
        }

        private static ImageCodecInfo GetJpegCodec()
        {
            foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders())
            {
                if (c.MimeType == "image/jpeg") return c;
            }
            return null;
        }
    }
}
