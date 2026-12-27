using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Threading;
using Weepogs.Models;
using Weepogs.Database;
using Weepogs.Converter;

namespace Weepogs.Storage
{
    public class IpodRawFileEntry
    {
        public string FileName { get; set; }
        public string RelativePath { get; set; }
        public string AbsolutePath { get; set; }
        public string FolderGroup { get; set; }
        public string Extension { get; set; }
        public long SizeBytes { get; set; }
        public DateTime LastModified { get; set; }
        public string MappedTitle { get; set; }
        public string MappedArtist { get; set; }
        public bool IsMediaFile { get; set; }

        public string SizeFormatted
        {
            get
            {
                if (SizeBytes >= 1024L * 1024L * 1024L)
                    return string.Format("{0:0.00} GB", (double)SizeBytes / (1024.0 * 1024.0 * 1024.0));
                if (SizeBytes >= 1024L * 1024L)
                    return string.Format("{0:0.1} MB", (double)SizeBytes / (1024.0 * 1024.0));
                if (SizeBytes >= 1024L)
                    return string.Format("{0} KB", Math.Max(1L, SizeBytes / 1024L));
                return string.Format("{0} B", SizeBytes);
            }
        }
    }

    public class SaveResult
    {
        public bool Success { get; set; }
        public bool SignedWithHash58 { get; set; }
        public bool NeedsFirewireGuid { get; set; }
        public string Message { get; set; }
    }

    public static class IpodFileManager
    {
        private static readonly Random _rng = new Random();

        private static readonly HashSet<string> SupportedMediaExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp3", ".m4a", ".m4b", ".m4p", ".m4v", ".mp4", ".mov", ".wav", ".aiff", ".aif", ".aac", ".alac", ".flac"
        };

        public static string GenerateIpodFilename(string ext)
        {
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            char[] name = new char[4];
            for (int i = 0; i < 4; i++)
            {
                name[i] = chars[_rng.Next(chars.Length)];
            }
            return new string(name) + "." + ext.ToLowerInvariant().TrimStart('.');
        }

        public static string GetOptimalFFolder(string musicDir, int maxFolders = 50)
        {
            int countLimit = Math.Max(20, Math.Min(50, maxFolders));
            // Prefer existing Fxx directories on the device
            try
            {
                string[] existing = Directory.GetDirectories(musicDir, "F??");
                if (existing.Length >= 20) countLimit = existing.Length;
            }
            catch { }

            int minCount = int.MaxValue;
            string best = "F00";

            for (int i = 0; i < countLimit; i++)
            {
                string fName = string.Format("F{0:D2}", i);
                string fPath = Path.Combine(musicDir, fName);
                if (!Directory.Exists(fPath))
                {
                    try { Directory.CreateDirectory(fPath); return fName; } catch { }
                }

                try
                {
                    int count = Directory.GetFiles(fPath).Length;
                    if (count < minCount)
                    {
                        minCount = count;
                        best = fName;
                    }
                }
                catch { }
            }
            return best;
        }

        public static ParsedItunesDb LoadDatabaseMeta(string ipodRoot)
        {
            if (string.IsNullOrEmpty(ipodRoot) || !Directory.Exists(ipodRoot)) return new ParsedItunesDb();
            string itunesDir = Path.Combine(ipodRoot, "iPod_Control", "iTunes");
            string dbPath = Path.Combine(itunesDir, "iTunesDB");
            string cdbPath = Path.Combine(itunesDir, "iTunesCDB");

            if (File.Exists(dbPath))
            {
                try
                {
                    byte[] bytes = File.ReadAllBytes(dbPath);
                    ParsedItunesDb parsed = ItunesDbParser.ParseFull(bytes, ipodRoot);
                    if (parsed.Tracks.Count > 0 || parsed.DbId != 0) return parsed;
                }
                catch { }
            }

            if (File.Exists(cdbPath))
            {
                try
                {
                    byte[] bytes = File.ReadAllBytes(cdbPath);
                    return ItunesDbParser.ParseFull(bytes, ipodRoot);
                }
                catch { }
            }

            return new ParsedItunesDb();
        }

        public static List<TrackItem> LoadLibrary(string ipodRoot, out ParsedItunesDb metaOut, bool loadArtwork = true)
        {
            metaOut = LoadDatabaseMeta(ipodRoot);
            List<TrackItem> dbTracks = metaOut.Tracks ?? new List<TrackItem>();
            List<TrackItem> diskTracks = ScanMusicDirectory(ipodRoot);

            if (dbTracks.Count == 0)
            {
                if (loadArtwork) ArtworkDbManager.PopulateTrackArtwork(ipodRoot, diskTracks, true);
                return diskTracks;
            }

            Dictionary<string, TrackItem> byAbsPath = new Dictionary<string, TrackItem>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, TrackItem> byFileName = new Dictionary<string, TrackItem>(StringComparer.OrdinalIgnoreCase);
            int maxId = 51;

            foreach (TrackItem t in dbTracks)
            {
                if (t.Id > maxId) maxId = t.Id;
                if (!string.IsNullOrEmpty(t.AbsolutePath)) byAbsPath[t.AbsolutePath] = t;
                if (!string.IsNullOrEmpty(t.FileName)) byFileName[t.FileName] = t;
            }

            foreach (TrackItem diskItem in diskTracks)
            {
                TrackItem existing = null;
                if (!string.IsNullOrEmpty(diskItem.AbsolutePath) && byAbsPath.ContainsKey(diskItem.AbsolutePath))
                    existing = byAbsPath[diskItem.AbsolutePath];
                else if (!string.IsNullOrEmpty(diskItem.FileName) && byFileName.ContainsKey(diskItem.FileName))
                    existing = byFileName[diskItem.FileName];

                if (existing != null)
                {
                    existing.ExistsOnDisk = true;
                    existing.AbsolutePath = diskItem.AbsolutePath;
                    if (string.IsNullOrEmpty(existing.IpodPath)) existing.IpodPath = diskItem.IpodPath;
                    if (existing.Size <= 0) existing.Size = diskItem.Size;

                    if (string.IsNullOrWhiteSpace(existing.Title) || existing.Title.StartsWith("Track ") || existing.Title == "Untitled Track")
                    {
                        if (!string.IsNullOrWhiteSpace(diskItem.Title)) existing.Title = diskItem.Title;
                    }
                    if (string.IsNullOrWhiteSpace(existing.Artist) || existing.Artist == "Unknown Artist")
                    {
                        if (!string.IsNullOrWhiteSpace(diskItem.Artist) && diskItem.Artist != "Unknown Artist")
                            existing.Artist = diskItem.Artist;
                    }
                    if (string.IsNullOrWhiteSpace(existing.Album) || existing.Album == "Unknown Album")
                    {
                        if (!string.IsNullOrWhiteSpace(diskItem.Album) && diskItem.Album != "Unknown Album")
                            existing.Album = diskItem.Album;
                    }
                }
                else
                {
                    diskItem.Id = ++maxId;
                    diskItem.InDatabase = false;
                    dbTracks.Add(diskItem);
                }
            }

            if (loadArtwork)
            {
                ArtworkDbManager.PopulateTrackArtwork(ipodRoot, dbTracks, true);
            }

            return dbTracks;
        }

