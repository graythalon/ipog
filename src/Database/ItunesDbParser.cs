using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Collections.Generic;
using PodFlow.Models;

namespace PodFlow.Database
{
    public class ParsedItunesDb
    {
        public List<TrackItem> Tracks { get; set; }
        public List<Playlist> Playlists { get; set; }
        public ulong DbId { get; set; }
        public ulong Id0x24 { get; set; }
        public ulong PersistentId { get; set; }
        public ushort HashingScheme { get; set; }
        public bool HasHash58 { get; set; }
        public uint Version { get; set; }

        public ParsedItunesDb()
        {
            Tracks = new List<TrackItem>();
            Playlists = new List<Playlist>();
        }
    }

    public static class ItunesDbParser
    {
        public static byte[] DecompressItunesCdbIfNeeded(byte[] rawBytes)
        {
            if (rawBytes == null || rawBytes.Length < 108) return rawBytes;
            try
            {
                string magic = Encoding.ASCII.GetString(rawBytes, 0, 4);
                if (magic != "mhbd") return rawBytes;

                uint headerLen = BitConverter.ToUInt32(rawBytes, 4);
                if (headerLen < 32 || headerLen + 6 >= rawBytes.Length) return rawBytes;

                string firstChildMagic = Encoding.ASCII.GetString(rawBytes, (int)headerLen, 4);
                if (firstChildMagic == "mhsd") return rawBytes;

                if (rawBytes[headerLen] == 0x78)
                {
                    int deflateStart = (int)headerLen + 2;
                    int deflateLen = rawBytes.Length - deflateStart;
                    using (MemoryStream compMs = new MemoryStream(rawBytes, deflateStart, deflateLen))
                    using (DeflateStream ds = new DeflateStream(compMs, CompressionMode.Decompress))
                    using (MemoryStream outMs = new MemoryStream())
                    {
                        outMs.Write(rawBytes, 0, (int)headerLen);
                        byte[] buf = new byte[16384];
                        int read;
                        while ((read = ds.Read(buf, 0, buf.Length)) > 0)
                        {
                            outMs.Write(buf, 0, read);
                        }
                        byte[] full = outMs.ToArray();
                        byte[] lenBytes = BitConverter.GetBytes((uint)full.Length);
                        Array.Copy(lenBytes, 0, full, 8, 4);
                        return full;
                    }
                }
            }
            catch { }
            return rawBytes;
        }

        public static List<TrackItem> ParseTracks(byte[] rawBuffer, string ipodRoot)
        {
            return ParseFull(rawBuffer, ipodRoot).Tracks;
        }

