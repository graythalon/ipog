using System;
using System.IO;
using System.Collections.Generic;
using System.Windows.Media.Imaging;
using PodFlow.Storage;

namespace PodFlow.Models
{
    public class AlbumArtGroup
    {
        public string GroupKey { get; set; }
        public string AlbumTitle { get; set; }
        public string ArtistName { get; set; }
        public string SampleSongTitle { get; set; }
        public List<TrackItem> Tracks { get; set; }

        public bool IsVideoGroup { get; set; }
        public string VideoCategory { get; set; }
        public string VideoFilePath { get; set; }
        public int VideoDurationMs { get; set; }
        public int FrameCaptureStep { get; set; }

        public byte[] ExistingArtBytes { get; set; }
        public byte[] PendingArtBytes { get; set; }
        public bool IsApproved { get; set; }
        public bool IsFetching { get; set; }
        public string MatchCaption { get; set; }

        public List<ArtworkSearchCandidate> Candidates { get; set; }
        public int CandidateIndex { get; set; }

        public AlbumArtGroup()
        {
            Tracks = new List<TrackItem>();
            Candidates = new List<ArtworkSearchCandidate>();
            CandidateIndex = -1;
        }

        public bool HasExistingArt
        {
            get { return ExistingArtBytes != null && ExistingArtBytes.Length >= 64; }
        }

        public bool HasPendingArt
        {
            get { return PendingArtBytes != null && PendingArtBytes.Length >= 64; }
        }

        public bool HasAnyArt
        {
            get { return HasPendingArt || HasExistingArt; }
        }

        public byte[] ActiveDisplayBytes
        {
            get { return HasPendingArt ? PendingArtBytes : ExistingArtBytes; }
        }

        public BitmapImage CreateDisplayBitmap()
        {
            byte[] data = ActiveDisplayBytes;
            if (data == null || data.Length < 64) return null;
            try
            {
                using (MemoryStream ms = new MemoryStream(data))
                {
                    BitmapImage img = new BitmapImage();
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.DecodePixelWidth = 180;
                    img.StreamSource = ms;
                    img.EndInit();
                    img.Freeze();
                    return img;
                }
            }
            catch { return null; }
        }

        public string CategoryTagLabel
        {
            get
            {
                if (!IsVideoGroup) return "";
                return TrackItem.CategoryKeyToDisplayLabel(VideoCategory, true);
            }
        }

