using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Weepogs.Models;

namespace Weepogs.Database
{
    public class ArtworkFormatSpec
    {
        public int FormatId { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool BigEndian { get; set; }

        public int ByteSize { get { return Width * Height * 2; } }

        public ArtworkFormatSpec(int id, int w, int h, bool bigEndian = false)
        {
            FormatId = id;
            Width = w;
            Height = h;
            BigEndian = bigEndian;
        }
    }

    public class ParsedThumbRef
    {
        public int FormatId { get; set; }
        public uint Offset { get; set; }
        public uint ImageSize { get; set; }
        public short Width { get; set; }
        public short Height { get; set; }
        public short VertPad { get; set; }
        public short HorizPad { get; set; }
        public string IthmbFileName { get; set; }
    }

    public class ParsedArtworkEntry
    {
        public uint ImageId { get; set; }
        public ulong SongDbId { get; set; }
        public uint OrigImageSize { get; set; }
        public List<ParsedThumbRef> Thumbs { get; set; }

        public ParsedArtworkEntry()
        {
            Thumbs = new List<ParsedThumbRef>();
        }
    }

    /// <summary>
    /// Complete libgpod-compliant iPod ArtworkDB + .ithmb (RGB565LE) reader/writer
    /// plus MP3 ID3v2 (APIC/PIC) and MP4/M4A (covr) embedded cover art extractor.
    /// Supports iPod Classic 6G/6.5G/7G (formats 1061, 1055, 1068, 1060), Video 5G/5.5G (1028, 1029),
    /// and Nano 1G-4G with zero iTunes dependency.
    /// </summary>
    public static class ArtworkDbManager
    {
        private const uint MAC_EPOCH_OFFSET = 2082844800;
        private const long ITHUMB_MAX_SIZE = 250L * 1024L * 1024L;

        public static List<ArtworkFormatSpec> GetFormatsForDevice(IpodDevice device)
        {
            string model = device != null ? (device.ModelName ?? "").ToUpperInvariant() : "";
            string pid = device != null ? (device.UsbPid ?? "").ToUpperInvariant() : "";

            if (model.Contains("VIDEO 5G") || pid == "1209")
            {
                return new List<ArtworkFormatSpec>
                {
                    new ArtworkFormatSpec(1028, 100, 100),
                    new ArtworkFormatSpec(1029, 200, 200)
                };
            }

            if (model.Contains("NANO 4G") || pid == "1263")
            {
                return new List<ArtworkFormatSpec>
                {
                    new ArtworkFormatSpec(1055, 128, 128),
                    new ArtworkFormatSpec(1068, 128, 128),
                    new ArtworkFormatSpec(1071, 240, 240),
                    new ArtworkFormatSpec(1074, 50, 50),
                    new ArtworkFormatSpec(1078, 80, 80),
                    new ArtworkFormatSpec(1084, 240, 240)
                };
            }

            if (model.Contains("NANO 1G") || model.Contains("NANO 2G") || pid == "120A")
            {
                return new List<ArtworkFormatSpec>
                {
                    new ArtworkFormatSpec(1031, 42, 42),
                    new ArtworkFormatSpec(1027, 100, 100)
                };
            }

            // Default: iPod Classic 6G / 6.5G / 7G & Nano 3G (exact libgpod ipod_classic_1_cover_art_info)
            return new List<ArtworkFormatSpec>
            {
                new ArtworkFormatSpec(1061, 56, 56),
                new ArtworkFormatSpec(1055, 128, 128),
                new ArtworkFormatSpec(1068, 128, 128),
                new ArtworkFormatSpec(1060, 320, 320)
            };
        }

        public static bool DeviceSupportsSparseArtwork(IpodDevice device)
        {
            if (device == null) return true;
            string model = (device.ModelName ?? "").ToUpperInvariant();
            string pid = (device.UsbPid ?? "").ToUpperInvariant();
            if (model.Contains("VIDEO 5G") || pid == "1209" || model.Contains("MINI"))
                return false;
            return true; // Classic 6G/6.5G/7G & Nano 3G/4G use mhii_link sparse artwork!
        }

        // ======================= ARTWORKDB PARSER =======================

        public static List<ParsedArtworkEntry> ParseArtworkDb(string ipodRoot)
        {
            List<ParsedArtworkEntry> entries = new List<ParsedArtworkEntry>();
            if (string.IsNullOrEmpty(ipodRoot)) return entries;

            string dbPath = Path.Combine(ipodRoot, "iPod_Control", "Artwork", "ArtworkDB");
            if (!File.Exists(dbPath)) return entries;

            try
            {
                byte[] buf = File.ReadAllBytes(dbPath);
                return ParseArtworkDbBytes(buf);
            }
            catch
            {
                return entries;
            }
        }

        public static List<ParsedArtworkEntry> ParseArtworkDbBytes(byte[] buf)
        {
            List<ParsedArtworkEntry> entries = new List<ParsedArtworkEntry>();
            if (buf == null || buf.Length < 48) return entries;

            try
            {
                using (MemoryStream ms = new MemoryStream(buf))
                using (BinaryReader r = new BinaryReader(ms))
                {
                    if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "mhfd") return entries;
                    uint mhfdHeaderLen = r.ReadUInt32();
                    uint mhfdTotalLen = r.ReadUInt32();
                    r.BaseStream.Seek(0x14, SeekOrigin.Begin);
                    uint numChildren = r.ReadUInt32();

                    long curPos = mhfdHeaderLen;
                    for (uint c = 0; c < numChildren; c++)
                    {
                        if (curPos + 16 > buf.Length) break;
                        r.BaseStream.Seek(curPos, SeekOrigin.Begin);
                        string magic = Encoding.ASCII.GetString(r.ReadBytes(4));
                        if (magic != "mhsd") break;

                        uint mhsdHeaderLen = r.ReadUInt32();
                        uint mhsdTotalLen = r.ReadUInt32();
                        ushort mhsdIndex = r.ReadUInt16();

                        if (mhsdIndex == 1 && curPos + mhsdHeaderLen + 12 <= buf.Length)
                        {
                            ParseMhli(r, curPos + mhsdHeaderLen, curPos + mhsdTotalLen, entries);
                        }

                        if (mhsdTotalLen < mhsdHeaderLen) break;
                        curPos += mhsdTotalLen;
                    }
                }
            }
            catch { }

            return entries;
        }

        private static void ParseMhli(BinaryReader r, long mhliPos, long endLimit, List<ParsedArtworkEntry> entries)
        {
            r.BaseStream.Seek(mhliPos, SeekOrigin.Begin);
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "mhli") return;
            uint mhliHeaderLen = r.ReadUInt32();
            uint numImages = r.ReadUInt32();

            long curMhii = mhliPos + mhliHeaderLen;
            for (uint i = 0; i < numImages; i++)
            {
                if (curMhii + 52 > endLimit || curMhii + 52 > r.BaseStream.Length) break;
                r.BaseStream.Seek(curMhii, SeekOrigin.Begin);
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "mhii") break;