        public static List<TrackItem> LoadLibrary(string ipodRoot)
        {
            ParsedItunesDb unused;
            return LoadLibrary(ipodRoot, out unused, true);
        }

        public static List<TrackItem> ScanMusicDirectory(string ipodRoot, string ffmpegPath = null)
        {
            List<TrackItem> tracks = new List<TrackItem>();
            if (string.IsNullOrEmpty(ipodRoot) || !Directory.Exists(ipodRoot)) return tracks;

            List<string> candidateFiles = new List<string>();

            string musicDir = Path.Combine(ipodRoot, "iPod_Control", "Music");
            if (Directory.Exists(musicDir))
            {
                try { candidateFiles.AddRange(Directory.GetFiles(musicDir, "*.*", SearchOption.AllDirectories)); } catch { }
            }

            string[] extraDirs = new string[] { "Music", "Videos", "Movies", "Podcasts", "Audiobooks" };
            foreach (string sub in extraDirs)
            {
                string subPath = Path.Combine(ipodRoot, sub);
                if (Directory.Exists(subPath))
                {
                    try { candidateFiles.AddRange(Directory.GetFiles(subPath, "*.*", SearchOption.AllDirectories)); } catch { }
                }
            }

            try { candidateFiles.AddRange(Directory.GetFiles(ipodRoot, "*.*", SearchOption.TopDirectoryOnly)); } catch { }

            HashSet<string> seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int id = 52;

            foreach (string file in candidateFiles)
            {
                if (seenPaths.Contains(file)) continue;
                string ext = Path.GetExtension(file);
                if (string.IsNullOrEmpty(ext) || !SupportedMediaExts.Contains(ext)) continue;
                // Skip macOS resource fork files (._XXXX.mp3)
                string fn = Path.GetFileName(file);
                if (fn.StartsWith("._")) continue;

                seenPaths.Add(file);

                try
                {
                    FileInfo fi = new FileInfo(file);
                    if (fi.Length < 128) continue;

                    bool isVid = ext.Equals(".m4v", StringComparison.OrdinalIgnoreCase) ||
                                 ext.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ||
                                 ext.Equals(".mov", StringComparison.OrdinalIgnoreCase);

                    string rel = file.StartsWith(ipodRoot, StringComparison.OrdinalIgnoreCase)
                        ? file.Substring(ipodRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                        : fn;

                    string title, artist, album, genre;
                    int year, trackNum, durMs, bitrate;
                    ExtractTagsAndDuration(file, ext, fi.Length, isVid, out title, out artist, out album, out genre, out year, out trackNum, out durMs, out bitrate);

                    if (string.IsNullOrWhiteSpace(title))
                        title = Path.GetFileNameWithoutExtension(file);

                    TrackItem item = new TrackItem
                    {
                        Id = id++,
                        Title = title,
                        Artist = !string.IsNullOrWhiteSpace(artist) ? artist : "Unknown Artist",
                        Album = !string.IsNullOrWhiteSpace(album) ? album : (isVid ? "Videos" : "Unknown Album"),
                        Genre = !string.IsNullOrWhiteSpace(genre) ? genre : (isVid ? "Video" : "Music"),
                        Year = year > 1900 ? year : fi.LastWriteTime.Year,
                        TrackNumber = trackNum > 0 ? trackNum : 1,
                        TotalTracks = 1,
                        Size = fi.Length,
                        LengthMs = durMs,
                        Bitrate = bitrate,
                        SampleRate = 44100,
                        FileType = ext.TrimStart('.').ToUpperInvariant(),
                        IpodPath = rel,
                        AbsolutePath = file,
                        ExistsOnDisk = true,
                        InDatabase = false,
                        IsVideo = isVid,
                        MediaType = isVid ? 2u : 1u,
                        Category = isVid ? "movie" : "music"
                    };

                    tracks.Add(item);
                }
                catch { }
            }

            return tracks;
        }

        public static bool ProbeMediaDurationFfmpeg(string ffmpegPath, string filePath, out int lengthMs, out int bitrateKbps, out int sampleRate)
        {
            lengthMs = 0;
            bitrateKbps = 0;
            sampleRate = 44100;
            if (string.IsNullOrEmpty(ffmpegPath) || !File.Exists(filePath)) return false;

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = ffmpegPath,
                    Arguments = string.Format("-hide_banner -i \"{0}\"", filePath),
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardError = true,
                    RedirectStandardOutput = false
                };
                using (Process p = Process.Start(psi))
                {
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(4000);

                    Match dur = Regex.Match(stderr, @"Duration:\s*(\d{2}):(\d{2}):(\d{2})\.(\d{2})");
                    if (dur.Success)
                    {
                        int h = int.Parse(dur.Groups[1].Value);
                        int m = int.Parse(dur.Groups[2].Value);
                        int s = int.Parse(dur.Groups[3].Value);
                        int cs = int.Parse(dur.Groups[4].Value);
                        lengthMs = ((h * 3600 + m * 60 + s) * 1000) + (cs * 10);
                    }

                    Match br = Regex.Match(stderr, @"bitrate:\s*(\d+)\s*kb/s");
                    if (br.Success) bitrateKbps = int.Parse(br.Groups[1].Value);

                    Match sr = Regex.Match(stderr, @"(\d{4,5})\s*Hz");
                    if (sr.Success) sampleRate = int.Parse(sr.Groups[1].Value);

                    return lengthMs > 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private static int EstimateDurationMs(long sizeBytes, bool isVideo)
        {
            if (sizeBytes <= 0) return 180000;
            int bytesPerSec = isVideo ? (450 * 1024 / 8) : (192 * 1024 / 8);
            int sec = (int)Math.Max(5, Math.Min(14400, sizeBytes / Math.Max(1, bytesPerSec)));
            return sec * 1000;
        }

        public static List<IpodRawFileEntry> GetRawIpodFiles(string ipodRoot, List<TrackItem> currentLibrary)
        {
            List<IpodRawFileEntry> entries = new List<IpodRawFileEntry>();
            if (string.IsNullOrEmpty(ipodRoot) || !Directory.Exists(ipodRoot)) return entries;

            Dictionary<string, TrackItem> trackByPath = new Dictionary<string, TrackItem>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, TrackItem> trackByName = new Dictionary<string, TrackItem>(StringComparer.OrdinalIgnoreCase);
            if (currentLibrary != null)
            {
                foreach (TrackItem t in currentLibrary)
                {
                    if (!string.IsNullOrEmpty(t.AbsolutePath)) trackByPath[t.AbsolutePath] = t;
                    if (!string.IsNullOrEmpty(t.FileName)) trackByName[t.FileName] = t;
                }
            }

            try
            {
                string[] allFiles = Directory.GetFiles(ipodRoot, "*.*", SearchOption.AllDirectories);
                foreach (string f in allFiles)
                {
                    try
                    {
                        FileInfo fi = new FileInfo(f);
                        if (fi.Name.StartsWith("._")) continue;
                        string rel = f.StartsWith(ipodRoot, StringComparison.OrdinalIgnoreCase)
                            ? f.Substring(ipodRoot.Length).TrimStart('\\', '/')
                            : fi.Name;
                        string ext = fi.Extension.ToUpperInvariant().TrimStart('.');
                        bool isMedia = SupportedMediaExts.Contains(fi.Extension);

                        TrackItem mapped = null;
                        if (trackByPath.ContainsKey(f)) mapped = trackByPath[f];
                        else if (trackByName.ContainsKey(fi.Name)) mapped = trackByName[fi.Name];

                        string folder = Path.GetDirectoryName(rel);
                        if (string.IsNullOrEmpty(folder)) folder = "Root";

                        entries.Add(new IpodRawFileEntry
                        {
                            FileName = fi.Name,
                            RelativePath = rel,
                            AbsolutePath = f,
                            FolderGroup = folder,
                            Extension = string.IsNullOrEmpty(ext) ? "FILE" : ext,
                            SizeBytes = fi.Length,
                            LastModified = fi.LastWriteTime,
                            MappedTitle = mapped != null ? mapped.DisplayTitle : fi.Name,
                            MappedArtist = mapped != null ? mapped.Artist : "",
                            IsMediaFile = isMedia
                        });
                    }
                    catch { }
                }
            }
            catch { }

            return entries;
        }

        private static void ExtractTagsAndDuration(string file, string ext, long sizeBytes, bool isVid,
            out string title, out string artist, out string album, out string genre,
            out int year, out int trackNum, out int durMs, out int bitrate)
        {
            title = null;
            artist = null;
            album = null;
            genre = null;
            year = 0;
            trackNum = 1;
            durMs = EstimateDurationMs(sizeBytes, isVid);
            bitrate = isVid ? 1500 : 192;

            try
            {
                if (ext.Equals(".mp3", StringComparison.OrdinalIgnoreCase))
                {
                    ExtractMp3Tags(file, out title, out artist, out album, out genre, out year, out trackNum);
                }
                else if (ext.Equals(".m4a", StringComparison.OrdinalIgnoreCase) ||
                         ext.Equals(".m4b", StringComparison.OrdinalIgnoreCase) ||
                         ext.Equals(".m4v", StringComparison.OrdinalIgnoreCase) ||
                         ext.Equals(".mp4", StringComparison.OrdinalIgnoreCase))
                {
                    ExtractMp4Tags(file, out title, out artist, out album, out genre, out durMs);
                    if (durMs <= 0) durMs = EstimateDurationMs(sizeBytes, isVid);
                }
            }
            catch { }
        }

        private static void ExtractMp3Tags(string file, out string title, out string artist, out string album, out string genre, out int year, out int trackNum)
        {
            title = null;
            artist = null;
            album = null;
            genre = null;
            year = 0;
            trackNum = 1;

            using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] header = new byte[10];
                if (fs.Read(header, 0, 10) == 10 && header[0] == 'I' && header[1] == 'D' && header[2] == '3')
                {
                    int versionMajor = header[3];
                    int tagSize = ((header[6] & 0x7F) << 21) | ((header[7] & 0x7F) << 14) | ((header[8] & 0x7F) << 7) | (header[9] & 0x7F);
                    int toRead = Math.Min(Math.Max(tagSize, 4096), (int)Math.Min(262144, fs.Length - 10));
                    if (toRead > 0)
                    {
                        byte[] tagData = new byte[toRead];
                        int read = fs.Read(tagData, 0, toRead);

                        if (versionMajor == 2)
                        {
                            title = ReadId3v22Frame(tagData, read, "TT2");
                            artist = ReadId3v22Frame(tagData, read, "TP1");
                            album = ReadId3v22Frame(tagData, read, "TAL");
                            genre = ReadId3v22Frame(tagData, read, "TCO");
                        }
                        else
                        {
                            title = ReadId3v2Frame(tagData, read, "TIT2", versionMajor);
                            artist = ReadId3v2Frame(tagData, read, "TPE1", versionMajor);
                            album = ReadId3v2Frame(tagData, read, "TALB", versionMajor);
                            genre = ReadId3v2Frame(tagData, read, "TCON", versionMajor);
                            string yrStr = ReadId3v2Frame(tagData, read, "TYER", versionMajor) ?? ReadId3v2Frame(tagData, read, "TDRC", versionMajor);
                            if (!string.IsNullOrEmpty(yrStr) && yrStr.Length >= 4) int.TryParse(yrStr.Substring(0, 4), out year);
                            string trkStr = ReadId3v2Frame(tagData, read, "TRCK", versionMajor);
                            if (!string.IsNullOrEmpty(trkStr))
                            {
                                string first = trkStr.Split('/')[0];
                                int.TryParse(first, out trackNum);
                            }
                        }
                    }
                }

                if ((string.IsNullOrEmpty(title) || string.IsNullOrEmpty(artist)) && fs.Length >= 128)
                {
                    fs.Seek(-128, SeekOrigin.End);
                    byte[] id3v1 = new byte[128];
                    if (fs.Read(id3v1, 0, 128) == 128 && id3v1[0] == 'T' && id3v1[1] == 'A' && id3v1[2] == 'G')
                    {
                        if (string.IsNullOrEmpty(title)) title = ItunesDbParser.CleanString(Encoding.Default.GetString(id3v1, 3, 30));
                        if (string.IsNullOrEmpty(artist)) artist = ItunesDbParser.CleanString(Encoding.Default.GetString(id3v1, 33, 30));
                        if (string.IsNullOrEmpty(album)) album = ItunesDbParser.CleanString(Encoding.Default.GetString(id3v1, 63, 30));
                    }
                }
            }
        }