        public static List<AlbumArtGroup> BuildGroupsFromLibrary(List<TrackItem> library)
        {
            List<AlbumArtGroup> groups = new List<AlbumArtGroup>();
            Dictionary<string, AlbumArtGroup> map = new Dictionary<string, AlbumArtGroup>(StringComparer.OrdinalIgnoreCase);

            if (library == null) return groups;

            foreach (TrackItem t in library)
            {
                if (t.IsVideo)
                {
                    string vCat = TrackItem.NormalizeCategoryKey(t.Category, true);
                    string key;
                    string cardTitle;
                    string cardSub;

                    if (vCat == "tvshow")
                    {
                        string showName = !string.IsNullOrWhiteSpace(t.TvShow) ? t.TvShow.Trim() : "";
                        if (string.IsNullOrEmpty(showName) && !string.IsNullOrWhiteSpace(t.Album) &&
                            !t.Album.Equals("Videos", StringComparison.OrdinalIgnoreCase) &&
                            !t.Album.Equals("Unknown Album", StringComparison.OrdinalIgnoreCase))
                            showName = t.Album.Trim();
                        if (string.IsNullOrEmpty(showName) && !string.IsNullOrWhiteSpace(t.Artist) &&
                            !t.Artist.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase))
                            showName = t.Artist.Trim();

                        if (!string.IsNullOrEmpty(showName))
                        {
                            key = "TV|" + showName;
                            cardTitle = showName;
                            cardSub = "TV Show";
                        }
                        else
                        {
                            key = "VID|" + (t.AbsolutePath ?? t.Id.ToString());
                            cardTitle = t.DisplayTitle;
                            cardSub = "TV Show";
                        }
                    }
                    else if (vCat == "videopodcast")
                    {
                        string podName = (!string.IsNullOrWhiteSpace(t.Album) &&
                            !t.Album.Equals("Videos", StringComparison.OrdinalIgnoreCase) &&
                            !t.Album.Equals("Unknown Album", StringComparison.OrdinalIgnoreCase))
                            ? t.Album.Trim()
                            : "";
                        if (!string.IsNullOrEmpty(podName))
                        {
                            key = "VPOD|" + podName;
                            cardTitle = podName;
                            cardSub = "Video Podcast";
                        }
                        else
                        {
                            key = "VID|" + (t.AbsolutePath ?? t.Id.ToString());
                            cardTitle = t.DisplayTitle;
                            cardSub = "Video Podcast";
                        }
                    }
                    else
                    {
                        string uniqueId = !string.IsNullOrEmpty(t.IpodPath)
                            ? t.IpodPath
                            : (!string.IsNullOrEmpty(t.AbsolutePath) ? t.AbsolutePath : t.Id.ToString());
                        key = "VID|" + uniqueId;
                        cardTitle = t.DisplayTitle;
                        string sub = t.VideoDetailSubtitle;
                        cardSub = !string.IsNullOrWhiteSpace(sub) ? sub : TrackItem.CategoryKeyToDisplayLabel(vCat, true);
                    }

                    AlbumArtGroup vGrp;
                    if (!map.TryGetValue(key, out vGrp))
                    {
                        vGrp = new AlbumArtGroup
                        {
                            GroupKey = key,
                            AlbumTitle = cardTitle,
                            ArtistName = cardSub,
                            SampleSongTitle = t.DisplayTitle,
                            IsVideoGroup = true,
                            VideoCategory = vCat
                        };
                        map[key] = vGrp;
                        groups.Add(vGrp);
                    }

                    vGrp.Tracks.Add(t);
                    if (string.IsNullOrEmpty(vGrp.VideoFilePath) && !string.IsNullOrEmpty(t.AbsolutePath) && File.Exists(t.AbsolutePath))
                    {
                        vGrp.VideoFilePath = t.AbsolutePath;
                        vGrp.VideoDurationMs = t.LengthMs;
                    }
                    if (vGrp.ExistingArtBytes == null && t.HasArtwork)
                    {
                        vGrp.ExistingArtBytes = t.ArtworkData;
                    }
                    continue;
                }

                string rawAlbum = (t.Album ?? "").Trim();
                bool hasNamedAlbum = !string.IsNullOrEmpty(rawAlbum) &&
                                     !rawAlbum.Equals("Unknown Album", StringComparison.OrdinalIgnoreCase);

                string artist = !string.IsNullOrWhiteSpace(t.Artist) ? t.Artist.Trim() : "Unknown Artist";
                string mKey = hasNamedAlbum
                    ? ("ALB|" + rawAlbum + "|" + artist)
                    : ("TRK|" + (t.AbsolutePath ?? t.Id.ToString()));

                AlbumArtGroup grp;
                if (!map.TryGetValue(mKey, out grp))
                {
                    grp = new AlbumArtGroup
                    {
                        GroupKey = mKey,
                        AlbumTitle = hasNamedAlbum ? rawAlbum : t.DisplayTitle,
                        ArtistName = artist,
                        SampleSongTitle = t.DisplayTitle,
                        IsVideoGroup = false
                    };
                    map[mKey] = grp;
                    groups.Add(grp);
                }

                grp.Tracks.Add(t);
                if (grp.ExistingArtBytes == null && t.HasArtwork)
                {
                    grp.ExistingArtBytes = t.ArtworkData;
                }
            }

            // Sort missing-art items first so the user sees what needs attention immediately, then alphabetically!
            groups.Sort((a, b) =>
            {
                int missCmp = a.HasExistingArt.CompareTo(b.HasExistingArt);
                if (missCmp != 0) return missCmp;
                return StringComparer.OrdinalIgnoreCase.Compare(a.AlbumTitle, b.AlbumTitle);
            });

            return groups;
        }
    }
}