                uint mhiiHeaderLen = r.ReadUInt32();
                uint mhiiTotalLen = r.ReadUInt32();
                uint numMhods = r.ReadUInt32();
                uint imageId = r.ReadUInt32();
                ulong songId = r.ReadUInt64();
                r.BaseStream.Seek(curMhii + 48, SeekOrigin.Begin);
                uint origImgSize = r.ReadUInt32();

                ParsedArtworkEntry entry = new ParsedArtworkEntry
                {
                    ImageId = imageId,
                    SongDbId = songId,
                    OrigImageSize = origImgSize
                };

                long curMhod = curMhii + mhiiHeaderLen;
                for (uint m = 0; m < numMhods; m++)
                {
                    if (curMhod + 24 > curMhii + mhiiTotalLen || curMhod + 24 > r.BaseStream.Length) break;
                    r.BaseStream.Seek(curMhod, SeekOrigin.Begin);
                    if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "mhod") break;
                    uint mhodHeaderLen = r.ReadUInt32();
                    uint mhodTotalLen = r.ReadUInt32();
                    ushort mhodType = r.ReadUInt16();

                    if (mhodType == 2 && curMhod + mhodHeaderLen + 36 <= curMhod + mhodTotalLen)
                    {
                        ParsedThumbRef tr = ParseMhni(r, curMhod + mhodHeaderLen, curMhod + mhodTotalLen);
                        if (tr != null) entry.Thumbs.Add(tr);
                    }

                    if (mhodTotalLen < mhodHeaderLen) break;
                    curMhod += mhodTotalLen;
                }

