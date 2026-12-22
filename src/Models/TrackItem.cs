using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace PodFlow.Models
{
    public class TrackItem
    {
        public int Id { get; set; }
        public ulong DbId { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }
        public string AlbumArtist { get; set; }
        public string Genre { get; set; }
        public string Composer { get; set; }
        public string Comment { get; set; }
        public int Year { get; set; }
        public int TrackNumber { get; set; }
        public int TotalTracks { get; set; }
        public int DiscNumber { get; set; }
        public int TotalDiscs { get; set; }
        public int LengthMs { get; set; }
        public int Bitrate { get; set; }
        public int SampleRate { get; set; }
        public int PlayCount { get; set; }
        public byte Rating { get; set; }
        public long Size { get; set; }
        public string FileType { get; set; }
        public string IpodPath { get; set; }
        public string AbsolutePath { get; set; }
        public bool ExistsOnDisk { get; set; }
        public bool InDatabase { get; set; }
        public int RowIndex { get; set; }

        public uint MediaType { get; set; }
        public string Category { get; set; } // "music", "movie", "tvshow", "musicvideo", "podcast"
        public bool IsVideo { get; set; }

        // ArtworkDB & mhit artwork link fields (critical for iPod Classic 5G/6G/7G!)
        public uint MhiiLink { get; set; }
        public ushort ArtworkCount { get; set; }
        public uint ArtworkSize { get; set; }
        public byte HasArtworkFlag { get; set; } // 1 = has artwork, 2 = no artwork
        public byte[] ArtworkData { get; set; }
        public bool ArtworkCleared { get; set; }
        public bool ArtworkNeedsSync { get; set; }

        private BitmapImage _cachedThumb;
        private bool _thumbLoaded;

        public void SetArtworkBytes(byte[] bytes)
        {
            ArtworkData = bytes;
            _cachedThumb = null;
            _thumbLoaded = false;
            if (bytes != null && bytes.Length >= 64)
            {
                ArtworkCleared = false;
                ArtworkCount = 1;
                ArtworkSize = (uint)bytes.Length;
                HasArtworkFlag = 1;
            }
            else
            {
                ArtworkCount = 0;
                ArtworkSize = 0;
                MhiiLink = 0;
                HasArtworkFlag = 2;
            }
        }

        public bool HasArtwork
        {
            get { return ArtworkData != null && ArtworkData.Length >= 64; }
        }

        public BitmapImage ThumbImage
        {
            get
            {
                if (_thumbLoaded) return _cachedThumb;
                _thumbLoaded = true;
                if (ArtworkData == null || ArtworkData.Length < 64) return null;
                try
                {
                    using (MemoryStream ms = new MemoryStream(ArtworkData))
                    {
                        BitmapImage img = new BitmapImage();
                        img.BeginInit();
                        img.CacheOption = BitmapCacheOption.OnLoad;
                        img.DecodePixelWidth = 64;
                        img.StreamSource = ms;
                        img.EndInit();
                        img.Freeze();
                        _cachedThumb = img;
                    }
                }
                catch { _cachedThumb = null; }
                return _cachedThumb;
            }
        }

        public BitmapImage ArtworkImage
        {
            get
            {
                if (ArtworkData == null || ArtworkData.Length < 64) return null;
                try
                {
                    using (MemoryStream ms = new MemoryStream(ArtworkData))
                    {
                        BitmapImage img = new BitmapImage();
                        img.BeginInit();
                        img.CacheOption = BitmapCacheOption.OnLoad;
                        img.DecodePixelWidth = 320;
                        img.StreamSource = ms;
                        img.EndInit();
                        img.Freeze();
                        return img;
                    }
                }
                catch { return null; }
            }
        }

        public string FileName
        {
            get
            {
                if (!string.IsNullOrEmpty(AbsolutePath))
                {
                    try { return Path.GetFileName(AbsolutePath); } catch { }
                }
                if (!string.IsNullOrEmpty(IpodPath))
                {
                    try { return Path.GetFileName(IpodPath.Replace(':', '\\')); } catch { }
                }
                return string.Format("TRK{0:D4}.{1}", Id, (FileType ?? "mp3").ToLower());
            }
        }

        public string FolderName
        {
            get
            {
                string p = !string.IsNullOrEmpty(IpodPath) ? IpodPath.Replace(':', '\\') : (AbsolutePath ?? "");
                if (string.IsNullOrEmpty(p)) return "F00";
                try
                {
                    string dir = Path.GetDirectoryName(p);
                    if (!string.IsNullOrEmpty(dir))
                    {
                        string leaf = Path.GetFileName(dir);
                        if (!string.IsNullOrEmpty(leaf)) return leaf;
                    }
                }
                catch { }
                return "F00";
            }
        }

        public string ShortFileLabel
        {
            get { return string.Format("{0}/{1}", FolderName, FileName); }
        }

        public string DisplayTitle
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(Title) && Title != "Untitled Track" && Title != "Unknown Title")
                    return Title;
                return FileName;
            }
        }

        public string DurationFormatted
        {
            get
            {
                if (LengthMs <= 0) return "--:--";
                int totalSec = LengthMs / 1000;
                int h = totalSec / 3600;
                int m = (totalSec % 3600) / 60;
                int s = totalSec % 60;
                if (h > 0)
                    return string.Format("{0}:{1:D2}:{2:D2}", h, m, s);
                return string.Format("{0}:{1:D2}", m, s);
            }
        }

        public string SizeFormatted
        {
            get
            {
                if (Size >= 1024L * 1024L * 1024L)
                    return string.Format("{0:0.00} GB", (double)Size / (1024.0 * 1024.0 * 1024.0));
                if (Size >= 1024L * 1024L)
                    return string.Format("{0:0.1} MB", (double)Size / (1024.0 * 1024.0));
                if (Size >= 1024L)
                    return string.Format("{0} KB", Math.Max(1L, Size / 1024L));
                return string.Format("{0} B", Size);
            }
        }

        public TrackItem()
        {
            Title = "Unknown Title";
            Artist = "Unknown Artist";
            Album = "Unknown Album";
            AlbumArtist = "";
            Genre = "Other";
            Composer = "";
            Comment = "";
            Year = DateTime.Now.Year;
            TrackNumber = 1;
            TotalTracks = 1;
            DiscNumber = 1;
            TotalDiscs = 1;
            Bitrate = 192;
            SampleRate = 44100;
            Category = "music";
            FileType = "MP3";
            MediaType = 1;
            HasArtworkFlag = 2;
            ExistsOnDisk = true;
            InDatabase = true;
        }
    }
}
