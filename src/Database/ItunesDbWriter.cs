using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using PodFlow.Models;

namespace PodFlow.Database
{
    /// <summary>
    /// libgpod-compliant binary iTunesDB generator for iPod Classic (5G, 5.5G, 6G, 6.5G, 7G),
    /// iPod Nano (1G-4G), and iPod Mini.
    /// Produces full 244-byte mhbd (v0x30), 584-byte mhit, mhsd types 1/3/2/4/8/6/10/5,
    /// mhod 52/53 sort &amp; jump tables, mhla/mhia albums, mhli/mhii artists, and Hash58 signature.
    /// </summary>
    public static class ItunesDbWriter
    {
        private const uint MAC_EPOCH_OFFSET = 2082844800;
        private const int FIRST_IPOD_ID = 52;

        private const uint MHOD52_SORT_TITLE = 0x03;
        private const uint MHOD52_SORT_ALBUM = 0x04;
        private const uint MHOD52_SORT_ARTIST = 0x05;
        private const uint MHOD52_SORT_GENRE = 0x07;
        private const uint MHOD52_SORT_COMPOSER = 0x12;

        private class GroupInfo
        {
            public uint Id;
            public ulong SqlId;
            public TrackItem SampleTrack;
        }

        private class JumpEntry
        {
            public ushort Letter;
            public uint Start;
            public uint Count;
        }

        private static uint ToMacTime(DateTime dt)
        {
            TimeSpan ts = dt.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            long secs = (long)ts.TotalSeconds + MAC_EPOCH_OFFSET;
            return (uint)Math.Max(0, secs);
        }

        private static uint EncodeFileTypeMarker(string ext)
        {
            string s = (ext ?? "MP3").Trim().TrimStart('.').ToUpperInvariant();
            uint marker = 0;
            for (int i = 0; i < 4; i++)
            {
                marker = marker << 8;
                if (i < s.Length) marker |= (byte)s[i];
                else marker |= (byte)' ';
            }
            return marker;
        }

        private static string GetFileTypeDescription(TrackItem track)
        {
            string ext = (track.FileType ?? "MP3").ToUpperInvariant();
            if (track.IsVideo || ext == "M4V" || ext == "MP4" || ext == "MOV") return "MPEG-4 video file";
            if (ext == "M4A" || ext == "M4B" || ext == "AAC") return "AAC audio file";
            if (ext == "WAV") return "WAV audio file";
            if (ext == "AIF" || ext == "AIFF") return "AIFF audio file";
            return "MPEG audio file";
        }

        private static byte[] CreateStringMhod(uint type, string text)
        {
            if (text == null) text = "";
            byte[] strBytes = Encoding.Unicode.GetBytes(text);
            uint headerLen = 24;
            uint totalLen = 40 + (uint)strBytes.Length;

            using (MemoryStream ms = new MemoryStream((int)totalLen))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhod"));
                w.Write(headerLen);
                w.Write(totalLen);
                w.Write(type);
                w.Write((uint)0);
                w.Write((uint)0);

                // 16-byte Apple UTF-16LE string payload header
                w.Write((uint)1); // 1 = UTF-16LE
                w.Write((uint)strBytes.Length);
                w.Write((uint)1);
                w.Write((uint)0);
                w.Write(strBytes);
                return ms.ToArray();
            }
        }

