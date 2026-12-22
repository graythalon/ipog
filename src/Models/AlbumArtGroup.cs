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

        public static List<AlbumArtGroup> BuildGroupsFromLibrary(List<TrackItem> library)
        {
            List<AlbumArtGroup> groups = new List<AlbumArtGroup>();
            Dictionary<string, AlbumArtGroup> map = new Dictionary<string, AlbumArtGroup>(StringComparer.OrdinalIgnoreCase);

            if (library == null) return groups;

            foreach (TrackItem t in library)
            {
                if (t.IsVideo) continue;

                string rawAlbum = (t.Album ?? "").Trim();
                bool hasNamedAlbum = !string.IsNullOrEmpty(rawAlbum) &&
                                     !rawAlbum.Equals("Unknown Album", StringComparison.OrdinalIgnoreCase);

                string artist = !string.IsNullOrWhiteSpace(t.Artist) ? t.Artist.Trim() : "Unknown Artist";
                string key = hasNamedAlbum
                    ? ("ALB|" + rawAlbum + "|" + artist)
                    : ("TRK|" + (t.AbsolutePath ?? t.Id.ToString()));

                AlbumArtGroup grp;
                if (!map.TryGetValue(key, out grp))
                {
                    grp = new AlbumArtGroup
                    {
                        GroupKey = key,
                        AlbumTitle = hasNamedAlbum ? rawAlbum : t.DisplayTitle,
                        ArtistName = artist,
                        SampleSongTitle = t.DisplayTitle
                    };
                    map[key] = grp;
                    groups.Add(grp);
                }

                grp.Tracks.Add(t);
                if (grp.ExistingArtBytes == null && t.HasArtwork)
                {
                    grp.ExistingArtBytes = t.ArtworkData;
                }
            }

            // Sort missing-art albums first so the user sees what needs attention immediately, then alphabetically!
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