        public static ParsedItunesDb ParseFull(byte[] rawBuffer, string ipodRoot)
        {
            ParsedItunesDb result = new ParsedItunesDb();
            byte[] buffer = DecompressItunesCdbIfNeeded(rawBuffer);
            if (buffer == null || buffer.Length < 104) return result;

            try
            {
                using (MemoryStream ms = new MemoryStream(buffer))
                using (BinaryReader r = new BinaryReader(ms))
                {
                    string rootMagic = Encoding.ASCII.GetString(r.ReadBytes(4));
                    if (rootMagic != "mhbd") return result;

                    uint headerLen = r.ReadUInt32();
                    uint totalLen = r.ReadUInt32();
                    if (headerLen >= buffer.Length || headerLen < 32) return result;

                    r.BaseStream.Seek(0x10, SeekOrigin.Begin);
                    result.Version = r.ReadUInt32();
                    r.BaseStream.Seek(0x18, SeekOrigin.Begin);
                    result.DbId = r.ReadUInt64();
                    if (headerLen >= 0x32)
                    {
                        r.BaseStream.Seek(0x24, SeekOrigin.Begin);
                        result.Id0x24 = r.ReadUInt64();
                        r.BaseStream.Seek(0x30, SeekOrigin.Begin);
                        result.HashingScheme = r.ReadUInt16();
                    }
                    if (headerLen >= 0x50)
                    {
                        r.BaseStream.Seek(0x48, SeekOrigin.Begin);
                        result.PersistentId = r.ReadUInt64();
                    }
                    result.HasHash58 = ItunesDbHash58.HasNonZeroHash58(buffer);

                    r.BaseStream.Seek(headerLen, SeekOrigin.Begin);

                    while (r.BaseStream.Position + 16 <= r.BaseStream.Length)
                    {
                        long dsPos = r.BaseStream.Position;
                        string dsMagic = Encoding.ASCII.GetString(r.ReadBytes(4));
                        if (dsMagic != "mhsd")
                        {
                            r.BaseStream.Seek(dsPos + 4, SeekOrigin.Begin);
                            continue;
                        }

                        uint dsHeaderLen = r.ReadUInt32();
                        uint dsTotalLen = r.ReadUInt32();
                        uint dsType = r.ReadUInt32();

                        if (dsTotalLen < 16 || dsPos + dsHeaderLen >= r.BaseStream.Length) break;

                        if (dsType == 1) // Track list dataset
                        {
                            ParseTrackDataset(r, dsPos, dsHeaderLen, dsTotalLen, ipodRoot, result.Tracks);
                        }
                        else if (dsType == 2) // Standard playlists dataset
                        {
                            ParsePlaylistDataset(r, dsPos, dsHeaderLen, dsTotalLen, result.Playlists);
                        }

                        if (dsPos + dsTotalLen <= dsPos || dsPos + dsTotalLen > r.BaseStream.Length) break;
                        r.BaseStream.Seek(dsPos + dsTotalLen, SeekOrigin.Begin);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("iTunesDB parse error: " + ex.Message);
            }

            return result;
        }

        private static void ParseTrackDataset(BinaryReader r, long dsPos, uint dsHeaderLen, uint dsTotalLen, string ipodRoot, List<TrackItem> tracks)
        {
            long trackListPos = dsPos + dsHeaderLen;
            r.BaseStream.Seek(trackListPos, SeekOrigin.Begin);

            string mhltMagic = Encoding.ASCII.GetString(r.ReadBytes(4));
            if (mhltMagic != "mhlt") return;

            uint mhltHeaderLen = r.ReadUInt32();
            uint numTracks = r.ReadUInt32();
            long curTrackPos = trackListPos + mhltHeaderLen;

            for (uint i = 0; i < numTracks; i++)
            {
                if (curTrackPos + 64 > r.BaseStream.Length) break;
                r.BaseStream.Seek(curTrackPos, SeekOrigin.Begin);

                string mhitMagic = Encoding.ASCII.GetString(r.ReadBytes(4));
                if (mhitMagic != "mhit") break;

                uint mhitHeaderLen = r.ReadUInt32();
                uint mhitTotalLen = r.ReadUInt32();
                if (mhitTotalLen < mhitHeaderLen || mhitHeaderLen < 64) break;

                uint numMhods = r.ReadUInt32();
                uint trackId = r.ReadUInt32();
                uint visible = r.ReadUInt32();
                uint fileTypeMarker = r.ReadUInt32();
                string fileType = DecodeFileTypeMarker(fileTypeMarker);

                r.BaseStream.Seek(curTrackPos + 31, SeekOrigin.Begin);
                byte rating = r.ReadByte();

                r.BaseStream.Seek(curTrackPos + 36, SeekOrigin.Begin);
                uint size = r.ReadUInt32();
                uint lengthMs = r.ReadUInt32();
                uint trackNum = r.ReadUInt32();
                uint totalTracks = r.ReadUInt32();
                uint year = r.ReadUInt32();
                uint bitrate = r.ReadUInt32();
                uint rawSampleRate = r.ReadUInt32();
                uint sampleRate = (rawSampleRate > 192000) ? (rawSampleRate >> 16) : rawSampleRate;

                int playCount = 0;
                int discNum = 1;
                int discTotal = 1;
                ulong dbid = 0;
                ushort artworkCount = 0;
                uint artworkSize = 0;
                byte hasArtworkFlag = 2;
                uint mhiiLink = 0;

                if (mhitHeaderLen >= 120 && curTrackPos + 120 <= r.BaseStream.Length)
                {
                    r.BaseStream.Seek(curTrackPos + 80, SeekOrigin.Begin);
                    playCount = (int)r.ReadUInt32();
                    r.BaseStream.Seek(curTrackPos + 92, SeekOrigin.Begin);
                    discNum = (int)r.ReadUInt32();
                    discTotal = (int)r.ReadUInt32();
                    r.BaseStream.Seek(curTrackPos + 112, SeekOrigin.Begin);
                    dbid = r.ReadUInt64();
                }

                if (mhitHeaderLen >= 132 && curTrackPos + 132 <= r.BaseStream.Length)
                {
                    r.BaseStream.Seek(curTrackPos + 124, SeekOrigin.Begin); // 0x7C
                    artworkCount = r.ReadUInt16();
                    r.BaseStream.Seek(curTrackPos + 128, SeekOrigin.Begin); // 0x80
                    artworkSize = r.ReadUInt32();
                }

                if (mhitHeaderLen >= 165 && curTrackPos + 165 <= r.BaseStream.Length)
                {
                    r.BaseStream.Seek(curTrackPos + 164, SeekOrigin.Begin); // 0xA4
                    hasArtworkFlag = r.ReadByte();
                }

                byte movieFlag = 0;
                if (mhitHeaderLen >= 178 && curTrackPos + 178 <= r.BaseStream.Length)
                {
                    r.BaseStream.Seek(curTrackPos + 177, SeekOrigin.Begin);
                    movieFlag = r.ReadByte();
                }

                // Exact libgpod offsets: mediatype=0xD0 (208), season_nr=0xD4 (212), episode_nr=0xD8 (216)
                uint mediaType = 1;
                uint seasonNr = 0;
                uint episodeNr = 0;
                if (mhitHeaderLen >= 212 && curTrackPos + 212 <= r.BaseStream.Length)
                {
                    r.BaseStream.Seek(curTrackPos + 208, SeekOrigin.Begin);
                    uint mt208 = r.ReadUInt32();
                    if (mt208 != 0) mediaType = mt208;
                }
                if (mhitHeaderLen >= 220 && curTrackPos + 220 <= r.BaseStream.Length)
                {
                    r.BaseStream.Seek(curTrackPos + 212, SeekOrigin.Begin);
                    seasonNr = r.ReadUInt32();
                    episodeNr = r.ReadUInt32();
                }

                // Exact libgpod offset for mhii_link is 0x160 (352) - required for Classic 6G/6.5G/7G artwork!
                if (mhitHeaderLen >= 356 && curTrackPos + 356 <= r.BaseStream.Length)
                {
                    r.BaseStream.Seek(curTrackPos + 352, SeekOrigin.Begin); // 0x160
                    mhiiLink = r.ReadUInt32();
                }

                // Parse child mhods
                long curMhodPos = curTrackPos + mhitHeaderLen;
                Dictionary<uint, string> mhods = new Dictionary<uint, string>();

                for (uint m = 0; m < numMhods; m++)
                {
                    if (curMhodPos + 24 > curTrackPos + mhitTotalLen || curMhodPos + 24 > r.BaseStream.Length) break;
                    r.BaseStream.Seek(curMhodPos, SeekOrigin.Begin);

                    string mhodMagic = Encoding.ASCII.GetString(r.ReadBytes(4));
                    if (mhodMagic != "mhod") break;

                    uint mhodHeaderLen = r.ReadUInt32();
                    uint mhodTotalLen = r.ReadUInt32();
                    uint mhodType = r.ReadUInt32();
                    uint u16 = r.ReadUInt32();
                    uint u20 = r.ReadUInt32();

                    if (mhodTotalLen < mhodHeaderLen || mhodHeaderLen < 24) break;

                    bool isStringMhod = (mhodType >= 1 && mhodType <= 14) || (mhodType >= 18 && mhodType <= 24);
                    if (isStringMhod && mhodTotalLen > mhodHeaderLen && curMhodPos + mhodTotalLen <= r.BaseStream.Length)
                    {
                        string decoded = DecodeMhodString(r, curMhodPos, mhodHeaderLen, mhodTotalLen, u16, u20);
                        if (!string.IsNullOrEmpty(decoded))
                        {
                            mhods[mhodType] = decoded;
                        }
                    }

                    curMhodPos += mhodTotalLen;
                }

                string rawLocation = mhods.ContainsKey(2) ? mhods[2] : "";
                string normIpodPath = NormalizeIpodPath(rawLocation);
                string absPath = "";
                try
                {
                    if (!string.IsNullOrEmpty(normIpodPath) && !string.IsNullOrEmpty(ipodRoot))
                        absPath = Path.Combine(ipodRoot, normIpodPath);
                }
                catch { absPath = ""; }

                string extFromPath = "";
                try { if (!string.IsNullOrEmpty(normIpodPath)) extFromPath = Path.GetExtension(normIpodPath).TrimStart('.').ToUpperInvariant(); } catch { }
                if (!string.IsNullOrEmpty(extFromPath)) fileType = extFromPath;
                if (string.IsNullOrEmpty(fileType)) fileType = "MP3";

                string title = mhods.ContainsKey(1) && !string.IsNullOrWhiteSpace(mhods[1]) ? mhods[1] : "";
                if (string.IsNullOrWhiteSpace(title) && !string.IsNullOrEmpty(normIpodPath))
                {
                    try { title = Path.GetFileNameWithoutExtension(normIpodPath); } catch { }
                }
                if (string.IsNullOrWhiteSpace(title)) title = string.Format("Track {0}", trackId);

                string album = mhods.ContainsKey(3) && !string.IsNullOrWhiteSpace(mhods[3]) ? mhods[3] : "Unknown Album";
                string artist = mhods.ContainsKey(4) && !string.IsNullOrWhiteSpace(mhods[4]) ? mhods[4] : "Unknown Artist";
                string genre = mhods.ContainsKey(5) && !string.IsNullOrWhiteSpace(mhods[5]) ? mhods[5] : "Music";
                string comment = mhods.ContainsKey(8) ? mhods[8] : "";
                string composer = mhods.ContainsKey(12) ? mhods[12] : "";
                string tvShow = mhods.ContainsKey(19) ? mhods[19] : "";
                string tvEpisode = mhods.ContainsKey(20) ? mhods[20] : "";
                string tvNetwork = mhods.ContainsKey(21) ? mhods[21] : "";
                string albumArtist = mhods.ContainsKey(22) ? mhods[22] : "";

                bool isVid = movieFlag == 1 ||
                             (mediaType & 0x02) != 0 || (mediaType & 0x40) != 0 || (mediaType & 0x20) != 0 || (mediaType & 0x2000) != 0 ||
                             fileType.Equals("M4V", StringComparison.OrdinalIgnoreCase) ||
                             fileType.Equals("MP4", StringComparison.OrdinalIgnoreCase) ||
                             fileType.Equals("MOV", StringComparison.OrdinalIgnoreCase);

                string cat = "music";
                if (isVid)
                {
                    if ((mediaType & 0x04) != 0) cat = "videopodcast";
                    else if ((mediaType & 0x40) != 0) cat = "tvshow";
                    else if ((mediaType & 0x20) != 0 || (mediaType & 0x2000) != 0) cat = "musicvideo";
                    else cat = "movie";
                }
                else if ((mediaType & 0x04) != 0)
                {
                    cat = "podcast";
                }

                TrackItem item = new TrackItem
                {
                    Id = (int)trackId,
                    DbId = dbid,
                    Title = title,
                    Artist = artist,
                    Album = album,
                    AlbumArtist = albumArtist,
                    Genre = genre,
                    Composer = composer,
                    Comment = comment,
                    TvShow = tvShow,
                    TvEpisode = tvEpisode,
                    TvNetwork = tvNetwork,
                    SeasonNumber = (int)seasonNr,
                    EpisodeNumber = (int)episodeNr,
                    Year = (int)year,
                    TrackNumber = (int)(trackNum > 0 ? trackNum : 1),
                    TotalTracks = (int)(totalTracks > 0 ? totalTracks : 1),
                    DiscNumber = discNum > 0 ? discNum : 1,
                    TotalDiscs = discTotal > 0 ? discTotal : 1,
                    LengthMs = (int)lengthMs,
                    Bitrate = (int)(bitrate > 0 ? (int)bitrate : (isVid ? 1500 : 192)),
                    SampleRate = (int)(sampleRate > 0 ? (int)sampleRate : 44100),
                    PlayCount = playCount,
                    Rating = rating,
                    Size = size,
                    FileType = fileType,
                    IpodPath = normIpodPath,
                    AbsolutePath = absPath,
                    ExistsOnDisk = !string.IsNullOrEmpty(absPath) && File.Exists(absPath),
                    InDatabase = true,
                    MediaType = mediaType,
                    Category = cat,
                    IsVideo = isVid,
                    MhiiLink = mhiiLink,
                    ArtworkCount = artworkCount,
                    ArtworkSize = artworkSize,
                    HasArtworkFlag = hasArtworkFlag
                };

                tracks.Add(item);
                curTrackPos += mhitTotalLen;
            }
        }

        private static void ParsePlaylistDataset(BinaryReader r, long dsPos, uint dsHeaderLen, uint dsTotalLen, List<Playlist> playlists)
        {
            long listPos = dsPos + dsHeaderLen;
            r.BaseStream.Seek(listPos, SeekOrigin.Begin);

            string mhlpMagic = Encoding.ASCII.GetString(r.ReadBytes(4));
            if (mhlpMagic != "mhlp") return;

            uint mhlpHeaderLen = r.ReadUInt32();
            uint numPlaylists = r.ReadUInt32();
            long curPlPos = listPos + mhlpHeaderLen;

            for (uint p = 0; p < numPlaylists; p++)
            {
                if (curPlPos + 48 > r.BaseStream.Length) break;
                r.BaseStream.Seek(curPlPos, SeekOrigin.Begin);

                string mhypMagic = Encoding.ASCII.GetString(r.ReadBytes(4));
                if (mhypMagic != "mhyp") break;

                uint mhypHeaderLen = r.ReadUInt32();
                uint mhypTotalLen = r.ReadUInt32();
                uint numMhods = r.ReadUInt32();
                uint numMhips = r.ReadUInt32();
                byte plType = r.ReadByte(); // 1 = Master Playlist

                if (mhypTotalLen < mhypHeaderLen || mhypHeaderLen < 48) break;

                ushort podFlag = 0;
                if (curPlPos + 44 <= r.BaseStream.Length)
                {
                    r.BaseStream.Seek(curPlPos + 42, SeekOrigin.Begin);
                    podFlag = r.ReadUInt16();
                }

                Playlist pl = new Playlist
                {
                    IsMaster = (plType == 1),
                    IsPodcast = (podFlag == 1),
                    Title = (plType == 1) ? "iPod" : string.Format("Playlist {0}", p + 1)
                };

                long cursor = curPlPos + mhypHeaderLen;
                for (uint m = 0; m < numMhods; m++)
                {
                    if (cursor + 24 > curPlPos + mhypTotalLen || cursor + 24 > r.BaseStream.Length) break;
                    r.BaseStream.Seek(cursor, SeekOrigin.Begin);
                    string mag = Encoding.ASCII.GetString(r.ReadBytes(4));
                    if (mag != "mhod") break;
                    uint hLen = r.ReadUInt32();
                    uint tLen = r.ReadUInt32();
                    uint mType = r.ReadUInt32();
                    uint u16 = r.ReadUInt32();
                    uint u20 = r.ReadUInt32();
                    if (tLen < hLen) break;

                    if (mType == 1)
                    {
                        string name = DecodeMhodString(r, cursor, hLen, tLen, u16, u20);
                        if (!string.IsNullOrWhiteSpace(name)) pl.Title = name;
                    }
                    cursor += tLen;
                }

                for (uint h = 0; h < numMhips; h++)
                {
                    if (cursor + 32 > curPlPos + mhypTotalLen || cursor + 32 > r.BaseStream.Length) break;
                    r.BaseStream.Seek(cursor, SeekOrigin.Begin);
                    string mag = Encoding.ASCII.GetString(r.ReadBytes(4));
                    if (mag != "mhip") break;
                    uint hLen = r.ReadUInt32();
                    uint tLen = r.ReadUInt32();
                    r.BaseStream.Seek(cursor + 24, SeekOrigin.Begin);
                    uint tid = r.ReadUInt32();
                    if (tid > 0) pl.TrackIds.Add((int)tid);
                    if (tLen < hLen) break;
                    cursor += tLen;
                }

                playlists.Add(pl);
                curPlPos += mhypTotalLen;
            }
        }

        private static string DecodeFileTypeMarker(uint marker)
        {
            if (marker == 0) return "";
            char[] chars = new char[4];
            chars[0] = (char)((marker >> 24) & 0xFF);
            chars[1] = (char)((marker >> 16) & 0xFF);
            chars[2] = (char)((marker >> 8) & 0xFF);
            chars[3] = (char)(marker & 0xFF);
            string s = CleanString(new string(chars));
            if (s.Length >= 2) return s.ToUpperInvariant();
            return "";
        }

        private static string DecodeMhodString(BinaryReader r, long curMhodPos, uint mhodHeaderLen, uint mhodTotalLen, uint u16, uint u20)
        {
            try
            {
                long payloadStart = curMhodPos + mhodHeaderLen;
                int payloadAvailable = (int)(mhodTotalLen - mhodHeaderLen);

                if (payloadAvailable >= 16)
                {
                    r.BaseStream.Seek(payloadStart, SeekOrigin.Begin);
                    uint posField = r.ReadUInt32();
                    uint strByteLen = r.ReadUInt32();
                    uint encField = r.ReadUInt32();
                    uint unk4 = r.ReadUInt32();

                    if (strByteLen > 0 && strByteLen <= (uint)(payloadAvailable - 16) && (u16 == 0 || posField == 1 || posField == 2))
                    {
                        byte[] stdBytes = r.ReadBytes((int)strByteLen);
                        string s = (posField == 2) ? Encoding.UTF8.GetString(stdBytes) : Encoding.Unicode.GetString(stdBytes);
                        return CleanString(s);
                    }
                }

                r.BaseStream.Seek(payloadStart, SeekOrigin.Begin);
                int toRead = (u20 > 0 && u20 <= (uint)payloadAvailable) ? (int)u20 : payloadAvailable;
                byte[] raw = r.ReadBytes(toRead);
                string val = (u16 == 2) ? Encoding.UTF8.GetString(raw) : Encoding.Unicode.GetString(raw);
                if (val.Length > 0 && val[0] == '\0')
                    val = Encoding.UTF8.GetString(raw);
                return CleanString(val);
            }
            catch
            {
                return "";
            }
        }

        public static string CleanString(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            StringBuilder sb = new StringBuilder(input.Length);
            foreach (char c in input)
            {
                if (c == '\0' || c == '\uFEFF' || c == '\uFFFE') continue;
                if (c >= 32 || c == '\t') sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        private static string NormalizeIpodPath(string rawLocation)
        {
            string s = CleanString(rawLocation);
            if (string.IsNullOrEmpty(s)) return "";

            int idx = s.IndexOf("iPod_Control", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0) s = s.Substring(idx);
            else s = s.TrimStart(':', '\\', '/');

            s = s.Replace(':', Path.DirectorySeparatorChar)
                 .Replace('/', Path.DirectorySeparatorChar);

            foreach (char bad in Path.GetInvalidPathChars())
            {
                s = s.Replace(bad.ToString(), "");
            }
            return s;
        }
    }
}