        private static byte[] CreatePlaylistPosMhod(uint trackPos)
        {
            byte[] buf = new byte[44];
            using (MemoryStream ms = new MemoryStream(buf))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhod"));
                w.Write((uint)24);
                w.Write((uint)44);
                w.Write((uint)100); // MHOD_ID_PLAYLIST
                w.Write((uint)0);
                w.Write((uint)0);
                w.Write(trackPos);
            }
            return buf;
        }

        /// <summary>
        /// Exact 0x288-byte playlist preferences MHOD (type 100) from libgpod mk_long_mhod_id_playlist().
        /// </summary>
        private static byte[] CreateLongPlaylistPrefMhod()
        {
            byte[] buf = new byte[0x288];
            using (MemoryStream ms = new MemoryStream(buf))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhod"));
                w.Write((uint)0x18);
                w.Write((uint)0x0288);
                w.Write((uint)100);
                for (int i = 0; i < 6; i++) w.Write((uint)0);
                w.Write((uint)0x010084);
                w.Write((uint)0x05);
                w.Write((uint)0x09);
                w.Write((uint)0x03);
                w.Write((uint)0x120001);
                for (int i = 0; i < 3; i++) w.Write((uint)0);
                w.Write((uint)0xc80002);
                for (int i = 0; i < 3; i++) w.Write((uint)0);
                w.Write((uint)0x3c000d);
                for (int i = 0; i < 3; i++) w.Write((uint)0);
                w.Write((uint)0x7d0004);
                for (int i = 0; i < 3; i++) w.Write((uint)0);
                w.Write((uint)0x7d0003);
                for (int i = 0; i < 3; i++) w.Write((uint)0);
                w.Write((uint)0x640008);
                for (int i = 0; i < 3; i++) w.Write((uint)0);
                w.Write((uint)0x640017);
                w.Write((uint)0x01);
                for (int i = 0; i < 2; i++) w.Write((uint)0);
                w.Write((uint)0x500014);
                w.Write((uint)0x01);
                for (int i = 0; i < 2; i++) w.Write((uint)0);
                w.Write((uint)0x7d0015);
                w.Write((uint)0x01);
            }
            return buf;
        }

        private static string GetSortKey(TrackItem t, uint sortType)
        {
            string s;
            switch (sortType)
            {
                case MHOD52_SORT_TITLE: s = t.DisplayTitle ?? ""; break;
                case MHOD52_SORT_ALBUM: s = t.Album ?? ""; break;
                case MHOD52_SORT_ARTIST: s = t.Artist ?? ""; break;
                case MHOD52_SORT_GENRE: s = t.Genre ?? ""; break;
                case MHOD52_SORT_COMPOSER: s = t.Composer ?? ""; break;
                default: s = t.DisplayTitle ?? ""; break;
            }
            s = s.Trim();
            if (s.StartsWith("The ", StringComparison.OrdinalIgnoreCase) && s.Length > 4)
                s = s.Substring(4);
            else if (s.StartsWith("A ", StringComparison.OrdinalIgnoreCase) && s.Length > 2)
                s = s.Substring(2);
            return s.ToUpperInvariant();
        }

        private static ushort GetJumpLetter(string sortKey)
        {
            if (string.IsNullOrEmpty(sortKey)) return (ushort)'0';
            char c = char.ToUpperInvariant(sortKey[0]);
            if (c >= 'A' && c <= 'Z') return (ushort)c;
            return (ushort)'0';
        }

        private static void AppendMhod52And53(List<byte[]> dest, List<TrackItem> tracks, uint sortType)
        {
            int count = tracks.Count;
            List<int> indices = new List<int>(count);
            string[] keys = new string[count];
            for (int i = 0; i < count; i++)
            {
                indices.Add(i);
                keys[i] = GetSortKey(tracks[i], sortType);
            }

            indices.Sort((a, b) =>
            {
                int cmp = StringComparer.Ordinal.Compare(keys[a], keys[b]);
                if (cmp != 0) return cmp;
                return a.CompareTo(b);
            });

            // Build MHOD 52 (sorted index table)
            uint m52Total = (uint)(72 + 4 * count);
            byte[] m52 = new byte[m52Total];
            List<JumpEntry> jumps = new List<JumpEntry>();
            ushort lastLetter = 0;
            JumpEntry curJump = null;

            using (MemoryStream ms = new MemoryStream(m52))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhod"));
                w.Write((uint)24);
                w.Write(m52Total);
                w.Write((uint)52);
                w.Write((uint)0);
                w.Write((uint)0);
                w.Write(sortType);
                w.Write((uint)count);
                for (int z = 0; z < 10; z++) w.Write((uint)0);

                for (uint pos = 0; pos < (uint)count; pos++)
                {
                    int trkIdx = indices[(int)pos];
                    w.Write((uint)trkIdx);

                    ushort letter = GetJumpLetter(keys[trkIdx]);
                    if (curJump == null || letter != lastLetter)
                    {
                        curJump = new JumpEntry { Letter = letter, Start = pos, Count = 0 };
                        jumps.Add(curJump);
                        lastLetter = letter;
                    }
                    curJump.Count++;
                }
            }
            dest.Add(m52);

            // Build MHOD 53 (alphabetical jump table)
            uint m53Total = (uint)(40 + 12 * jumps.Count);
            byte[] m53 = new byte[m53Total];
            using (MemoryStream ms = new MemoryStream(m53))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhod"));
                w.Write((uint)24);
                w.Write(m53Total);
                w.Write((uint)53);
                w.Write((uint)0);
                w.Write((uint)0);
                w.Write(sortType);
                w.Write((uint)jumps.Count);
                w.Write((uint)0);
                w.Write((uint)0);

                foreach (JumpEntry j in jumps)
                {
                    w.Write(j.Letter);
                    w.Write((ushort)0);
                    w.Write(j.Start);
                    w.Write(j.Count);
                }
            }
            dest.Add(m53);
        }

        private static byte[] CreateMhit(TrackItem track, int trackId, uint albumId, uint artistId, uint composerId, ulong id0x24, uint nowMac)
        {
            List<byte[]> mhods = new List<byte[]>();

            string title = !string.IsNullOrWhiteSpace(track.Title) ? track.Title : track.FileName;
            mhods.Add(CreateStringMhod(1, title));

            if (!string.IsNullOrWhiteSpace(track.Artist))
                mhods.Add(CreateStringMhod(4, track.Artist));

            if (!string.IsNullOrWhiteSpace(track.Album))
                mhods.Add(CreateStringMhod(3, track.Album));

            mhods.Add(CreateStringMhod(6, GetFileTypeDescription(track)));

            if (!string.IsNullOrWhiteSpace(track.Comment))
                mhods.Add(CreateStringMhod(8, track.Comment));

            string rel = !string.IsNullOrWhiteSpace(track.IpodPath)
                ? track.IpodPath
                : string.Format("iPod_Control\\Music\\F00\\TRK{0:D4}.mp3", trackId);
            string ipodPath = ":" + rel.TrimStart(':', '\\', '/').Replace('\\', ':').Replace('/', ':');
            mhods.Add(CreateStringMhod(2, ipodPath));

            if (!string.IsNullOrWhiteSpace(track.Genre))
                mhods.Add(CreateStringMhod(5, track.Genre));

            if (!string.IsNullOrWhiteSpace(track.Composer))
                mhods.Add(CreateStringMhod(12, track.Composer));

            string cat = TrackItem.NormalizeCategoryKey(track.Category, track.IsVideo);
            bool isVideoTrack = track.IsVideo || TrackItem.IsVideoCategoryKey(cat);
            uint mType = TrackItem.CategoryKeyToMediaType(cat, isVideoTrack);
            bool isPodcast = (mType & 0x04u) != 0;

            // Native iPod Classic TV Show fields: MHOD 19 (TV Show), MHOD 20 (Episode ID), MHOD 21 (Network)
            string tvShow = !string.IsNullOrWhiteSpace(track.TvShow) ? track.TvShow.Trim() : "";
            if (string.IsNullOrEmpty(tvShow) && cat == "tvshow")
            {
                if (!string.IsNullOrWhiteSpace(track.Artist) && !track.Artist.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase))
                    tvShow = track.Artist.Trim();
                else if (!string.IsNullOrWhiteSpace(track.Album) && !track.Album.Equals("Videos", StringComparison.OrdinalIgnoreCase) && !track.Album.Equals("Unknown Album", StringComparison.OrdinalIgnoreCase))
                    tvShow = track.Album.Trim();
                else
                    tvShow = title;
            }
            if (!string.IsNullOrWhiteSpace(tvShow))
                mhods.Add(CreateStringMhod(19, tvShow));

            string tvEp = !string.IsNullOrWhiteSpace(track.TvEpisode) ? track.TvEpisode.Trim() : "";
            if (string.IsNullOrEmpty(tvEp) && cat == "tvshow" && (track.SeasonNumber > 0 || track.EpisodeNumber > 0))
            {
                if (track.SeasonNumber > 0 && track.EpisodeNumber > 0)
                    tvEp = string.Format("S{0:D2}E{1:D2}", track.SeasonNumber, track.EpisodeNumber);
                else if (track.EpisodeNumber > 0)
                    tvEp = string.Format("E{0:D2}", track.EpisodeNumber);
            }
            if (!string.IsNullOrWhiteSpace(tvEp))
                mhods.Add(CreateStringMhod(20, tvEp));

            if (!string.IsNullOrWhiteSpace(track.TvNetwork))
                mhods.Add(CreateStringMhod(21, track.TvNetwork.Trim()));

            if (!string.IsNullOrWhiteSpace(track.AlbumArtist))
                mhods.Add(CreateStringMhod(22, track.AlbumArtist));

            uint mhodsTotal = 0;
            foreach (byte[] b in mhods) mhodsTotal += (uint)b.Length;

            uint headerLen = 0x248; // 584 bytes (exact libgpod mk_mhit)
            uint totalLen = headerLen + mhodsTotal;

            byte[] header = new byte[headerLen];
            ulong dbid = track.DbId != 0 ? track.DbId : ((0x000A270000000000UL) | (uint)(trackId * 2654435761U));
            track.DbId = dbid;

            string extUpper = (track.FileType ?? "MP3").ToUpperInvariant();
            bool isMp3 = extUpper == "MP3";
            int sampleRate = track.SampleRate > 0 ? track.SampleRate : 44100;
            int lengthMs = track.LengthMs > 0 ? track.LengthMs : 180000;
            int bitrate = track.Bitrate > 0 ? track.Bitrate : (isVideoTrack ? 1500 : 192);
            uint fileSize = (uint)Math.Max(0, Math.Min(uint.MaxValue, track.Size));

            using (MemoryStream hms = new MemoryStream(header))
            using (BinaryWriter hw = new BinaryWriter(hms))
            {
                hw.Write(Encoding.ASCII.GetBytes("mhit"));
                hw.Write(headerLen);
                hw.Write(totalLen);
                hw.Write((uint)mhods.Count);
                hw.Write((uint)trackId);
                hw.Write((uint)1); // visible
                hw.Write(EncodeFileTypeMarker(extUpper));
                hw.Write((byte)0); // type1 (CBR=0, VBR=1)
                hw.Write((byte)(isMp3 ? 1 : 0)); // type2 (1=MP3, 0=AAC/M4V)
                hw.Write((byte)0); // compilation
                hw.Write(track.Rating);

                // +0x20
                hw.Write(nowMac); // time_modified
                hw.Write(fileSize);
                hw.Write((uint)lengthMs);
                hw.Write((uint)Math.Max(1, track.TrackNumber));

                // +0x30
                hw.Write((uint)Math.Max(1, track.TotalTracks));
                hw.Write((uint)(track.Year > 0 ? track.Year : DateTime.Now.Year));
                hw.Write((uint)bitrate);
                hw.Write(((uint)sampleRate) << 16);

                // +0x40
                hw.Write((int)0); // volume
                hw.Write((uint)0); // starttime
                hw.Write((uint)0); // stoptime
                hw.Write((uint)0); // soundcheck

                // +0x50
                hw.Write((uint)Math.Max(0, track.PlayCount));
                hw.Write((uint)Math.Max(0, track.PlayCount));
                hw.Write((uint)0); // time_played
                hw.Write((uint)Math.Max(1, track.DiscNumber));

                // +0x60
                hw.Write((uint)Math.Max(1, track.TotalDiscs));
                hw.Write((uint)0); // drm_userid
                hw.Write(nowMac); // time_added
                hw.Write((uint)0); // bookmark_time

                // +0x70
                // Strictly require MhiiLink > 0 so we NEVER emit a dangling has_artwork=1 with mhii_link=0!
                bool trackHasArt = (track.MhiiLink > 0);
                ushort artCount = trackHasArt ? (track.ArtworkCount > 0 ? track.ArtworkCount : (ushort)1) : (ushort)0;
                uint artSize = trackHasArt ? (track.ArtworkSize > 0 ? track.ArtworkSize : (uint)(track.ArtworkData != null ? track.ArtworkData.Length : 1024)) : 0u;
                byte artFlag = trackHasArt ? (byte)1 : (byte)2;

                hw.Write(dbid);
                hw.Write((byte)0); // checked (0 = checked in iTunesDB!)
                hw.Write((byte)0); // app_rating
                hw.Write((ushort)0); // BPM
                hw.Write(artCount); // 0x7C artwork_count
                hw.Write((ushort)0); // unk126

                // +0x80
                hw.Write(artSize); // 0x80 artwork_size
                hw.Write((uint)0); // unk132
                hw.Write((float)sampleRate); // samplerate2 (IEEE 754 float at 0x88)
                hw.Write((uint)0); // time_released

                // +0xA4
                hms.Seek(0xA4, SeekOrigin.Begin);
                hw.Write(artFlag); // 0xA4 has_artwork (1 = has artwork, 2 = no artwork)
                hw.Write((byte)((isVideoTrack || isPodcast) ? 1 : 0)); // 0xA5 skip_when_shuffling
                hw.Write((byte)((isVideoTrack || isPodcast) ? 1 : 0)); // 0xA6 remember_playback_position
                hw.Write((byte)(isPodcast ? 1 : 0)); // 0xA7 flag4 (1 = podcast release flag)
                hw.Write(dbid); // dbid2 at 0xA8

                // +0xB0
                hw.Write((byte)0); // lyrics_flag
                hw.Write((byte)(isVideoTrack ? 1 : 0)); // movie_flag at 0xB1
                hw.Write((byte)0); // mark_unplayed
                hw.Write((byte)0);

                // +0xD0 (208): mediatype, +0xD4 (212): season_nr, +0xD8 (216): episode_nr
                hms.Seek(0xD0, SeekOrigin.Begin);
                hw.Write(mType);
                hw.Write((uint)Math.Max(0, track.SeasonNumber));
                hw.Write((uint)Math.Max(0, track.EpisodeNumber));

                // +0x120: album_id, id_0x24, size
                hms.Seek(0x120, SeekOrigin.Begin);
                hw.Write(albumId);
                hw.Write(id0x24);
                hw.Write(fileSize);

                // +0x134: classic marker 0x0000808080808080LL
                hms.Seek(0x134, SeekOrigin.Begin);
                hw.Write(0x0000808080808080UL);

                // +0x160: mhii_link (REQUIRED on iPod Classic 6G/6.5G/7G & Fat Nano!)
                hms.Seek(0x160, SeekOrigin.Begin);
                hw.Write(track.MhiiLink); // 0x160 mhii_link
                hw.Write((uint)0);        // 0x164
                hw.Write((uint)1);        // 0x168 unknown = 1

                // +0x1E0: artist_id
                hms.Seek(0x1E0, SeekOrigin.Begin);
                hw.Write(artistId);

                // +0x1F4: composer_id
                hms.Seek(0x1F4, SeekOrigin.Begin);
                hw.Write(composerId);
            }

            using (MemoryStream ms = new MemoryStream((int)totalLen))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(header);
                foreach (byte[] b in mhods) w.Write(b);
                return ms.ToArray();
            }
        }

        private static byte[] CreateMhipWithPosMhod(uint trackId, uint posIndex, uint podGroupFlag = 0, uint podGroupId = 0, uint podGroupRef = 0)
        {
            byte[] posMhod = CreatePlaylistPosMhod(posIndex);
            uint headerLen = 76;
            uint totalLen = headerLen + (uint)posMhod.Length; // 120 bytes

            byte[] buf = new byte[totalLen];
            using (MemoryStream ms = new MemoryStream(buf))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhip"));
                w.Write(headerLen);
                w.Write(totalLen);
                w.Write((uint)1); // childcount = 1 (the MHOD 100!)
                w.Write(podGroupFlag); // podcastgroupflag
                w.Write(podGroupId);   // podcastgroupid
                w.Write(trackId);
                w.Write((uint)0); // timestamp
                w.Write(podGroupRef);  // podcastgroupref
                ms.Seek(headerLen, SeekOrigin.Begin);
                w.Write(posMhod);
            }
            return buf;
        }

        private static byte[] CreatePodcastGroupHeaderMhip(string albumTitle, uint groupId)
        {
            byte[] titleMhod = CreateStringMhod(1, albumTitle ?? "");
            uint headerLen = 76;
            uint totalLen = headerLen + (uint)titleMhod.Length;

            byte[] buf = new byte[totalLen];
            using (MemoryStream ms = new MemoryStream(buf))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhip"));
                w.Write(headerLen);
                w.Write(totalLen);
                w.Write((uint)1);     // childcount = 1 (MHOD title)
                w.Write((uint)256);   // podcastgroupflag = 256 (group header)
                w.Write(groupId);     // podcastgroupid
                w.Write((uint)0);     // track_id = 0
                w.Write((uint)0);     // timestamp
                w.Write((uint)0);     // podcastgroupref
                ms.Seek(headerLen, SeekOrigin.Begin);
                w.Write(titleMhod);
            }
            return buf;
        }

        private static byte[] CreateMhyp(Playlist pl, int index, List<TrackItem> allTracks, List<int> allTrackIds, uint nowMac, bool groupedPodcastForMhsd3 = false)
        {
            string title = !string.IsNullOrWhiteSpace(pl.Title) ? pl.Title : (pl.IsMaster ? "iPod" : string.Format("Playlist {0}", index + 1));

            List<byte[]> mhods = new List<byte[]>();
            mhods.Add(CreateStringMhod(1, title));
            mhods.Add(CreateLongPlaylistPrefMhod());

            List<int> trackIds = pl.IsMaster ? allTrackIds : pl.TrackIds;
            if (pl.IsMaster && allTracks.Count > 0)
            {
                AppendMhod52And53(mhods, allTracks, MHOD52_SORT_TITLE);
                AppendMhod52And53(mhods, allTracks, MHOD52_SORT_ARTIST);
                AppendMhod52And53(mhods, allTracks, MHOD52_SORT_ALBUM);
                AppendMhod52And53(mhods, allTracks, MHOD52_SORT_GENRE);
                AppendMhod52And53(mhods, allTracks, MHOD52_SORT_COMPOSER);
            }

            List<byte[]> mhips = new List<byte[]>();
            if (groupedPodcastForMhsd3 && pl.IsPodcast)
            {
                Dictionary<int, TrackItem> byId = new Dictionary<int, TrackItem>();
                foreach (TrackItem tr in allTracks) byId[tr.Id] = tr;

                Dictionary<string, List<TrackItem>> groups = new Dictionary<string, List<TrackItem>>(StringComparer.OrdinalIgnoreCase);
                List<string> groupOrder = new List<string>();
                foreach (int tid in trackIds)
                {
                    TrackItem tr;
                    if (!byId.TryGetValue(tid, out tr)) continue;
                    string alb = !string.IsNullOrWhiteSpace(tr.Album) ? tr.Album.Trim() : "Podcasts";
                    List<TrackItem> list;
                    if (!groups.TryGetValue(alb, out list))
                    {
                        list = new List<TrackItem>();
                        groups[alb] = list;
                        groupOrder.Add(alb);
                    }
                    list.Add(tr);
                }

                uint nextGroupId = (uint)(FIRST_IPOD_ID + allTracks.Count + 100);
                foreach (string alb in groupOrder)
                {
                    uint gid = nextGroupId++;
                    mhips.Add(CreatePodcastGroupHeaderMhip(alb, gid));
                    foreach (TrackItem tr in groups[alb])
                    {
                        uint mhipId = nextGroupId++;
                        mhips.Add(CreateMhipWithPosMhod((uint)tr.Id, mhipId, 0, mhipId, gid));
                    }
                }
            }
            else
            {
                for (int i = 0; i < trackIds.Count; i++)
                {
                    mhips.Add(CreateMhipWithPosMhod((uint)trackIds[i], (uint)i));
                }
            }

            uint mhodsLen = 0;
            foreach (byte[] m in mhods) mhodsLen += (uint)m.Length;
            uint mhipsLen = 0;
            foreach (byte[] h in mhips) mhipsLen += (uint)h.Length;

            uint headerLen = 108;
            uint totalLen = headerLen + mhodsLen + mhipsLen;

            byte[] header = new byte[headerLen];
            ulong plId = 0x1000000000000000UL | (uint)(index + 1);

            using (MemoryStream ms = new MemoryStream(header))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhyp"));
                w.Write(headerLen);
                w.Write(totalLen);
                w.Write((uint)mhods.Count);
                w.Write((uint)mhips.Count);
                w.Write((byte)(pl.IsMaster ? 1 : 0)); // 1 = Master Playlist
                w.Write((byte)0);
                w.Write((byte)0);
                w.Write((byte)0);
                w.Write(nowMac);
                w.Write(plId);
                w.Write((uint)0);
                w.Write((ushort)1); // string mhod count
                w.Write((ushort)(pl.IsPodcast ? 1 : 0)); // podcast flag
                w.Write((uint)1);   // sort order = manual
            }

            using (MemoryStream full = new MemoryStream((int)totalLen))
            using (BinaryWriter fw = new BinaryWriter(full))
            {
                fw.Write(header);
                foreach (byte[] m in mhods) fw.Write(m);
                foreach (byte[] h in mhips) fw.Write(h);
                return full.ToArray();
            }
        }

        private static byte[] WrapMhsd(uint type, byte[] payload)
        {
            uint headerLen = 96;
            uint totalLen = headerLen + (uint)payload.Length;
            byte[] buf = new byte[totalLen];
            using (MemoryStream ms = new MemoryStream(buf))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhsd"));
                w.Write(headerLen);
                w.Write(totalLen);
                w.Write(type);
                ms.Seek(headerLen, SeekOrigin.Begin);
                w.Write(payload);
            }
            return buf;
        }

        private static byte[] CreateEmptyMhlt()
        {
            byte[] buf = new byte[92];
            using (MemoryStream ms = new MemoryStream(buf))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhlt"));
                w.Write((uint)92);
                w.Write((uint)0);
            }
            return buf;
        }

        private static byte[] CreateEmptyMhlp()
        {
            byte[] buf = new byte[92];
            using (MemoryStream ms = new MemoryStream(buf))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhlp"));
                w.Write((uint)92);
                w.Write((uint)0);
            }
            return buf;
        }

        private static byte[] BuildMhla(List<GroupInfo> albums)
        {
            List<byte[]> items = new List<byte[]>();
            foreach (GroupInfo g in albums)
            {
                List<byte[]> mhods = new List<byte[]>();
                if (!string.IsNullOrWhiteSpace(g.SampleTrack.Album))
                    mhods.Add(CreateStringMhod(200, g.SampleTrack.Album));
                string albArt = !string.IsNullOrWhiteSpace(g.SampleTrack.AlbumArtist) ? g.SampleTrack.AlbumArtist : g.SampleTrack.Artist;
                if (!string.IsNullOrWhiteSpace(albArt))
                    mhods.Add(CreateStringMhod(201, albArt));

                uint mLen = 0;
                foreach (byte[] m in mhods) mLen += (uint)m.Length;
                uint hLen = 88;
                uint tLen = hLen + mLen;

                byte[] itemBuf = new byte[tLen];
                using (MemoryStream ms = new MemoryStream(itemBuf))
                using (BinaryWriter w = new BinaryWriter(ms))
                {
                    w.Write(Encoding.ASCII.GetBytes("mhia"));
                    w.Write(hLen);
                    w.Write(tLen);
                    w.Write((uint)mhods.Count);
                    w.Write(g.Id);
                    w.Write(g.SqlId);
                    w.Write((uint)2);
                    ms.Seek(hLen, SeekOrigin.Begin);
                    foreach (byte[] m in mhods) w.Write(m);
                }
                items.Add(itemBuf);
            }

            uint itemsLen = 0;
            foreach (byte[] it in items) itemsLen += (uint)it.Length;
            byte[] mhla = new byte[92 + itemsLen];
            using (MemoryStream ms = new MemoryStream(mhla))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhla"));
                w.Write((uint)92);
                w.Write((uint)items.Count);
                ms.Seek(92, SeekOrigin.Begin);
                foreach (byte[] it in items) w.Write(it);
            }
            return mhla;
        }

        private static byte[] BuildMhli(List<GroupInfo> artists)
        {
            List<byte[]> items = new List<byte[]>();
            foreach (GroupInfo g in artists)
            {
                List<byte[]> mhods = new List<byte[]>();
                if (!string.IsNullOrWhiteSpace(g.SampleTrack.Artist))
                    mhods.Add(CreateStringMhod(300, g.SampleTrack.Artist));

                uint mLen = 0;
                foreach (byte[] m in mhods) mLen += (uint)m.Length;
                uint hLen = 80;
                uint tLen = hLen + mLen;

                byte[] itemBuf = new byte[tLen];
                using (MemoryStream ms = new MemoryStream(itemBuf))
                using (BinaryWriter w = new BinaryWriter(ms))
                {
                    w.Write(Encoding.ASCII.GetBytes("mhii"));
                    w.Write(hLen);
                    w.Write(tLen);
                    w.Write((uint)mhods.Count);
                    w.Write(g.Id);
                    w.Write(g.SqlId);
                    w.Write((uint)2);
                    ms.Seek(hLen, SeekOrigin.Begin);
                    foreach (byte[] m in mhods) w.Write(m);
                }
                items.Add(itemBuf);
            }

            uint itemsLen = 0;
            foreach (byte[] it in items) itemsLen += (uint)it.Length;
            byte[] mhli = new byte[92 + itemsLen];
            using (MemoryStream ms = new MemoryStream(mhli))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhli"));
                w.Write((uint)92);
                w.Write((uint)items.Count);
                ms.Seek(92, SeekOrigin.Begin);
                foreach (byte[] it in items) w.Write(it);
            }
            return mhli;
        }

        private static byte[] BuildMhlp(List<Playlist> playlists, List<TrackItem> allTracks, List<int> allIds, uint nowMac, bool forMhsd3 = false)
        {
            List<byte[]> mhypBuffers = new List<byte[]>();
            for (int i = 0; i < playlists.Count; i++)
            {
                mhypBuffers.Add(CreateMhyp(playlists[i], i, allTracks, allIds, nowMac, forMhsd3));
            }

            uint mhypLen = 0;
            foreach (byte[] b in mhypBuffers) mhypLen += (uint)b.Length;

            byte[] mhlp = new byte[92 + mhypLen];
            using (MemoryStream ms = new MemoryStream(mhlp))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhlp"));
                w.Write((uint)92);
                w.Write((uint)playlists.Count);
                ms.Seek(92, SeekOrigin.Begin);
                foreach (byte[] b in mhypBuffers) w.Write(b);
            }
            return mhlp;
        }

        public static byte[] Generate(List<TrackItem> tracks, List<Playlist> playlists = null, string firewireGuid = null, ParsedItunesDb existingMeta = null)
        {
            if (tracks == null) tracks = new List<TrackItem>();
            uint nowMac = ToMacTime(DateTime.Now);

            ulong dbId = (existingMeta != null && existingMeta.DbId != 0) ? existingMeta.DbId : 0x000A270012345678UL;
            ulong id0x24 = (existingMeta != null && existingMeta.Id0x24 != 0) ? existingMeta.Id0x24 : 0x504F44464C4F5701UL;
            ulong persistentId = (existingMeta != null && existingMeta.PersistentId != 0) ? existingMeta.PersistentId : 0x20260A2700000001UL;

            // Map old track IDs to newly assigned track IDs (starting at FIRST_IPOD_ID = 52) so playlists stay valid
            Dictionary<int, int> oldToNewId = new Dictionary<int, int>();
            List<int> allIds = new List<int>(tracks.Count);

            // Group unique Albums, Artists, and Composers for mhsd 4 & mhsd 8
            Dictionary<string, GroupInfo> albumMap = new Dictionary<string, GroupInfo>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, GroupInfo> artistMap = new Dictionary<string, GroupInfo>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, uint> composerMap = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
            List<GroupInfo> albumList = new List<GroupInfo>();
            List<GroupInfo> artistList = new List<GroupInfo>();

            List<byte[]> mhitBuffers = new List<byte[]>(tracks.Count);
            uint nextAlbumId = 1;
            uint nextArtistId = 1;
            uint nextComposerId = 1;

            for (int i = 0; i < tracks.Count; i++)
            {
                TrackItem t = tracks[i];
                int newId = FIRST_IPOD_ID + i;
                if (t.Id > 0 && !oldToNewId.ContainsKey(t.Id))
                    oldToNewId[t.Id] = newId;
                t.Id = newId;
                allIds.Add(newId);

                uint albId = 0;
                if (!string.IsNullOrWhiteSpace(t.Album))
                {
                    string albKey = (t.Album ?? "") + "|" + (!string.IsNullOrWhiteSpace(t.AlbumArtist) ? t.AlbumArtist : (t.Artist ?? ""));
                    if (!albumMap.ContainsKey(albKey))
                    {
                        GroupInfo gi = new GroupInfo { Id = nextAlbumId++, SqlId = 0x10000000UL + nextAlbumId, SampleTrack = t };
                        albumMap[albKey] = gi;
                        albumList.Add(gi);
                    }
                    albId = albumMap[albKey].Id;
                }

                uint artId = 0;
                if (!string.IsNullOrWhiteSpace(t.Artist))
                {
                    string artKey = t.Artist;
                    if (!artistMap.ContainsKey(artKey))
                    {
                        GroupInfo gi = new GroupInfo { Id = nextArtistId++, SqlId = 0x20000000UL + nextArtistId, SampleTrack = t };
                        artistMap[artKey] = gi;
                        artistList.Add(gi);
                    }
                    artId = artistMap[artKey].Id;
                }

                uint compId = 0;
                if (!string.IsNullOrWhiteSpace(t.Composer))
                {
                    if (!composerMap.ContainsKey(t.Composer))
                        composerMap[t.Composer] = nextComposerId++;
                    compId = composerMap[t.Composer];
                }

                mhitBuffers.Add(CreateMhit(t, newId, albId, artId, compId, id0x24, nowMac));
            }

            // Build mhlt -> mhsd 1 (Tracks)
            uint mhitLen = 0;
            foreach (byte[] b in mhitBuffers) mhitLen += (uint)b.Length;
            byte[] mhltBuf = new byte[92 + mhitLen];
            using (MemoryStream ms = new MemoryStream(mhltBuf))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhlt"));
                w.Write((uint)92);
                w.Write((uint)tracks.Count);
                ms.Seek(92, SeekOrigin.Begin);
                foreach (byte[] b in mhitBuffers) w.Write(b);
            }
            byte[] mhsd1 = WrapMhsd(1, mhltBuf);

            // Remap playlists & guarantee Master Playlist is first
            List<Playlist> finalPlaylists = new List<Playlist>();
            string masterName = "iPod";
            if (playlists != null)
            {
                foreach (Playlist pl in playlists)
                {
                    if (pl.IsMaster)
                    {
                        if (!string.IsNullOrWhiteSpace(pl.Title)) masterName = pl.Title;
                        continue;
                    }
                    if (pl.IsPodcast) continue; // Rebuilt cleanly below from current podcast & video podcast tracks
                    Playlist remapped = new Playlist(pl.Title, false);
                    foreach (int oldId in pl.TrackIds)
                    {
                        if (oldToNewId.ContainsKey(oldId))
                            remapped.TrackIds.Add(oldToNewId[oldId]);
                    }
                    finalPlaylists.Add(remapped);
                }
            }
            finalPlaylists.Insert(0, new Playlist(masterName, true) { TrackIds = allIds });

            // Automatically include a libgpod-compliant "Podcasts" playlist when any audio/video podcasts exist
            List<int> podcastIds = new List<int>();
            foreach (TrackItem tr in tracks)
            {
                uint mt = TrackItem.CategoryKeyToMediaType(tr.Category, tr.IsVideo);
                if ((mt & 0x04u) != 0) podcastIds.Add(tr.Id);
            }
            if (podcastIds.Count > 0)
            {
                Playlist podPl = new Playlist("Podcasts", false) { IsPodcast = true, TrackIds = podcastIds };
                finalPlaylists.Add(podPl);
            }

            byte[] mhsd3 = WrapMhsd(3, BuildMhlp(finalPlaylists, tracks, allIds, nowMac, true));  // Podcast-view playlists
            byte[] mhsd2 = WrapMhsd(2, BuildMhlp(finalPlaylists, tracks, allIds, nowMac, false)); // Standard playlists
            byte[] mhsd4 = WrapMhsd(4, BuildMhla(albumList)); // Albums
            byte[] mhsd8 = WrapMhsd(8, BuildMhli(artistList)); // Artists
            byte[] mhsd6 = WrapMhsd(6, CreateEmptyMhlt());
            byte[] mhsd10 = WrapMhsd(10, CreateEmptyMhlt());
            byte[] mhsd5 = WrapMhsd(5, CreateEmptyMhlp());

            byte[][] sections = new byte[][] { mhsd1, mhsd3, mhsd2, mhsd4, mhsd8, mhsd6, mhsd10, mhsd5 };
            uint bodyLen = 0;
            foreach (byte[] s in sections) bodyLen += (uint)s.Length;

            uint mhbdHeaderLen = 244; // 0xF4 exact libgpod size
            uint dbTotalLen = mhbdHeaderLen + bodyLen;
            byte[] fullDb = new byte[dbTotalLen];

            int tzOffsetSec = (int)TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalSeconds;

            using (MemoryStream ms = new MemoryStream(fullDb))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhbd")); // 0x00
                w.Write(mhbdHeaderLen);                   // 0x04
                w.Write(dbTotalLen);                      // 0x08
                w.Write((uint)1);                         // 0x0C (1 = iPod Classic / uncompressed)
                w.Write((uint)0x30);                      // 0x10 (v0x30 = iTunes 9.2, Classic 7G compatible)
                w.Write((uint)sections.Length);           // 0x14 (8 mhsd children)
                w.Write(dbId);                            // 0x18 (8 bytes)
                w.Write((ushort)2);                       // 0x20 (platform: 2 = Windows)
                w.Write((ushort)0);                       // 0x22
                w.Write(id0x24);                          // 0x24 (8 bytes)
                w.Write((uint)0);                         // 0x2C
                w.Write((ushort)0);                       // 0x30 (hashing_scheme set by WriteHash58)

                ms.Seek(0x46, SeekOrigin.Begin);
                w.Write((byte)'e');
                w.Write((byte)'n');
                w.Write(persistentId);                    // 0x48 (8 bytes)
                w.Write((uint)1);                         // 0x50
                w.Write((uint)0x0F);                      // 0x54

                ms.Seek(0x6C, SeekOrigin.Begin);
                w.Write(tzOffsetSec);                     // 0x6C timezone offset

                ms.Seek(mhbdHeaderLen, SeekOrigin.Begin);
                foreach (byte[] s in sections) w.Write(s);
            }

            // Sign with Hash58 whenever FireWire GUID is available (mandatory on iPod Classic 6G/6.5G/7G & Nano 3G/4G)
            if (!string.IsNullOrWhiteSpace(firewireGuid))
            {
                ItunesDbHash58.WriteHash58(fullDb, firewireGuid);
            }

            return fullDb;
        }
    }
}