        private static string ReadId3v22Frame(byte[] data, int length, string frameId3)
        {
            byte[] idBytes = Encoding.ASCII.GetBytes(frameId3);
            for (int i = 0; i <= length - 6; i++)
            {
                if (data[i] == idBytes[0] && data[i + 1] == idBytes[1] && data[i + 2] == idBytes[2])
                {
                    int frameSize = (data[i + 3] << 16) | (data[i + 4] << 8) | data[i + 5];
                    if (frameSize <= 1 || i + 6 + frameSize > length) continue;
                    int enc = data[i + 6];
                    return DecodeId3String(data, i + 7, frameSize - 1, enc);
                }
            }
            return null;
        }

        private static string ReadId3v2Frame(byte[] data, int length, string frameId, int versionMajor)
        {
            byte[] idBytes = Encoding.ASCII.GetBytes(frameId);
            for (int i = 0; i <= length - 10; i++)
            {
                if (data[i] == idBytes[0] && data[i + 1] == idBytes[1] && data[i + 2] == idBytes[2] && data[i + 3] == idBytes[3])
                {
                    int frameSize;
                    if (versionMajor == 4)
                        frameSize = ((data[i + 4] & 0x7F) << 21) | ((data[i + 5] & 0x7F) << 14) | ((data[i + 6] & 0x7F) << 7) | (data[i + 7] & 0x7F);
                    else
                        frameSize = (data[i + 4] << 24) | (data[i + 5] << 16) | (data[i + 6] << 8) | data[i + 7];

                    if (frameSize <= 1 || frameSize > 8192 || i + 10 + frameSize > length) continue;
                    int enc = data[i + 10];
                    string decoded = DecodeId3String(data, i + 11, frameSize - 1, enc);
                    if (!string.IsNullOrEmpty(decoded)) return decoded;
                }
            }
            return null;
        }