                entries.Add(entry);
                if (mhiiTotalLen < mhiiHeaderLen) break;
                curMhii += mhiiTotalLen;
            }
        }

        private static ParsedThumbRef ParseMhni(BinaryReader r, long mhniPos, long limit)
        {
            r.BaseStream.Seek(mhniPos, SeekOrigin.Begin);
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "mhni") return null;

            uint mhniHeaderLen = r.ReadUInt32();
            uint mhniTotalLen = r.ReadUInt32();
            uint numChildren = r.ReadUInt32();
            int formatId = r.ReadInt32();
            uint offset = r.ReadUInt32();
            uint imgSize = r.ReadUInt32();
            short vPad = r.ReadInt16();
            short hPad = r.ReadInt16();
            short height = r.ReadInt16();
            short width = r.ReadInt16();

            string filename = string.Format("F{0}_1.ithmb", formatId);

            long mhodPos = mhniPos + mhniHeaderLen;
            if (numChildren >= 1 && mhodPos + 36 <= mhniPos + mhniTotalLen && mhodPos + 36 <= limit)
            {
                r.BaseStream.Seek(mhodPos, SeekOrigin.Begin);
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) == "mhod")
                {
                    uint mHLen = r.ReadUInt32();
                    uint mTLen = r.ReadUInt32();
                    ushort mType = r.ReadUInt16();
                    if (mType == 3)
                    {
                        r.BaseStream.Seek(mhodPos + 24, SeekOrigin.Begin);
                        uint strLen = r.ReadUInt32();
                        byte enc = r.ReadByte();
                        r.BaseStream.Seek(mhodPos + 36, SeekOrigin.Begin);
                        if (strLen > 0 && mhodPos + 36 + strLen <= r.BaseStream.Length)
                        {
                            byte[] sb = r.ReadBytes((int)strLen);
                            string rawName = (enc == 2) ? Encoding.Unicode.GetString(sb) : Encoding.UTF8.GetString(sb);
                            rawName = ItunesDbParser.CleanString(rawName).TrimStart(':', '\\', '/').Replace(':', Path.DirectorySeparatorChar);
                            if (!string.IsNullOrWhiteSpace(rawName)) filename = rawName;
                        }
                    }
                }
            }

            return new ParsedThumbRef
            {
                FormatId = formatId,
                Offset = offset,
                ImageSize = imgSize,
                Width = width,
                Height = height,
                VertPad = vPad,
                HorizPad = hPad,
                IthmbFileName = filename
            };
        }

        // ======================= DECODE .ITHMB RGB565 -> PNG BYTES =======================

        public static byte[] DecodeBestThumbToPngBytes(string ipodRoot, ParsedArtworkEntry entry)
        {
            if (entry == null || entry.Thumbs == null || entry.Thumbs.Count == 0) return null;

            // Pick largest thumbnail (e.g., 320x320 format 1060 or 200x200 format 1029) so re-encoding never degrades quality!
            ParsedThumbRef best = null;
            foreach (ParsedThumbRef t in entry.Thumbs)
            {
                if (t.Width <= 0 || t.Height <= 0 || t.ImageSize <= 0) continue;
                if (best == null || (t.Width * t.Height) > (best.Width * best.Height))
                    best = t;
            }
            if (best == null) return null;

            string artworkDir = Path.Combine(ipodRoot, "iPod_Control", "Artwork");
            string filePath = Path.Combine(artworkDir, best.IthmbFileName);
            if (!File.Exists(filePath))
            {
                string alt = Path.Combine(artworkDir, Path.GetFileName(best.IthmbFileName));
                if (File.Exists(alt)) filePath = alt;
                else return null;
            }

            try
            {
                int w = best.Width;
                int h = best.Height;
                // Infer canvas dimensions from ImageSize when padding exists
                int expectedBytes = w * h * 2;
                int canvasW = w;
                int canvasH = h;
                if ((int)best.ImageSize != expectedBytes && best.ImageSize > 0)
                {
                    int side = (int)Math.Round(Math.Sqrt(best.ImageSize / 2.0));
                    if (side * side * 2 == (int)best.ImageSize)
                    {
                        canvasW = side;
                        canvasH = side;
                    }
                }

                int bytesToRead = canvasW * canvasH * 2;
                byte[] rgb565 = new byte[bytesToRead];
                using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (best.Offset + bytesToRead > fs.Length) return null;
                    fs.Seek(best.Offset, SeekOrigin.Begin);
                    int read = fs.Read(rgb565, 0, bytesToRead);
                    if (read < bytesToRead) return null;
                }

                return DecodeRgb565ToPngBytes(rgb565, canvasW, canvasH);
            }
            catch
            {
                return null;
            }
        }

        public static byte[] DecodeRgb565ToPngBytes(byte[] rgb565, int width, int height)
        {
            using (Bitmap bmp = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                BitmapData bd = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
                try
                {
                    int stride = bd.Stride;
                    byte[] rowBuf = new byte[stride];
                    int srcIdx = 0;
                    for (int y = 0; y < height; y++)
                    {
                        int dst = 0;
                        for (int x = 0; x < width; x++)
                        {
                            ushort p = (ushort)(rgb565[srcIdx] | (rgb565[srcIdx + 1] << 8));
                            srcIdx += 2;
                            byte r = (byte)(((p >> 11) & 0x1F) * 255 / 31);
                            byte g = (byte)(((p >> 5) & 0x3F) * 255 / 63);
                            byte b = (byte)((p & 0x1F) * 255 / 31);
                            // GDI+ Format24bppRgb stores BGR in memory
                            rowBuf[dst++] = b;
                            rowBuf[dst++] = g;
                            rowBuf[dst++] = r;
                        }
                        Marshal.Copy(rowBuf, 0, IntPtr.Add(bd.Scan0, y * stride), stride);
                    }
                }
                finally
                {
                    bmp.UnlockBits(bd);
                }

                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    return ms.ToArray();
                }
            }
        }

        // ======================= ENCODE IMAGE -> RGB565LE =======================

        public static byte[] EncodeImageToRgb565(byte[] imageBytes, int targetW, int targetH, bool bigEndian = false)
        {
            using (MemoryStream ms = new MemoryStream(imageBytes))
            using (Image src = Image.FromStream(ms))
            using (Bitmap square = new Bitmap(targetW, targetH, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(square))
                {
                    g.Clear(Color.Black);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                    // Center-crop / fill square cleanly if nearly square, else fit with black letterbox
                    double aspect = (double)src.Width / Math.Max(1, src.Height);
                    if (aspect >= 0.85 && aspect <= 1.18)
                    {
                        g.DrawImage(src, new Rectangle(0, 0, targetW, targetH));
                    }
                    else
                    {
                        double scale = Math.Min((double)targetW / src.Width, (double)targetH / src.Height);
                        int drawW = Math.Max(1, (int)Math.Round(src.Width * scale));
                        int drawH = Math.Max(1, (int)Math.Round(src.Height * scale));
                        int ox = (targetW - drawW) / 2;
                        int oy = (targetH - drawH) / 2;
                        g.DrawImage(src, new Rectangle(ox, oy, drawW, drawH));
                    }
                }

                byte[] output = new byte[targetW * targetH * 2];
                BitmapData bd = square.LockBits(new Rectangle(0, 0, targetW, targetH), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                try
                {
                    int stride = bd.Stride;
                    byte[] rowBuf = new byte[stride];
                    int outIdx = 0;
                    for (int y = 0; y < targetH; y++)
                    {
                        Marshal.Copy(IntPtr.Add(bd.Scan0, y * stride), rowBuf, 0, stride);
                        int px = 0;
                        for (int x = 0; x < targetW; x++)
                        {
                            byte b = rowBuf[px++];
                            byte g = rowBuf[px++];
                            byte r = rowBuf[px++];
                            ushort rgb565 = (ushort)(((r >> 3) << 11) | ((g >> 2) << 5) | (b >> 3));
                            if (bigEndian)
                            {
                                output[outIdx++] = (byte)(rgb565 >> 8);
                                output[outIdx++] = (byte)(rgb565 & 0xFF);
                            }
                            else
                            {
                                output[outIdx++] = (byte)(rgb565 & 0xFF);
                                output[outIdx++] = (byte)(rgb565 >> 8);
                            }
                        }
                    }
                }
                finally
                {
                    square.UnlockBits(bd);
                }
                return output;
            }
        }

        // ======================= HYDRATE TRACKS WITH EXISTING ARTWORK =======================

        /// <summary>
        /// Loads existing album art for tracks from ArtworkDB + .ithmb (matching both mhii_link AND dbid),
        /// and falls back to extracting embedded MP3 APIC / MP4 covr cover art from audio files!
        /// </summary>
        public static void PopulateTrackArtwork(string ipodRoot, List<TrackItem> tracks, bool extractEmbeddedFallback = true)
        {
            if (tracks == null || tracks.Count == 0) return;

            List<ParsedArtworkEntry> artEntries = ParseArtworkDb(ipodRoot);
            Dictionary<uint, ParsedArtworkEntry> byImageId = new Dictionary<uint, ParsedArtworkEntry>();
            Dictionary<ulong, ParsedArtworkEntry> bySongDbId = new Dictionary<ulong, ParsedArtworkEntry>();

            foreach (ParsedArtworkEntry e in artEntries)
            {
                if (e.ImageId > 0) byImageId[e.ImageId] = e;
                if (e.SongDbId > 0) bySongDbId[e.SongDbId] = e;
            }

            // Cache decoded PNG bytes by ArtworkDB ImageId so 12 songs on an album decode only ONCE!
            Dictionary<uint, byte[]> decodedByImageId = new Dictionary<uint, byte[]>();
            // Also cache embedded art by album key to speed up extraction across large libraries
            Dictionary<string, byte[]> embeddedByAlbum = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

            // RECOVERY PASS: Only if ArtworkDB has NOT been rewritten yet (i.e. ArtworkDB still holds
            // original iTunes image IDs) AND the current iTunesDB lost ALL MhiiLinks,
            // recover original MhiiLink + DbId from iTunesDB.weepogs_orig / iTunesDB.podflow_orig / iTunesDB.bak!
            Dictionary<string, TrackItem> origByPath = null;
            Dictionary<string, TrackItem> origByFileName = null;
            string artOrigBak = string.IsNullOrEmpty(ipodRoot) ? "" : Path.Combine(ipodRoot, "iPod_Control", "Artwork", "ArtworkDB.weepogs_orig");
            string artLegacyBak = string.IsNullOrEmpty(ipodRoot) ? "" : Path.Combine(ipodRoot, "iPod_Control", "Artwork", "ArtworkDB.podflow_orig");
            if (artEntries.Count > 0 && !File.Exists(artOrigBak) && !File.Exists(artLegacyBak))
            {
                bool anyCurrentLink = false;
                foreach (TrackItem t in tracks)
                {
                    if (t.MhiiLink > 0) { anyCurrentLink = true; break; }
                }
                if (!anyCurrentLink)
                {
                    LoadBackupArtworkLinks(ipodRoot, out origByPath, out origByFileName);
                }
            }

            foreach (TrackItem t in tracks)
            {
                if (t.ArtworkCleared) continue;
                if (t.ArtworkData != null && t.ArtworkData.Length > 0) continue;

                ParsedArtworkEntry match = null;
                if (t.MhiiLink > 0 && byImageId.ContainsKey(t.MhiiLink))
                    match = byImageId[t.MhiiLink];
                else if (t.DbId > 0 && bySongDbId.ContainsKey(t.DbId))
                    match = bySongDbId[t.DbId];

                // Fallback to original backup iTunesDB link recovery if current iTunesDB lost MhiiLink!
                bool recoveredViaFallback = false;
                if (match == null && (origByPath != null || origByFileName != null))
                {
                    TrackItem orig = FindMatchingBackupTrack(t, origByPath, origByFileName);
                    if (orig != null)
                    {
                        if (orig.MhiiLink > 0 && byImageId.ContainsKey(orig.MhiiLink))
                        {
                            match = byImageId[orig.MhiiLink];
                            recoveredViaFallback = true;
                        }
                        else if (orig.DbId > 0 && bySongDbId.ContainsKey(orig.DbId))
                        {
                            match = bySongDbId[orig.DbId];
                            recoveredViaFallback = true;
                        }
                    }
                }

                if (match != null)
                {
                    byte[] png;
                    if (!decodedByImageId.TryGetValue(match.ImageId, out png))
                    {
                        png = DecodeBestThumbToPngBytes(ipodRoot, match);
                        decodedByImageId[match.ImageId] = png;
                    }
                    if (png != null && png.Length > 0)
                    {
                        bool dbHadNoLink = (t.MhiiLink == 0 || t.HasArtworkFlag != 1);
                        t.SetArtworkBytes(png);
                        t.MhiiLink = match.ImageId;
                        t.ArtworkCount = 1;
                        t.ArtworkSize = match.OrigImageSize > 0 ? match.OrigImageSize : (uint)png.Length;
                        t.HasArtworkFlag = 1;
                        if (recoveredViaFallback || dbHadNoLink) t.ArtworkNeedsSync = true;
                        continue;
                    }
                }

                if (extractEmbeddedFallback && !string.IsNullOrEmpty(t.AbsolutePath) && File.Exists(t.AbsolutePath))
                {
                    string albKey = BuildAlbumCacheKey(t);
                    byte[] emb;
                    if (!string.IsNullOrEmpty(albKey) && embeddedByAlbum.TryGetValue(albKey, out emb))
                    {
                        if (emb != null && emb.Length > 0)
                        {
                            t.SetArtworkBytes(emb);
                            t.ArtworkCount = 1;
                            t.ArtworkSize = (uint)emb.Length;
                            t.HasArtworkFlag = 1;
                            t.ArtworkNeedsSync = true;
                        }
                    }
                    else
                    {
                        emb = ExtractEmbeddedCoverArt(t.AbsolutePath);
                        if (!string.IsNullOrEmpty(albKey)) embeddedByAlbum[albKey] = emb;
                        if (emb != null && emb.Length > 0)
                        {
                            t.SetArtworkBytes(emb);
                            t.ArtworkCount = 1;
                            t.ArtworkSize = (uint)emb.Length;
                            t.HasArtworkFlag = 1;
                            t.ArtworkNeedsSync = true;
                        }
                    }
                }
            }

            // FINAL SIBLING PASS: If at least one song on a named album recovered art (e.g. via SongDbId in ArtworkDB
            // when sparse mhii_link only pointed from track 1), share that cover with sibling tracks of the exact same album!
            Dictionary<string, byte[]> recoveredByAlbum = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (TrackItem t in tracks)
            {
                if (t.ArtworkData != null && t.ArtworkData.Length >= 64)
                {
                    string k = BuildAlbumCacheKey(t);
                    if (!string.IsNullOrEmpty(k) && !recoveredByAlbum.ContainsKey(k))
                        recoveredByAlbum[k] = t.ArtworkData;
                }
            }
            if (recoveredByAlbum.Count > 0)
            {
                foreach (TrackItem t in tracks)
                {
                    if (t.ArtworkCleared || (t.ArtworkData != null && t.ArtworkData.Length >= 64)) continue;
                    string k = BuildAlbumCacheKey(t);
                    byte[] sharedArt;
                    if (!string.IsNullOrEmpty(k) && recoveredByAlbum.TryGetValue(k, out sharedArt))
                    {
                        t.SetArtworkBytes(sharedArt);
                        t.ArtworkNeedsSync = true;
                    }
                }
            }
        }

        private static void LoadBackupArtworkLinks(string ipodRoot, out Dictionary<string, TrackItem> byPath, out Dictionary<string, TrackItem> byFileName)
        {
            byPath = null;
            byFileName = null;
            if (string.IsNullOrEmpty(ipodRoot)) return;

            string itunesDir = Path.Combine(ipodRoot, "iPod_Control", "iTunes");
            string[] candidates = new string[]
            {
                Path.Combine(itunesDir, "iTunesDB.weepogs_orig"),
                Path.Combine(itunesDir, "iTunesDB.podflow_orig"),
                Path.Combine(itunesDir, "iTunesDB.bak")
            };

            foreach (string bakPath in candidates)
            {
                if (!File.Exists(bakPath)) continue;
                try
                {
                    byte[] raw = File.ReadAllBytes(bakPath);
                    ParsedItunesDb parsed = ItunesDbParser.ParseFull(raw, ipodRoot);
                    if (parsed == null || parsed.Tracks == null || parsed.Tracks.Count == 0) continue;

                    byPath = new Dictionary<string, TrackItem>(StringComparer.OrdinalIgnoreCase);
                    byFileName = new Dictionary<string, TrackItem>(StringComparer.OrdinalIgnoreCase);
                    foreach (TrackItem bt in parsed.Tracks)
                    {
                        if (bt.MhiiLink == 0 && bt.DbId == 0) continue;
                        if (!string.IsNullOrEmpty(bt.IpodPath))
                            byPath[bt.IpodPath.Replace(':', '\\').TrimStart('\\')] = bt;
                        if (!string.IsNullOrEmpty(bt.FileName))
                            byFileName[bt.FileName] = bt;
                    }
                    if (byPath.Count > 0 || byFileName.Count > 0) return;
                }
                catch { }
            }
        }

        private static TrackItem FindMatchingBackupTrack(TrackItem t, Dictionary<string, TrackItem> byPath, Dictionary<string, TrackItem> byFileName)
        {
            TrackItem found = null;
            if (byPath != null && !string.IsNullOrEmpty(t.IpodPath))
            {
                string norm = t.IpodPath.Replace(':', '\\').TrimStart('\\');
                if (byPath.TryGetValue(norm, out found)) return found;
            }
            if (byFileName != null && !string.IsNullOrEmpty(t.FileName))
            {
                if (byFileName.TryGetValue(t.FileName, out found)) return found;
            }
            return null;
        }

        private static string BuildAlbumCacheKey(TrackItem t)
        {
            if (t.IsVideo && !string.Equals(t.Category, "tvshow", StringComparison.OrdinalIgnoreCase))
                return null;
            if (string.IsNullOrWhiteSpace(t.Album) ||
                t.Album.Equals("Unknown Album", StringComparison.OrdinalIgnoreCase) ||
                t.Album.Equals("Videos", StringComparison.OrdinalIgnoreCase))
                return null;
            return (t.Artist ?? "") + "||" + t.Album;
        }

        // ======================= EMBEDDED MP3 (APIC/PIC) & MP4 (covr) EXTRACTOR =======================

        public static byte[] ExtractEmbeddedCoverArt(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;
            string ext = (Path.GetExtension(filePath) ?? "").ToLowerInvariant();

            try
            {
                if (ext == ".mp3") return ExtractMp3Apic(filePath);
                if (ext == ".m4a" || ext == ".m4b" || ext == ".m4v" || ext == ".mp4") return ExtractMp4Covr(filePath);
            }
            catch { }
            return null;
        }

        private static byte[] ExtractMp3Apic(string filePath)
        {
            using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] hdr = new byte[10];
                if (fs.Read(hdr, 0, 10) != 10 || hdr[0] != 'I' || hdr[1] != 'D' || hdr[2] != '3') return null;

                int ver = hdr[3];
                int tagSize = ((hdr[6] & 0x7F) << 21) | ((hdr[7] & 0x7F) << 14) | ((hdr[8] & 0x7F) << 7) | (hdr[9] & 0x7F);
                int toRead = Math.Min(tagSize, (int)Math.Min(4 * 1024 * 1024, fs.Length - 10));
                if (toRead <= 16) return null;

                byte[] data = new byte[toRead];
                int read = fs.Read(data, 0, toRead);

                int pos = 0;
                // Skip ID3v2 extended header if flag bit 6 set
                if ((hdr[5] & 0x40) != 0 && read >= 4)
                {
                    int extSize = (ver == 4)
                        ? (((data[0] & 0x7F) << 21) | ((data[1] & 0x7F) << 14) | ((data[2] & 0x7F) << 7) | (data[3] & 0x7F))
                        : ((data[0] << 24) | (data[1] << 16) | (data[2] << 8) | data[3]);
                    if (extSize > 0 && extSize < read) pos += (ver == 4 ? extSize : extSize + 4);
                }

                if (ver == 2)
                {
                    while (pos + 6 < read)
                    {
                        if (data[pos] == 0) break;
                        string id = Encoding.ASCII.GetString(data, pos, 3);
                        int fSize = (data[pos + 3] << 16) | (data[pos + 4] << 8) | data[pos + 5];
                        if (fSize <= 0 || pos + 6 + fSize > read) break;
                        if (id == "PIC")
                        {
                            return ParseApicImageSlice(data, pos + 6, fSize, true);
                        }
                        pos += 6 + fSize;
                    }
                }
                else
                {
                    while (pos + 10 < read)
                    {
                        if (data[pos] == 0) break;
                        string id = Encoding.ASCII.GetString(data, pos, 4);
                        int fSize = (ver == 4)
                            ? (((data[pos + 4] & 0x7F) << 21) | ((data[pos + 5] & 0x7F) << 14) | ((data[pos + 6] & 0x7F) << 7) | (data[pos + 7] & 0x7F))
                            : ((data[pos + 4] << 24) | (data[pos + 5] << 16) | (data[pos + 6] << 8) | data[pos + 7]);

                        if (fSize <= 0 || pos + 10 + fSize > read) break;
                        if (id == "APIC")
                        {
                            return ParseApicImageSlice(data, pos + 10, fSize, false);
                        }
                        pos += 10 + fSize;
                    }
                }
            }
            return null;
        }

        private static byte[] ParseApicImageSlice(byte[] data, int start, int len, bool isId3v22)
        {
            int end = start + len;
            int p = start;
            if (p >= end) return null;

            byte enc = data[p++];
            if (isId3v22)
            {
                p += 3; // 3-byte image format ("JPG" / "PNG")
            }
            else
            {
                // Null-terminated MIME type
                while (p < end && data[p] != 0) p++;
                p++;
            }
            if (p >= end) return null;

            p++; // picture type byte
            // Skip null-terminated description
            if (enc == 1 || enc == 2)
            {
                while (p + 1 < end && !(data[p] == 0 && data[p + 1] == 0)) p += 2;
                p += 2;
            }
            else
            {
                while (p < end && data[p] != 0) p++;
                p++;
            }

            // Also scan forward for JPEG (FF D8 FF) or PNG (89 50 4E 47) magic in case of non-standard padding
            int imgStart = p;
            if (imgStart >= end || !IsImageMagic(data, imgStart, end))
            {
                int found = FindImageMagic(data, start, end);
                if (found >= 0) imgStart = found;
                else return null;
            }

            int imgLen = end - imgStart;
            if (imgLen < 64) return null;
            byte[] img = new byte[imgLen];
            Buffer.BlockCopy(data, imgStart, img, 0, imgLen);
            return img;
        }

        private static byte[] ExtractMp4Covr(string filePath)
        {
            using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                // Check first 512KB and last 512KB (moov can be at front or end of MP4/M4A)
                int chunk = (int)Math.Min(1024 * 1024, fs.Length);
                byte[] buf = new byte[chunk];
                int read = fs.Read(buf, 0, chunk);
                byte[] found = SearchMp4CovrBuffer(buf, read);
                if (found != null) return found;

                if (fs.Length > chunk)
                {
                    fs.Seek(-chunk, SeekOrigin.End);
                    read = fs.Read(buf, 0, chunk);
                    return SearchMp4CovrBuffer(buf, read);
                }
            }
            return null;
        }

        private static byte[] SearchMp4CovrBuffer(byte[] data, int len)
        {
            for (int i = 4; i <= len - 24; i++)
            {
                if (data[i] == 'c' && data[i + 1] == 'o' && data[i + 2] == 'v' && data[i + 3] == 'r')
                {
                    for (int j = i + 4; j <= i + 32 && j <= len - 16; j++)
                    {
                        if (data[j] == 'd' && data[j + 1] == 'a' && data[j + 2] == 't' && data[j + 3] == 'a')
                        {
                            int atomSize = (data[j - 4] << 24) | (data[j - 3] << 16) | (data[j - 2] << 8) | data[j - 1];
                            int imgLen = atomSize - 16;
                            int imgStart = j + 12;
                            if (imgLen >= 64 && imgStart + imgLen <= len && IsImageMagic(data, imgStart, imgStart + imgLen))
                            {
                                byte[] img = new byte[imgLen];
                                Buffer.BlockCopy(data, imgStart, img, 0, imgLen);
                                return img;
                            }
                        }
                    }
                }
            }
            return null;
        }

        private static bool IsImageMagic(byte[] d, int o, int end)
        {
            if (o + 4 > end) return false;
            if (d[o] == 0xFF && d[o + 1] == 0xD8 && d[o + 2] == 0xFF) return true; // JPEG
            if (d[o] == 0x89 && d[o + 1] == 0x50 && d[o + 2] == 0x4E && d[o + 3] == 0x47) return true; // PNG
            return false;
        }

        private static int FindImageMagic(byte[] d, int start, int end)
        {
            for (int i = start; i <= end - 4; i++)
            {
                if (IsImageMagic(d, i, end)) return i;
            }
            return -1;
        }

        // ======================= ARTWORKDB + .ITHMB WRITER =======================

        private class UniqueArtGroup
        {
            public string HashKey;
            public uint ImageId;
            public ulong PrimarySongDbId;
            public byte[] SourceImageBytes;
            public List<TrackItem> Tracks = new List<TrackItem>();
            public List<WrittenThumb> WrittenThumbs = new List<WrittenThumb>();
        }

        private class WrittenThumb
        {
            public ArtworkFormatSpec Spec;
            public uint Offset;
            public string FileName; // e.g. ":F1060_1.ithmb"
        }

        private class IthmbFileState : IDisposable
        {
            public ArtworkFormatSpec Spec;
            public string ArtworkDir;
            public int FileIndex = 1;
            public FileStream Stream;
            public uint CurOffset;
            public List<string> CreatedTempPaths = new List<string>();
            public List<string> TargetFinalPaths = new List<string>();

            public IthmbFileState(ArtworkFormatSpec spec, string artworkDir)
            {
                Spec = spec;
                ArtworkDir = artworkDir;
                OpenFile(1);
            }

            private void OpenFile(int idx)
            {
                CloseCurrentStream();
                FileIndex = idx;
                string finalPath = Path.Combine(ArtworkDir, string.Format("F{0}_{1}.ithmb", Spec.FormatId, FileIndex));
                string tmpPath = finalPath + ".weepogs_tmp";
                // Use normal large sequential buffer + single Flush(true) on close (avoid WriteThrough SCSI FUA stalls on iPod HDDs!)
                Stream = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None, 262144);
                CreatedTempPaths.Add(tmpPath);
                TargetFinalPaths.Add(finalPath);
                CurOffset = 0;
            }

            private void CloseCurrentStream()
            {
                if (Stream != null)
                {
                    try { Stream.Flush(true); } catch { }
                    Stream.Dispose();
                    Stream = null;
                }
            }

            public WrittenThumb AppendPixels(byte[] rgb565)
            {
                if (CurOffset + rgb565.Length > ITHUMB_MAX_SIZE)
                {
                    OpenFile(FileIndex + 1);
                }
                uint offset = CurOffset;
                Stream.Write(rgb565, 0, rgb565.Length);
                CurOffset += (uint)rgb565.Length;
                return new WrittenThumb
                {
                    Spec = Spec,
                    Offset = offset,
                    FileName = string.Format(":F{0}_{1}.ithmb", Spec.FormatId, FileIndex)
                };
            }

            public void FlushAndClose()
            {
                CloseCurrentStream();
            }

            public void CommitToFinalPaths()
            {
                CloseCurrentStream();
                for (int i = 0; i < CreatedTempPaths.Count; i++)
                {
                    string tmp = CreatedTempPaths[i];
                    string dst = TargetFinalPaths[i];
                    if (File.Exists(tmp))
                    {
                        if (File.Exists(dst)) File.Delete(dst);
                        File.Move(tmp, dst);
                    }
                }
            }

            public void CleanupTempFiles()
            {
                CloseCurrentStream();
                foreach (string tmp in CreatedTempPaths)
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                }
            }

            public void Dispose()
            {
                CloseCurrentStream();
            }
        }

        /// <summary>
        /// Writes complete, libgpod-compliant ArtworkDB + RGB565LE .ithmb files to iPod_Control\Artwork\
        /// and updates every TrackItem's MhiiLink, ArtworkCount, ArtworkSize, and HasArtworkFlag BEFORE iTunesDB is written!
        /// </summary>
        public static int WriteArtworkDbAndIthmb(IpodDevice device, List<TrackItem> tracks)
        {
            if (device == null || string.IsNullOrEmpty(device.RootPath) || tracks == null) return 0;

            // Ensure every track has a stable non-zero DbId BEFORE ArtworkDB links to it!
            for (int i = 0; i < tracks.Count; i++)
            {
                if (tracks[i].DbId == 0)
                {
                    int tid = tracks[i].Id > 0 ? tracks[i].Id : (52 + i);
                    tracks[i].DbId = 0x000A270000000000UL | (uint)(tid * 2654435761U);
                }
            }

            // Collect tracks that have image bytes and deduplicate identical covers (SHA1 hash)
            Dictionary<string, UniqueArtGroup> groupsByHash = new Dictionary<string, UniqueArtGroup>();
            List<UniqueArtGroup> uniqueGroups = new List<UniqueArtGroup>();

            using (SHA1 sha1 = SHA1.Create())
            {
                foreach (TrackItem t in tracks)
                {
                    if (t.ArtworkData == null || t.ArtworkData.Length < 64)
                    {
                        t.MhiiLink = 0;
                        t.ArtworkCount = 0;
                        t.ArtworkSize = 0;
                        t.HasArtworkFlag = 2; // 2 = no artwork
                        continue;
                    }

                    string hashKey = BitConverter.ToString(sha1.ComputeHash(t.ArtworkData));
                    UniqueArtGroup grp;
                    if (!groupsByHash.TryGetValue(hashKey, out grp))
                    {
                        grp = new UniqueArtGroup
                        {
                            HashKey = hashKey,
                            PrimarySongDbId = t.DbId,
                            SourceImageBytes = t.ArtworkData
                        };
                        groupsByHash[hashKey] = grp;
                        uniqueGroups.Add(grp);
                    }
                    grp.Tracks.Add(t);
                }
            }

            if (uniqueGroups.Count == 0)
            {
                return 0;
            }

            string artworkDir = Path.Combine(device.RootPath, "iPod_Control", "Artwork");
            if (!Directory.Exists(artworkDir)) Directory.CreateDirectory(artworkDir);

            // Backup original ArtworkDB once if not backed up yet (preserve legacy backup if present)
            string artDbPath = Path.Combine(artworkDir, "ArtworkDB");
            string origArtBak = Path.Combine(artworkDir, "ArtworkDB.weepogs_orig");
            string legacyArtBak = Path.Combine(artworkDir, "ArtworkDB.podflow_orig");
            if (File.Exists(artDbPath) && !File.Exists(origArtBak) && !File.Exists(legacyArtBak))
            {
                try { File.Copy(artDbPath, origArtBak, false); } catch { }
            }

            List<ArtworkFormatSpec> formats = GetFormatsForDevice(device);
            bool sparse = DeviceSupportsSparseArtwork(device);

            // 1. Write all .ithmb RGB565LE thumbnail files to durable .weepogs_tmp files FIRST (with Flush(true))
            // so a mid-write USB disconnect NEVER wipes existing .ithmb files or leaves truncated data!
            List<IthmbFileState> writers = new List<IthmbFileState>();
            bool writeSucceeded = false;
            try
            {
                foreach (ArtworkFormatSpec fmt in formats)
                {
                    writers.Add(new IthmbFileState(fmt, artworkDir));
                }

                foreach (UniqueArtGroup grp in uniqueGroups)
                {
                    // Encode ALL formats for this cover in memory first so we NEVER write a partial/broken mhii!
                    List<byte[]> encodedAll = new List<byte[]>(writers.Count);
                    bool allEncoded = true;
                    foreach (IthmbFileState writer in writers)
                    {
                        try
                        {
                            byte[] pixels = EncodeImageToRgb565(grp.SourceImageBytes, writer.Spec.Width, writer.Spec.Height, writer.Spec.BigEndian);
                            if (pixels == null || pixels.Length != writer.Spec.ByteSize) { allEncoded = false; break; }
                            encodedAll.Add(pixels);
                        }
                        catch
                        {
                            allEncoded = false;
                            break;
                        }
                    }

                    if (!allEncoded || encodedAll.Count != writers.Count) continue;

                    for (int wi = 0; wi < writers.Count; wi++)
                    {
                        WrittenThumb wt = writers[wi].AppendPixels(encodedAll[wi]);
                        grp.WrittenThumbs.Add(wt);
                    }
                }

                // Flush all .ithmb temp streams physically to iPod disk
                foreach (IthmbFileState w in writers) w.FlushAndClose();
                writeSucceeded = true;
            }
            finally
            {
                if (!writeSucceeded)
                {
                    foreach (IthmbFileState w in writers) w.CleanupTempFiles();
                }
            }

            // 2. Build ArtworkDB mhii entries & assign track.MhiiLink / ArtworkCount / ArtworkSize / HasArtworkFlag
            uint nextId = 0x64; // libgpod min_id = 100
            uint nowMac = ToMacTime(DateTime.Now);
            List<byte[]> mhiiBuffers = new List<byte[]>();

            foreach (UniqueArtGroup grp in uniqueGroups)
            {
                if (grp.WrittenThumbs.Count != formats.Count)
                {
                    // Clear link on tracks whose cover failed to encode so iTunesDB never holds a dangling pointer
                    foreach (TrackItem t in grp.Tracks)
                    {
                        t.MhiiLink = 0;
                        t.ArtworkCount = 0;
                        t.ArtworkSize = 0;
                        t.HasArtworkFlag = 2;
                    }
                    continue;
                }

                if (sparse)
                {
                    // Classic 6G / 6.5G / 7G & Nano 3G/4G: ONE mhii per unique album cover; all tracks share mhii_link!
                    uint imgId = nextId++;
                    grp.ImageId = imgId;
                    uint origSz = (uint)grp.SourceImageBytes.Length;

                    mhiiBuffers.Add(BuildMhii(imgId, grp.PrimarySongDbId, origSz, nowMac, grp.WrittenThumbs));

                    foreach (TrackItem t in grp.Tracks)
                    {
                        t.MhiiLink = imgId;
                        t.ArtworkCount = 1;
                        t.ArtworkSize = origSz;
                        t.HasArtworkFlag = 1;
                    }
                }
                else
                {
                    // iPod Video 5G / 5.5G: one mhii per track (still sharing the exact same .ithmb pixel offsets!)
                    uint origSz = (uint)grp.SourceImageBytes.Length;
                    foreach (TrackItem t in grp.Tracks)
                    {
                        uint imgId = nextId++;
                        mhiiBuffers.Add(BuildMhii(imgId, t.DbId, origSz, nowMac, grp.WrittenThumbs));
                        t.MhiiLink = imgId;
                        t.ArtworkCount = 1;
                        t.ArtworkSize = origSz;
                        t.HasArtworkFlag = 1;
                    }
                }
            }

            // 3. Assemble mhfd -> mhsd(1: mhli), mhsd(2: mhla), mhsd(3: mhlf)
            byte[] artDbBytes = AssembleArtworkDbBytes(mhiiBuffers, formats, nextId);

            // Durable write of ArtworkDB.tmp with single Flush(true) BEFORE committing .ithmb & ArtworkDB
            string tmpPath = artDbPath + ".weepogs_tmp";
            using (FileStream fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None, 262144))
            {
                fs.Write(artDbBytes, 0, artDbBytes.Length);
                fs.Flush(true);
            }

            // Commit new .ithmb files atomically, then remove only obsolete higher-numbered chunks
            HashSet<string> activeIthmbPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (IthmbFileState w in writers)
            {
                w.CommitToFinalPaths();
                foreach (string fp in w.TargetFinalPaths) activeIthmbPaths.Add(fp);
            }
            foreach (ArtworkFormatSpec fmt in formats)
            {
                try
                {
                    string[] existing = Directory.GetFiles(artworkDir, string.Format("F{0}_*.ithmb", fmt.FormatId));
                    foreach (string f in existing)
                    {
                        if (!activeIthmbPaths.Contains(f)) { try { File.Delete(f); } catch { } }
                    }
                }
                catch { }
            }

            if (File.Exists(artDbPath)) File.Delete(artDbPath);
            File.Move(tmpPath, artDbPath);

            return uniqueGroups.Count;
        }

        private static byte[] BuildMhodType3FileName(string ithmbFileName)
        {
            byte[] strBytes = Encoding.Unicode.GetBytes(ithmbFileName);
            int baseLen = 36; // sizeof(ArtworkDB_MhodHeaderString)
            int padding = (4 - ((baseLen + strBytes.Length) % 4)) % 4;
            uint totalLen = (uint)(baseLen + strBytes.Length + padding);

            byte[] buf = new byte[totalLen];
            using (MemoryStream ms = new MemoryStream(buf))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhod")); // 0x00
                w.Write((uint)24);                         // 0x04 header_len = sizeof(ArtworkDB_MhodHeader)
                w.Write(totalLen);                         // 0x08 total_len
                w.Write((ushort)3);                        // 0x0C type = 3 (FILE_NAME)
                w.Write((byte)0);                          // 0x0E unknown13
                w.Write((byte)padding);                    // 0x0F padding_len
                w.Write((uint)0);                          // 0x10 unknown1
                w.Write((uint)0);                          // 0x14 unknown2
                w.Write((uint)strBytes.Length);            // 0x18 string_len (bytes)
                w.Write((byte)2);                          // 0x1C encoding = 2 (UTF-16LE)
                w.Write((byte)0);                          // 0x1D unknown5
                w.Write((ushort)0);                        // 0x1E unknown6
                w.Write((uint)0);                          // 0x20 unknown4
                w.Write(strBytes);                         // 0x24 string bytes
            }
            return buf;
        }

        private static byte[] BuildMhodType2WithMhni(WrittenThumb wt)
        {
            byte[] mhod3 = BuildMhodType3FileName(wt.FileName);
            uint mhniHeaderLen = 0x4C; // 76 bytes
            uint mhniTotalLen = mhniHeaderLen + (uint)mhod3.Length;

            byte[] mhni = new byte[mhniTotalLen];
            using (MemoryStream ms = new MemoryStream(mhni))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhni")); // 0x00
                w.Write(mhniHeaderLen);                    // 0x04
                w.Write(mhniTotalLen);                     // 0x08
                w.Write((uint)1);                          // 0x0C num_children = 1
                w.Write(wt.Spec.FormatId);                 // 0x10 format_id
                w.Write(wt.Offset);                        // 0x14 ithmb_offset
                w.Write((uint)wt.Spec.ByteSize);           // 0x18 image_size
                w.Write((short)0);                         // 0x1C vertical_padding
                w.Write((short)0);                         // 0x1E horizontal_padding
                w.Write((short)wt.Spec.Height);            // 0x20 image_height
                w.Write((short)wt.Spec.Width);             // 0x22 image_width
                ms.Seek(mhniHeaderLen, SeekOrigin.Begin);
                w.Write(mhod3);
            }

            uint mhodHeaderLen = 24;
            uint mhodTotalLen = mhodHeaderLen + mhniTotalLen;
            byte[] mhod2 = new byte[mhodTotalLen];
            using (MemoryStream ms = new MemoryStream(mhod2))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhod")); // 0x00
                w.Write(mhodHeaderLen);                    // 0x04
                w.Write(mhodTotalLen);                     // 0x08
                w.Write((ushort)2);                        // 0x0C type = 2 (THUMBNAIL container)
                w.Write((ushort)0);                        // 0x0E
                w.Write((uint)0);                          // 0x10
                w.Write((uint)0);                          // 0x14
                w.Write(mhni);                             // 0x18
            }
            return mhod2;
        }

        private static byte[] BuildMhii(uint imageId, ulong songDbId, uint origImgSize, uint nowMac, List<WrittenThumb> thumbs)
        {
            List<byte[]> children = new List<byte[]>(thumbs.Count);
            uint childLen = 0;
            foreach (WrittenThumb wt in thumbs)
            {
                byte[] m2 = BuildMhodType2WithMhni(wt);
                children.Add(m2);
                childLen += (uint)m2.Length;
            }

            uint headerLen = 0x98; // 152 bytes (exact libgpod get_padded_header_size("mhii"))
            uint totalLen = headerLen + childLen;
            byte[] buf = new byte[totalLen];
            using (MemoryStream ms = new MemoryStream(buf))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhii")); // 0x00
                w.Write(headerLen);                        // 0x04
                w.Write(totalLen);                         // 0x08
                w.Write((uint)children.Count);             // 0x0C num_children
                w.Write(imageId);                          // 0x10 image_id
                w.Write(songDbId);                         // 0x14 song_id (mhit::dbid)
                w.Write((uint)0);                          // 0x1C unknown4
                w.Write((uint)0);                          // 0x20 rating
                w.Write((uint)0);                          // 0x24 unknown6
                w.Write(nowMac);                           // 0x28 orig_date
                w.Write(nowMac);                           // 0x2C digitized_date
                w.Write(origImgSize);                      // 0x30 orig_img_size
                ms.Seek(headerLen, SeekOrigin.Begin);
                foreach (byte[] c in children) w.Write(c);
            }
            return buf;
        }

        private static byte[] WrapArtworkMhsd(ushort index, byte[] payload)
        {
            uint headerLen = 0x60; // 96 bytes
            uint totalLen = headerLen + (uint)payload.Length;
            byte[] buf = new byte[totalLen];
            using (MemoryStream ms = new MemoryStream(buf))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhsd"));
                w.Write(headerLen);
                w.Write(totalLen);
                w.Write(index); // 16-bit index in ArtworkDB!
                w.Write((ushort)0);
                ms.Seek(headerLen, SeekOrigin.Begin);
                w.Write(payload);
            }
            return buf;
        }

        private static byte[] AssembleArtworkDbBytes(List<byte[]> mhiiBuffers, List<ArtworkFormatSpec> formats, uint nextId)
        {
            // mhsd 1: mhli (0x5C = 92 bytes header)
            uint mhiiTotal = 0;
            foreach (byte[] b in mhiiBuffers) mhiiTotal += (uint)b.Length;
            byte[] mhli = new byte[0x5C + mhiiTotal];
            using (MemoryStream ms = new MemoryStream(mhli))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhli"));
                w.Write((uint)0x5C);
                w.Write((uint)mhiiBuffers.Count);
                ms.Seek(0x5C, SeekOrigin.Begin);
                foreach (byte[] b in mhiiBuffers) w.Write(b);
            }
            byte[] mhsd1 = WrapArtworkMhsd(1, mhli);

            // mhsd 2: empty mhla (0x5C = 92 bytes)
            byte[] mhla = new byte[0x5C];
            using (MemoryStream ms = new MemoryStream(mhla))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhla"));
                w.Write((uint)0x5C);
                w.Write((uint)0);
            }
            byte[] mhsd2 = WrapArtworkMhsd(2, mhla);

            // mhsd 3: mhlf (0x5C = 92 bytes) + mhif (0x7C = 124 bytes each)
            uint mhifLen = 0x7C;
            byte[] mhlf = new byte[0x5C + (uint)formats.Count * mhifLen];
            using (MemoryStream ms = new MemoryStream(mhlf))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhlf"));
                w.Write((uint)0x5C);
                w.Write((uint)formats.Count);
                long pos = 0x5C;
                foreach (ArtworkFormatSpec fmt in formats)
                {
                    ms.Seek(pos, SeekOrigin.Begin);
                    w.Write(Encoding.ASCII.GetBytes("mhif"));
                    w.Write(mhifLen);
                    w.Write(mhifLen);
                    w.Write((uint)0);
                    w.Write(fmt.FormatId);
                    w.Write((uint)fmt.ByteSize);
                    pos += mhifLen;
                }
            }
            byte[] mhsd3 = WrapArtworkMhsd(3, mhlf);

            // mhfd root header (0x84 = 132 bytes)
            uint mhfdHeaderLen = 0x84;
            uint mhfdTotalLen = mhfdHeaderLen + (uint)mhsd1.Length + (uint)mhsd2.Length + (uint)mhsd3.Length;
            byte[] full = new byte[mhfdTotalLen];
            using (MemoryStream ms = new MemoryStream(full))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("mhfd")); // 0x00
                w.Write(mhfdHeaderLen);                    // 0x04
                w.Write(mhfdTotalLen);                     // 0x08
                w.Write((uint)0);                          // 0x0C unknown1
                w.Write((uint)2);                          // 0x10 unknown2 = 2 (CRITICAL for iTunes 7+/Classic!)
                w.Write((uint)3);                          // 0x14 num_children = 3
                w.Write((uint)0);                          // 0x18 unknown3
                w.Write(nextId);                           // 0x1C next_id
                ms.Seek(0x30, SeekOrigin.Begin);
                w.Write((byte)2);                          // 0x30 unknown_flag1 = 2 (libgpod write_mhfd)
                ms.Seek(mhfdHeaderLen, SeekOrigin.Begin);
                w.Write(mhsd1);
                w.Write(mhsd2);
                w.Write(mhsd3);
            }

            return full;
        }

        private static uint ToMacTime(DateTime dt)
        {
            TimeSpan ts = dt.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            return (uint)Math.Max(0, (long)ts.TotalSeconds + MAC_EPOCH_OFFSET);
        }
    }
}