        private static string DecodeId3String(byte[] data, int start, int len, int enc)
        {
            if (len <= 0 || start + len > data.Length) return null;
            try
            {
                string raw;
                if (enc == 1)
                {
                    if (len >= 2 && data[start] == 0xFF && data[start + 1] == 0xFE)
                        raw = Encoding.Unicode.GetString(data, start + 2, len - 2);
                    else if (len >= 2 && data[start] == 0xFE && data[start + 1] == 0xFF)
                        raw = Encoding.BigEndianUnicode.GetString(data, start + 2, len - 2);
                    else
                        raw = Encoding.Unicode.GetString(data, start, len);
                }
                else if (enc == 2) raw = Encoding.BigEndianUnicode.GetString(data, start, len);
                else if (enc == 3) raw = Encoding.UTF8.GetString(data, start, len);
                else raw = Encoding.GetEncoding("ISO-8859-1").GetString(data, start, len);
                return ItunesDbParser.CleanString(raw);
            }
            catch { return null; }
        }

        private static void ExtractMp4Tags(string file, out string title, out string artist, out string album, out string genre, out int durMs)
        {
            title = null;
            artist = null;
            album = null;
            genre = null;
            durMs = 0;

            using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                int bufSize = (int)Math.Min(262144L, fs.Length);
                byte[] buf = new byte[bufSize];
                int read = fs.Read(buf, 0, buf.Length);

                title = SearchMp4AtomText(buf, read, "\xA9nam");
                artist = SearchMp4AtomText(buf, read, "\xA9ART");
                album = SearchMp4AtomText(buf, read, "\xA9alb");
                genre = SearchMp4AtomText(buf, read, "\xA9gen");
                durMs = ExtractMp4MvhdDurationMs(buf, read);

                if ((string.IsNullOrEmpty(title) || durMs <= 0) && fs.Length > 262144L)
                {
                    fs.Seek(-Math.Min(262144L, fs.Length), SeekOrigin.End);
                    read = fs.Read(buf, 0, buf.Length);
                    if (string.IsNullOrEmpty(title)) title = SearchMp4AtomText(buf, read, "\xA9nam");
                    if (string.IsNullOrEmpty(artist)) artist = SearchMp4AtomText(buf, read, "\xA9ART");
                    if (string.IsNullOrEmpty(album)) album = SearchMp4AtomText(buf, read, "\xA9alb");
                    if (string.IsNullOrEmpty(genre)) genre = SearchMp4AtomText(buf, read, "\xA9gen");
                    if (durMs <= 0) durMs = ExtractMp4MvhdDurationMs(buf, read);
                }
            }
        }

        private static int ExtractMp4MvhdDurationMs(byte[] data, int length)
        {
            for (int i = 4; i <= length - 28; i++)
            {
                if (data[i] == 'm' && data[i + 1] == 'v' && data[i + 2] == 'h' && data[i + 3] == 'd')
                {
                    byte ver = data[i + 4];
                    if (ver == 0 && i + 24 <= length)
                    {
                        uint timescale = ReadUInt32BE(data, i + 16);
                        uint duration = ReadUInt32BE(data, i + 20);
                        if (timescale > 0 && duration > 0)
                            return (int)Math.Min(int.MaxValue, ((ulong)duration * 1000UL) / timescale);
                    }
                    else if (ver == 1 && i + 36 <= length)
                    {
                        uint timescale = ReadUInt32BE(data, i + 24);
                        ulong duration = ((ulong)ReadUInt32BE(data, i + 28) << 32) | ReadUInt32BE(data, i + 32);
                        if (timescale > 0 && duration > 0)
                            return (int)Math.Min(int.MaxValue, (duration * 1000UL) / timescale);
                    }
                }
            }
            return 0;
        }

        private static uint ReadUInt32BE(byte[] b, int o)
        {
            return ((uint)b[o] << 24) | ((uint)b[o + 1] << 16) | ((uint)b[o + 2] << 8) | b[o + 3];
        }

        private static string SearchMp4AtomText(byte[] data, int length, string atomName)
        {
            byte[] nameBytes = Encoding.GetEncoding("ISO-8859-1").GetBytes(atomName);
            for (int i = 0; i <= length - 24; i++)
            {
                if (data[i] == nameBytes[0] && data[i + 1] == nameBytes[1] && data[i + 2] == nameBytes[2] && data[i + 3] == nameBytes[3])
                {
                    for (int j = i + 4; j <= i + 32 && j <= length - 16; j++)
                    {
                        if (data[j] == 'd' && data[j + 1] == 'a' && data[j + 2] == 't' && data[j + 3] == 'a')
                        {
                            int dataSize = (data[j - 4] << 24) | (data[j - 3] << 16) | (data[j - 2] << 8) | data[j - 1];
                            int textLen = Math.Min(Math.Max(0, dataSize - 16), 512);
                            if (textLen > 0 && j + 12 + textLen <= length)
                                return ItunesDbParser.CleanString(Encoding.UTF8.GetString(data, j + 12, textLen));
                        }
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Safely writes a libgpod-compliant, Hash58-signed iTunesDB with immutable original backup
        /// and timestamped rollback snapshots. Refuses to overwrite a Hash58-protected iPod without a valid FireWire GUID!
        /// </summary>
        public static SaveResult SaveLibrary(IpodDevice device, List<TrackItem> tracks, ParsedItunesDb existingMeta = null, bool forceAllowUnsigned = false, bool forceRewriteArtwork = false)
        {
            if (device == null || string.IsNullOrEmpty(device.RootPath))
                return new SaveResult { Success = false, Message = "No iPod selected." };

            string guid = ItunesDbHash58.NormalizeFirewireGuid(device.FirewireGuid);
            if (device.RequiresHash58 && string.IsNullOrEmpty(guid) && !forceAllowUnsigned)
            {
                return new SaveResult
                {
                    Success = false,
                    NeedsFirewireGuid = true,
                    Message = "FireWire GUID is required to sign the iTunesDB for this iPod model (Classic 6G/6.5G/7G or Nano 3G/4G)."
                };
            }

            IpodDevice.EnsureInitialized(device.RootPath, device.MusicDirsCount);
            string itunesDir = Path.Combine(device.RootPath, "iPod_Control", "iTunes");
            if (!Directory.Exists(itunesDir)) Directory.CreateDirectory(itunesDir);

            string itunesDbPath = Path.Combine(itunesDir, "iTunesDB");
            string origBackupPath = Path.Combine(itunesDir, "iTunesDB.weepogs_orig");
            string legacyBackupPath = Path.Combine(itunesDir, "iTunesDB.podflow_orig");

            // Immutable original backup - NEVER overwritten once created!
            if (File.Exists(itunesDbPath))
            {
                if (!File.Exists(origBackupPath) && !File.Exists(legacyBackupPath))
                {
                    try { File.Copy(itunesDbPath, origBackupPath, false); } catch { }
                }

                // Rolling timestamped backup (keep last 5)
                try
                {
                    string bakDir = Path.Combine(itunesDir, "Weepogs_Backups");
                    Directory.CreateDirectory(bakDir);
                    string stamp = Path.Combine(bakDir, string.Format("iTunesDB_{0}.bak", DateTime.Now.ToString("yyyyMMdd_HHmmss")));
                    File.Copy(itunesDbPath, stamp, true);

                    string[] oldBaks = Directory.GetFiles(bakDir, "iTunesDB_*.bak");
                    if (oldBaks.Length > 5)
                    {
                        Array.Sort(oldBaks, StringComparer.OrdinalIgnoreCase);
                        for (int i = 0; i < oldBaks.Length - 5; i++)
                        {
                            try { File.Delete(oldBaks[i]); } catch { }
                        }
                    }
                }
                catch { }
            }

            if (existingMeta == null) existingMeta = LoadDatabaseMeta(device.RootPath);

            // SMART ARTWORKDB HANDLING:
            // Avoid rewriting tens of megabytes of .ithmb thumbnails on slow iPod HDDs when artwork hasn't changed!
            string artDbPath = Path.Combine(device.RootPath, "iPod_Control", "Artwork", "ArtworkDB");
            bool artDbExists = File.Exists(artDbPath);
            bool needArtworkRewrite = forceRewriteArtwork || !artDbExists;

            if (!needArtworkRewrite)
            {
                foreach (TrackItem t in tracks)
                {
                    if (t.ArtworkCleared || t.ArtworkNeedsSync || (t.HasArtwork && t.MhiiLink == 0))
                    {
                        needArtworkRewrite = true;
                        break;
                    }
                }
            }

            if (needArtworkRewrite)
            {
                // Populate any unloaded artwork from existing ArtworkDB/.ithmb & embedded tags,
                // then write ArtworkDB + .ithmb FIRST so every track's MhiiLink / ArtworkCount / ArtworkSize / HasArtworkFlag
                // is finalized before generating and Hash58-signing iTunesDB!
                ArtworkDbManager.PopulateTrackArtwork(device.RootPath, tracks, true);
                bool anyTrackHasArt = false;
                foreach (TrackItem t in tracks)
                {
                    if (t.ArtworkData != null && t.ArtworkData.Length >= 64) { anyTrackHasArt = true; break; }
                }
                if (anyTrackHasArt)
                {
                    ArtworkDbManager.WriteArtworkDbAndIthmb(device, tracks);
                }
            }

            byte[] dbBytes = ItunesDbWriter.Generate(tracks, existingMeta.Playlists, guid, existingMeta);

            // Durable atomic write with large buffer + single Flush(true) (avoids SCSI FUA stalls on iPod HDDs!)
            string tmpPath = itunesDbPath + ".weepogs_tmp";
            using (FileStream fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None, 262144))
            {
                fs.Write(dbBytes, 0, dbBytes.Length);
                fs.Flush(true);
            }
            if (File.Exists(itunesDbPath)) File.Delete(itunesDbPath);
            File.Move(tmpPath, itunesDbPath);

            bool signed = !string.IsNullOrEmpty(guid) && ItunesDbHash58.VerifyHash58(dbBytes, guid);
            return new SaveResult
            {
                Success = true,
                SignedWithHash58 = signed,
                Message = signed ? "Saved & signed (Hash58)." : "Saved iTunesDB."
            };
        }

        public static string FindAvailableBackupPath(string ipodRoot)
        {
            if (string.IsNullOrEmpty(ipodRoot)) return null;
            string itunesDir = Path.Combine(ipodRoot, "iPod_Control", "iTunes");
            string orig = Path.Combine(itunesDir, "iTunesDB.weepogs_orig");
            if (File.Exists(orig)) return orig;

            string legacyOrig = Path.Combine(itunesDir, "iTunesDB.podflow_orig");
            if (File.Exists(legacyOrig)) return legacyOrig;

            string bak = Path.Combine(itunesDir, "iTunesDB.bak");
            if (File.Exists(bak)) return bak;

            string[] bakDirs = new string[]
            {
                Path.Combine(itunesDir, "Weepogs_Backups"),
                Path.Combine(itunesDir, "PodFlow_Backups")
            };
            foreach (string bakDir in bakDirs)
            {
                if (Directory.Exists(bakDir))
                {
                    string[] baks = Directory.GetFiles(bakDir, "iTunesDB_*.bak");
                    if (baks.Length > 0)
                    {
                        Array.Sort(baks, StringComparer.OrdinalIgnoreCase);
                        return baks[baks.Length - 1];
                    }
                }
            }
            return null;
        }

        public static bool RestoreBackup(string ipodRoot, out string restoredFrom)
        {
            restoredFrom = FindAvailableBackupPath(ipodRoot);
            if (string.IsNullOrEmpty(restoredFrom) || !File.Exists(restoredFrom)) return false;

            string itunesDbPath = Path.Combine(ipodRoot, "iPod_Control", "iTunes", "iTunesDB");
            File.Copy(restoredFrom, itunesDbPath, true);

            // Also restore original ArtworkDB backup if present (supports both weepogs & legacy backups)
            string artDir = Path.Combine(ipodRoot, "iPod_Control", "Artwork");
            string artDb = Path.Combine(artDir, "ArtworkDB");
            string artOrig = Path.Combine(artDir, "ArtworkDB.weepogs_orig");
            if (!File.Exists(artOrig)) artOrig = Path.Combine(artDir, "ArtworkDB.podflow_orig");
            if (File.Exists(artOrig))
            {
                try { File.Copy(artOrig, artDb, true); } catch { }
            }
            return true;
        }

        /// <summary>
        /// Merges newly copied tracks into the loaded library while deduplicating by AbsolutePath / IpodPath
        /// so ScanMusicDirectory never creates duplicate video/song entries in iTunesDB.
        /// </summary>
        public static void MergeTracksWithoutDuplicates(List<TrackItem> library, IEnumerable<TrackItem> newlyAdded)
        {
            if (library == null || newlyAdded == null) return;
            foreach (TrackItem added in newlyAdded)
            {
                if (added == null) continue;
                library.RemoveAll(existing =>
                    (!string.IsNullOrEmpty(added.AbsolutePath) && string.Equals(existing.AbsolutePath, added.AbsolutePath, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(added.IpodPath) && string.Equals(existing.IpodPath, added.IpodPath, StringComparison.OrdinalIgnoreCase)));
                library.Add(added);
            }
        }

        public static TrackItem CopyFileToIpodOnly(IpodDevice device, string sourceFilePath, string ffmpegPath = null,
            string customTitle = null, string customArtist = null, string customAlbum = null, string customCategory = null,
            Action<long, long> onCopyProgress = null, CancellationToken ct = default(CancellationToken),
            string customTvShow = null, int customSeason = 0, int customEpisode = 0, byte[] customArtBytes = null)
        {
            if (!File.Exists(sourceFilePath)) throw new FileNotFoundException("File not found", sourceFilePath);

            FileInfo srcInfo = new FileInfo(sourceFilePath);
            // Verify available free space BEFORE copying large video files!
            try
            {
                string driveRoot = Path.GetPathRoot(device.RootPath);
                if (!string.IsNullOrEmpty(driveRoot))
                {
                    DriveInfo di = new DriveInfo(driveRoot);
                    if (di.IsReady && di.AvailableFreeSpace < srcInfo.Length + (4L * 1024L * 1024L))
                    {
                        throw new IOException(string.Format("Not enough free space on iPod ({0:0.1} MB free, need {1:0.1} MB).",
                            di.AvailableFreeSpace / (1024.0 * 1024.0), srcInfo.Length / (1024.0 * 1024.0)));
                    }
                }
            }
            catch (IOException) { throw; }
            catch { }

            string ext = Path.GetExtension(sourceFilePath);
            bool isVid = ext.Equals(".m4v", StringComparison.OrdinalIgnoreCase) ||
                         ext.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ||
                         ext.Equals(".mov", StringComparison.OrdinalIgnoreCase);

            // Probe tags, duration & cover art on the LOCAL PC file FIRST (never hammer the iPod USB HDD right after writing!)
            string tagTitle, tagArtist, tagAlbum, tagGenre;
            int year, trackNum, durMs, bitrate;
            ExtractTagsAndDuration(sourceFilePath, ext, srcInfo.Length, isVid, out tagTitle, out tagArtist, out tagAlbum, out tagGenre, out year, out trackNum, out durMs, out bitrate);

            int sampleRate = 44100;
            if (!string.IsNullOrEmpty(ffmpegPath) && File.Exists(ffmpegPath))
            {
                int probedMs, probedBr, probedSr;
                if (ProbeMediaDurationFfmpeg(ffmpegPath, sourceFilePath, out probedMs, out probedBr, out probedSr))
                {
                    if (probedMs > 0) durMs = probedMs;
                    if (probedBr > 0) bitrate = probedBr;
                    if (probedSr > 0) sampleRate = probedSr;
                }
            }

            byte[] embeddedArt = (customArtBytes != null && customArtBytes.Length >= 64)
                ? customArtBytes
                : ArtworkDbManager.ExtractEmbeddedCoverArt(sourceFilePath);

            // Videos without embedded cover art automatically get a crisp poster frame captured on PC before syncing!
            if (isVid && (embeddedArt == null || embeddedArt.Length < 64) && !string.IsNullOrEmpty(ffmpegPath))
            {
                embeddedArt = VideoConverter.ExtractVideoThumbnailBytes(ffmpegPath, sourceFilePath, durMs, 0.15);
            }

            IpodDevice.EnsureInitialized(device.RootPath, device.MusicDirsCount);
            string musicDir = Path.Combine(device.RootPath, "iPod_Control", "Music");

            string fFolder = GetOptimalFFolder(musicDir, device.MusicDirsCount);
            string targetFolder = Path.Combine(musicDir, fFolder);

            string targetFileName;
            string targetPath;
            do
            {
                targetFileName = GenerateIpodFilename(ext);
                targetPath = Path.Combine(targetFolder, targetFileName);
            } while (File.Exists(targetPath));

            // Gentle sequential 256KB chunked copy with single Flush(true) at end so slow iPod 1.8" HDDs never hit USB timeouts!
            CopyFileChunkedToIpod(sourceFilePath, targetPath, srcInfo.Length, onCopyProgress, ct);

            string finalCat = TrackItem.NormalizeCategoryKey(!string.IsNullOrEmpty(customCategory) ? customCategory : (isVid ? "movie" : "music"), isVid);
            bool finalIsVid = isVid || TrackItem.IsVideoCategoryKey(finalCat);
            uint mediaType = TrackItem.CategoryKeyToMediaType(finalCat, finalIsVid);

            string finalTitle = !string.IsNullOrWhiteSpace(customTitle) ? customTitle.Trim()
                : (!string.IsNullOrWhiteSpace(tagTitle) ? tagTitle : Path.GetFileNameWithoutExtension(sourceFilePath));
            string finalTvShow = !string.IsNullOrWhiteSpace(customTvShow) ? customTvShow.Trim() : "";
            string finalArtist = !string.IsNullOrWhiteSpace(customArtist) ? customArtist.Trim()
                : (!string.IsNullOrWhiteSpace(finalTvShow) ? finalTvShow
                : (!string.IsNullOrWhiteSpace(tagArtist) ? tagArtist : "Unknown Artist"));
            string finalAlbum = !string.IsNullOrWhiteSpace(customAlbum) ? customAlbum.Trim()
                : (!string.IsNullOrWhiteSpace(finalTvShow) ? finalTvShow
                : (!string.IsNullOrWhiteSpace(tagAlbum) ? tagAlbum : (finalIsVid ? "Videos" : "Unknown Album")));
            string finalGenre = !string.IsNullOrWhiteSpace(tagGenre) ? tagGenre : (finalIsVid ? "Video" : "Music");
            string finalTvEp = (finalCat == "tvshow" && (customSeason > 0 || customEpisode > 0))
                ? (customSeason > 0 && customEpisode > 0
                    ? string.Format("S{0:D2}E{1:D2}", customSeason, customEpisode)
                    : (customEpisode > 0 ? string.Format("E{0:D2}", customEpisode) : ""))
                : "";

            string relPath = string.Format("iPod_Control\\Music\\{0}\\{1}", fFolder, targetFileName);

            TrackItem newTrack = new TrackItem
            {
                Title = finalTitle,
                Artist = finalArtist,
                Album = finalAlbum,
                Genre = finalGenre,
                TvShow = finalTvShow,
                TvEpisode = finalTvEp,
                SeasonNumber = Math.Max(0, customSeason),
                EpisodeNumber = Math.Max(0, customEpisode),
                Year = year > 1900 ? year : DateTime.Now.Year,
                TrackNumber = trackNum > 0 ? trackNum : 1,
                TotalTracks = 1,
                Size = srcInfo.Length,
                LengthMs = durMs > 0 ? durMs : EstimateDurationMs(srcInfo.Length, finalIsVid),
                Bitrate = bitrate > 0 ? bitrate : (finalIsVid ? 1500 : 192),
                SampleRate = sampleRate,
                FileType = ext.TrimStart('.').ToUpperInvariant(),
                IpodPath = relPath,
                AbsolutePath = targetPath,
                ExistsOnDisk = true,
                InDatabase = true,
                IsVideo = finalIsVid,
                MediaType = mediaType,
                Category = finalCat
            };
            if (embeddedArt != null && embeddedArt.Length >= 64)
            {
                newTrack.SetArtworkBytes(embeddedArt);
                newTrack.ArtworkNeedsSync = true;
            }
            return newTrack;
        }

        private static void CopyFileChunkedToIpod(string srcPath, string dstPath, long totalBytes, Action<long, long> onProgress, CancellationToken ct)
        {
            const int bufSize = 262144; // 256 KB sequential chunks
            byte[] buffer = new byte[bufSize];
            long copied = 0;
            bool completed = false;

            try
            {
                using (FileStream src = new FileStream(srcPath, FileMode.Open, FileAccess.Read, FileShare.Read, bufSize, FileOptions.SequentialScan))
                using (FileStream dst = new FileStream(dstPath, FileMode.Create, FileAccess.Write, FileShare.None, bufSize))
                {
                    int read;
                    int reportCounter = 0;
                    while ((read = src.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        if (ct.IsCancellationRequested) throw new OperationCanceledException("Transfer cancelled.");
                        dst.Write(buffer, 0, read);
                        copied += read;
                        reportCounter++;
                        if (onProgress != null && (reportCounter % 4 == 0 || copied >= totalBytes))
                        {
                            onProgress(copied, totalBytes);
                        }
                    }
                    dst.Flush(true);
                }
                completed = true;
            }
            finally
            {
                if (!completed && File.Exists(dstPath))
                {
                    try { File.Delete(dstPath); } catch { }
                }
            }
        }

        public static SaveResult UpdateTrackMetadata(IpodDevice device, TrackItem updated)
        {
            bool artChanged = updated.ArtworkCleared || updated.ArtworkNeedsSync;
            ParsedItunesDb meta;
            List<TrackItem> library = LoadLibrary(device.RootPath, out meta, artChanged);
            TrackItem match = library.Find(t => t.Id == updated.Id || (!string.IsNullOrEmpty(t.AbsolutePath) && string.Equals(t.AbsolutePath, updated.AbsolutePath, StringComparison.OrdinalIgnoreCase)));
            if (match != null)
            {
                match.Title = updated.Title;
                match.Artist = updated.Artist;
                match.Album = updated.Album;
                match.Genre = updated.Genre;
                match.Category = TrackItem.NormalizeCategoryKey(updated.Category, updated.IsVideo);
                match.IsVideo = updated.IsVideo || TrackItem.IsVideoCategoryKey(match.Category);
                match.MediaType = TrackItem.CategoryKeyToMediaType(match.Category, match.IsVideo);
                match.TvShow = updated.TvShow ?? "";
                match.TvEpisode = updated.TvEpisode ?? "";
                match.TvNetwork = updated.TvNetwork ?? "";
                match.SeasonNumber = Math.Max(0, updated.SeasonNumber);
                match.EpisodeNumber = Math.Max(0, updated.EpisodeNumber);
                if (updated.ArtworkCleared)
                {
                    match.SetArtworkBytes(null);
                    match.ArtworkCleared = true;
                }
                else if (updated.ArtworkNeedsSync && updated.ArtworkData != null && updated.ArtworkData.Length >= 64)
                {
                    match.SetArtworkBytes(updated.ArtworkData);
                    match.ArtworkNeedsSync = true;
                }
            }
            return SaveLibrary(device, library, meta, false, artChanged);
        }

        public static SaveResult DeleteTrack(IpodDevice device, TrackItem target)
        {
            ParsedItunesDb meta;
            List<TrackItem> library = LoadLibrary(device.RootPath, out meta, false);
            TrackItem match = library.Find(t => t.Id == target.Id || (!string.IsNullOrEmpty(target.AbsolutePath) && string.Equals(t.AbsolutePath, target.AbsolutePath, StringComparison.OrdinalIgnoreCase)));
            if (match != null)
            {
                library.Remove(match);
            }
            SaveResult res = SaveLibrary(device, library, meta, false, false);
            // Only delete the physical file AFTER the signed iTunesDB saved successfully!
            if (res.Success && match != null && !string.IsNullOrEmpty(match.AbsolutePath) && File.Exists(match.AbsolutePath))
            {
                try { File.Delete(match.AbsolutePath); } catch { }
            }
            return res;
        }

        public static string ExportTrack(TrackItem track, string destFolder)
        {
            if (string.IsNullOrEmpty(track.AbsolutePath) || !File.Exists(track.AbsolutePath))
                throw new FileNotFoundException("File not found on iPod");

            string safeArtist = CleanPath(track.Artist ?? "Unknown Artist");
            string safeAlbum = CleanPath(track.Album ?? "Unknown Album");
            string safeTitle = CleanPath(track.DisplayTitle ?? "Untitled");
            string ext = Path.GetExtension(track.AbsolutePath);

            string folder = Path.Combine(destFolder, safeArtist, safeAlbum);
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

            string destFile = Path.Combine(folder, string.Format("{0:D2} - {1}{2}", track.TrackNumber > 0 ? track.TrackNumber : 1, safeTitle, ext));
            File.Copy(track.AbsolutePath, destFile, true);
            return destFile;
        }

        private static string CleanPath(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Unknown";
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name.Trim();
        }
    }
}
