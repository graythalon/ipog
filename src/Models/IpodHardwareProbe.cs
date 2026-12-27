using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using Weepogs.Database;

namespace Weepogs.Models
{
    public class IpodHardwareInfo
    {
        public string FirewireGuid { get; set; }
        public string GuidSource { get; set; }
        public string UsbPid { get; set; }
        public string SerialNumber { get; set; }
        public string ModelNumStr { get; set; }
        public string ProductType { get; set; }
        public int MusicDirsCount { get; set; }
        public bool RequiresHash58 { get; set; }
        public bool Hash58Verified { get; set; }
    }

    /// <summary>
    /// Detects iPod hardware metadata and 16-hex-character FireWire GUID directly from
    /// Windows storage descriptors, Registry USB/MountedDevices, SysInfoExtended, and SysInfo
    /// with ZERO dependency on Apple iTunes. Also supports real Win32 safe eject.
    /// </summary>
    public static class IpodHardwareProbe
    {
        private const uint GENERIC_READ = 0x80000000;
        private const uint GENERIC_WRITE = 0x40000000;
        private const uint FILE_SHARE_READ = 0x00000001;
        private const uint FILE_SHARE_WRITE = 0x00000002;
        private const uint OPEN_EXISTING = 3;

        private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;
        private const uint IOCTL_STORAGE_EJECT_MEDIA = 0x002D4808;
        private const uint FSCTL_LOCK_VOLUME = 0x00090018;
        private const uint FSCTL_DISMOUNT_VOLUME = 0x00090020;
        private const uint IOCTL_STORAGE_MEDIA_REMOVAL = 0x002D4804;

        [StructLayout(LayoutKind.Sequential)]
        private struct STORAGE_PROPERTY_QUERY
        {
            public uint PropertyId;
            public uint QueryType;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 1)]
            public byte[] AdditionalParameters;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PREVENT_MEDIA_REMOVAL
        {
            [MarshalAs(UnmanagedType.U1)]
            public bool PreventMediaRemoval;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern SafeFileHandle CreateFile(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FlushFileBuffers(SafeFileHandle hFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(
            SafeFileHandle hDevice,
            uint dwIoControlCode,
            IntPtr lpInBuffer,
            uint nInBufferSize,
            IntPtr lpOutBuffer,
            uint nOutBufferSize,
            out uint lpBytesReturned,
            IntPtr lpOverlapped);

        public static IpodHardwareInfo Probe(string ipodRoot)
        {
            IpodHardwareInfo info = new IpodHardwareInfo { MusicDirsCount = 50 };
            if (string.IsNullOrEmpty(ipodRoot) || !Directory.Exists(ipodRoot)) return info;

            List<string> candidateGuids = new List<string>();
            Dictionary<string, string> candidateSource = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // 1. SysInfoExtended (XML plist created by iTunes / libgpod / SCSI inquiry)
            string sysInfoExtPath = Path.Combine(ipodRoot, "iPod_Control", "Device", "SysInfoExtended");
            if (File.Exists(sysInfoExtPath))
            {
                ParseSysInfoExtended(sysInfoExtPath, info, candidateGuids, candidateSource);
            }

            // 2. SysInfo (plain key: value text)
            string sysInfoPath = Path.Combine(ipodRoot, "iPod_Control", "Device", "SysInfo");
            if (File.Exists(sysInfoPath))
            {
                ParseSysInfo(sysInfoPath, info, candidateGuids, candidateSource);
            }

            // 3. Drive-level Windows Hardware Probing (requires NO iTunes and NO admin privileges!)
            string driveLetter = ExtractDriveLetter(ipodRoot);
            if (!string.IsNullOrEmpty(driveLetter))
            {
                // 3a. Registry HKLM\SYSTEM\MountedDevices\DosDevices\X: (maps exact drive letter -> USBSTOR serial!)
                ProbeMountedDevicesRegistry(driveLetter, info, candidateGuids, candidateSource);

                // 3b. Native Win32 IOCTL_STORAGE_QUERY_PROPERTY (reads USB device serial directly from driver)
                ProbeStorageDeviceProperty(driveLetter, info, candidateGuids, candidateSource);

                // 3c. Registry HKLM\SYSTEM\CurrentControlSet\Enum\USB\VID_05AC* (only when iPod_Control exists on this drive!)
                if (Directory.Exists(Path.Combine(ipodRoot, "iPod_Control")))
                {
                    ProbeAppleUsbRegistry(info, candidateGuids, candidateSource);
                }
            }

            // 4. Count existing Fxx folders to help identify Classic (50 folders) vs older models (20)
            string musicDir = Path.Combine(ipodRoot, "iPod_Control", "Music");
            if (Directory.Exists(musicDir))
            {
                try
                {
                    int fCount = Directory.GetDirectories(musicDir, "F??").Length;
                    if (fCount >= 20) info.MusicDirsCount = fCount;
                }
                catch { }
            }

            // 5. Check existing iTunesDB / backups to verify Hash58 cryptographically & detect if Hash58 is required!
            byte[] existingDbBytes = ReadBestExistingDbForVerification(ipodRoot);
            bool existingHasHash58 = existingDbBytes != null && ItunesDbHash58.HasNonZeroHash58(existingDbBytes);

            // Try to cryptographically verify each candidate GUID against existing iTunesDB/backup
            if (existingHasHash58 && candidateGuids.Count > 0)
            {
                foreach (string cand in candidateGuids)
                {
                    if (ItunesDbHash58.VerifyHash58(existingDbBytes, cand))
                    {
                        info.FirewireGuid = cand;
                        info.GuidSource = candidateSource.ContainsKey(cand) ? candidateSource[cand] + " (Verified)" : "Verified";
                        info.Hash58Verified = true;
                        break;
                    }
                }
            }

            // If no cryptographic verification possible yet (e.g. fresh DB), pick highest-priority candidate
            if (string.IsNullOrEmpty(info.FirewireGuid) && candidateGuids.Count > 0)
            {
                info.FirewireGuid = candidateGuids[0];
                info.GuidSource = candidateSource.ContainsKey(info.FirewireGuid) ? candidateSource[info.FirewireGuid] : "Auto";
            }

            // Determine whether this model requires Hash58
            info.RequiresHash58 = DetermineRequiresHash58(info, existingHasHash58);

            return info;
        }

        private static bool DetermineRequiresHash58(IpodHardwareInfo info, bool existingHasHash58)
        {
            if (existingHasHash58) return true;

            // Apple USB PIDs that require Hash58:
            // 1261 = iPod Classic 6G / 6.5G / 7G (80/120/160GB)
            // 1262 = iPod Nano 3G (Fat Nano)
            // 1263 = iPod Nano 4G
            if (!string.IsNullOrEmpty(info.UsbPid))
            {
                string pid = info.UsbPid.ToUpperInvariant();
                if (pid == "1261" || pid == "1262" || pid == "1263") return true;
                if (pid == "1209" || pid == "120A" || pid == "1204" || pid == "1205") return false; // 5G/5.5G/Mini/Nano 1G-2G
            }

            string model = (info.ModelNumStr ?? "").ToUpperInvariant();
            if (model.Contains("B029") || model.Contains("B147") || model.Contains("B145") || model.Contains("B150") ||
                model.Contains("B562") || model.Contains("B565") || model.Contains("C293") || model.Contains("C297") ||
                model.Contains("A978") || model.Contains("B261") || model.Contains("B598") || model.Contains("B754"))
            {
                return true;
            }

            // Last 3 characters of serial number (from libgpod itdb_device.c)
            string sn = (info.SerialNumber ?? "").ToUpperInvariant();
            if (sn.Length >= 3)
            {
                string tail = sn.Substring(sn.Length - 3);
                if (tail == "9ZS" || tail == "9ZU" || tail == "2C5" || tail == "2C7" ||
                    tail == "Y5N" || tail == "YMV" || tail == "YMU" || tail == "YMX")
                {
                    return true;
                }
            }

            // If we have a 50-folder iPod with a FireWire GUID starting with 000A2700, sign with Hash58!
            // Note: Signing with Hash58 is 100% HARMLESS on older 5G/5.5G iPods (they simply ignore bytes 0x30/0x58),
            // whereas OMITTING Hash58 breaks 6G/6.5G/7G completely!
            if (!string.IsNullOrEmpty(info.FirewireGuid))
            {
                return true;
            }

            return info.MusicDirsCount >= 40;
        }

        private static void AddCandidate(string raw, string source, List<string> list, Dictionary<string, string> sources)
        {
            string norm = ItunesDbHash58.NormalizeFirewireGuid(raw);
            if (norm == null) return;
            // Ignore obvious dummy/all-zero strings
            if (norm == "0000000000000000") return;
            if (!sources.ContainsKey(norm))
            {
                // Prioritize Apple OUI FireWire GUIDs (000A2700...)
                if (norm.StartsWith("000A27"))
                    list.Insert(0, norm);
                else
                    list.Add(norm);
                sources[norm] = source;
            }
        }

        private static void ParseSysInfoExtended(string path, IpodHardwareInfo info, List<string> guids, Dictionary<string, string> sources)
        {
            try
            {
                string xml = File.ReadAllText(path);
                string fw = ExtractPlistString(xml, "FireWireGUID");
                if (!string.IsNullOrEmpty(fw)) AddCandidate(fw, "SysInfoExtended", guids, sources);

                string sn = ExtractPlistString(xml, "SerialNumber");
                if (!string.IsNullOrEmpty(sn)) info.SerialNumber = sn;

                string pt = ExtractPlistString(xml, "ProductType");
                if (!string.IsNullOrEmpty(pt)) info.ProductType = pt;
            }
            catch { }
        }

        private static string ExtractPlistString(string xml, string keyName)
        {
            try
            {
                string pattern = string.Format("<key>\\s*{0}\\s*</key>\\s*<string>([^<]+)</string>", Regex.Escape(keyName));
                Match m = Regex.Match(xml, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
                if (m.Success) return m.Groups[1].Value.Trim();
            }
            catch { }
            return null;
        }

        private static void ParseSysInfo(string path, IpodHardwareInfo info, List<string> guids, Dictionary<string, string> sources)
        {
            try
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    int colon = line.IndexOf(':');
                    if (colon <= 0) continue;
                    string key = line.Substring(0, colon).Trim();
                    string val = line.Substring(colon + 1).Trim();
                    if (key.Equals("FirewireGuid", StringComparison.OrdinalIgnoreCase))
                        AddCandidate(val, "SysInfo", guids, sources);
                    else if (key.Equals("ModelNumStr", StringComparison.OrdinalIgnoreCase))
                        info.ModelNumStr = val;
                    else if (key.Equals("pszSerialNumber", StringComparison.OrdinalIgnoreCase))
                        info.SerialNumber = val;
                }
            }
            catch { }
        }

        private static void ProbeMountedDevicesRegistry(string driveLetter, IpodHardwareInfo info, List<string> guids, Dictionary<string, string> sources)
        {
            try
            {
                using (RegistryKey rk = Registry.LocalMachine.OpenSubKey(@"SYSTEM\MountedDevices", false))
                {
                    if (rk == null) return;
                    byte[] raw = rk.GetValue(@"\DosDevices\" + driveLetter + ":") as byte[];
                    if (raw == null || raw.Length < 16) return;

                    string decoded = Encoding.Unicode.GetString(raw);
                    // Matches Apple iPod USBSTOR instance IDs like:
                    // ...USBSTOR#Disk&Ven_Apple&Prod_iPod&Rev_1.62#000A2700213A4B5C&0#...
                    Match m = Regex.Match(decoded, @"#([0-9A-Fa-f]{16})(?:&|#|$)");
                    if (m.Success)
                    {
                        AddCandidate(m.Groups[1].Value, "USB MountedDevice", guids, sources);
                    }
                    Match pidMatch = Regex.Match(decoded, @"PID_([0-9A-Fa-f]{4})", RegexOptions.IgnoreCase);
                    if (pidMatch.Success)
                    {
                        info.UsbPid = pidMatch.Groups[1].Value.ToUpperInvariant();
                    }
                }
            }
            catch { }
        }

        private static void ProbeStorageDeviceProperty(string driveLetter, IpodHardwareInfo info, List<string> guids, Dictionary<string, string> sources)
        {
            try
            {
                string volPath = @"\\.\" + driveLetter + ":";
                // dwDesiredAccess = 0 works without Administrator rights for STORAGE_PROPERTY_QUERY!
                using (SafeFileHandle handle = CreateFile(volPath, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero))
                {
                    if (handle.IsInvalid) return;

                    STORAGE_PROPERTY_QUERY query = new STORAGE_PROPERTY_QUERY
                    {
                        PropertyId = 0, // StorageDeviceProperty
                        QueryType = 0,  // PropertyStandardQuery
                        AdditionalParameters = new byte[1]
                    };

                    int inSize = Marshal.SizeOf(query);
                    IntPtr inPtr = Marshal.AllocHGlobal(inSize);
                    int outSize = 1024;
                    IntPtr outPtr = Marshal.AllocHGlobal(outSize);

                    try
                    {
                        Marshal.StructureToPtr(query, inPtr, false);
                        uint returned;
                        if (DeviceIoControl(handle, IOCTL_STORAGE_QUERY_PROPERTY, inPtr, (uint)inSize, outPtr, (uint)outSize, out returned, IntPtr.Zero) && returned >= 36)
                        {
                            byte[] buf = new byte[returned];
                            Marshal.Copy(outPtr, buf, 0, (int)returned);

                            int serialOffset = BitConverter.ToInt32(buf, 24);
                            if (serialOffset > 0 && serialOffset < buf.Length)
                            {
                                string serial = ReadNullTerminatedAscii(buf, serialOffset);
                                if (!string.IsNullOrEmpty(serial))
                                {
                                    AddCandidate(serial, "USB Hardware Descriptor", guids, sources);
                                }
                            }
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(inPtr);
                        Marshal.FreeHGlobal(outPtr);
                    }
                }
            }
            catch { }
        }

        private static void ProbeAppleUsbRegistry(IpodHardwareInfo info, List<string> guids, Dictionary<string, string> sources)
        {
            try
            {
                // Inspect HKLM\SYSTEM\CurrentControlSet\Enum\USB\VID_05AC* (Apple Inc.)
                using (RegistryKey usbRoot = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB", false))
                {
                    if (usbRoot == null) return;
                    foreach (string subName in usbRoot.GetSubKeyNames())
                    {
                        if (!subName.StartsWith("VID_05AC&PID_", StringComparison.OrdinalIgnoreCase)) continue;
                        string pid = subName.Length >= 17 ? subName.Substring(13, 4).ToUpperInvariant() : "";
                        // iPod Click Wheel PIDs: 1209 (5G/5.5G), 1261 (Classic 6G/6.5G/7G), 1262 (Nano 3G), 1263 (Nano 4G), 1265 (Nano 5G)
                        bool isClassicOrNano = (pid == "1261" || pid == "1209" || pid == "1262" || pid == "1263" || pid == "1265" || pid == "120A");
                        if (!isClassicOrNano) continue;

                        using (RegistryKey pidKey = usbRoot.OpenSubKey(subName, false))
                        {
                            if (pidKey == null) continue;
                            foreach (string instId in pidKey.GetSubKeyNames())
                            {
                                // Check if this USB instance is an Apple iPod FireWire GUID (16 hex chars)
                                string norm = ItunesDbHash58.NormalizeFirewireGuid(instId);
                                if (norm != null)
                                {
                                    if (string.IsNullOrEmpty(info.UsbPid)) info.UsbPid = pid;
                                    AddCandidate(norm, "Apple USB VID_05AC&PID_" + pid, guids, sources);
                                }
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private static byte[] ReadBestExistingDbForVerification(string ipodRoot)
        {
            string itunesDir = Path.Combine(ipodRoot, "iPod_Control", "iTunes");
            string[] candidates = new string[]
            {
                Path.Combine(itunesDir, "iTunesDB"),
                Path.Combine(itunesDir, "iTunesDB.weepogs_orig"),
                Path.Combine(itunesDir, "iTunesDB.podflow_orig"),
                Path.Combine(itunesDir, "iTunesDB.bak")
            };

            foreach (string p in candidates)
            {
                if (!File.Exists(p)) continue;
                try
                {
                    byte[] data = File.ReadAllBytes(p);
                    if (ItunesDbHash58.HasNonZeroHash58(data)) return data;
                }
                catch { }
            }
            return null;
        }

        private static string ReadNullTerminatedAscii(byte[] buf, int offset)
        {
            int end = offset;
            while (end < buf.Length && buf[end] != 0) end++;
            return Encoding.ASCII.GetString(buf, offset, end - offset).Trim();
        }

        public static string ExtractDriveLetter(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length < 2 || path[1] != ':') return null;
            char c = char.ToUpperInvariant(path[0]);
            if (c >= 'A' && c <= 'Z') return c.ToString();
            return null;
        }

        /// <summary>
        /// Safely locks, dismounts, and ejects the iPod USB drive on Windows.
        /// </summary>
        public static bool SafeEjectDrive(string rootPath, out string message)
        {
            string driveLetter = ExtractDriveLetter(rootPath);
            if (string.IsNullOrEmpty(driveLetter))
            {
                message = "Not a removable drive letter.";
                return false;
            }

            string volPath = @"\\.\" + driveLetter + ":";
            try
            {
                using (SafeFileHandle handle = CreateFile(volPath, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero))
                {
                    if (handle.IsInvalid)
                    {
                        message = "Drive is in use by another app. Close Windows Explorer windows showing the iPod and retry.";
                        return false;
                    }

                    // Flush all OS write buffers to the iPod's physical storage FIRST
                    FlushFileBuffers(handle);

                    // Retry FSCTL_LOCK_VOLUME cleanly - NEVER force-dismount an unlocked dirty volume!
                    uint returned;
                    bool locked = false;
                    for (int attempt = 0; attempt < 5; attempt++)
                    {
                        if (DeviceIoControl(handle, FSCTL_LOCK_VOLUME, IntPtr.Zero, 0, IntPtr.Zero, 0, out returned, IntPtr.Zero))
                        {
                            locked = true;
                            break;
                        }
                        System.Threading.Thread.Sleep(250);
                    }

                    if (!locked)
                    {
                        message = string.Format("Drive {0}: is busy (another program or Explorer is reading it). Close open folders and retry eject.", driveLetter);
                        return false;
                    }

                    DeviceIoControl(handle, FSCTL_DISMOUNT_VOLUME, IntPtr.Zero, 0, IntPtr.Zero, 0, out returned, IntPtr.Zero);

                    PREVENT_MEDIA_REMOVAL pmr = new PREVENT_MEDIA_REMOVAL { PreventMediaRemoval = false };
                    IntPtr pmrPtr = Marshal.AllocHGlobal(Marshal.SizeOf(pmr));
                    try
                    {
                        Marshal.StructureToPtr(pmr, pmrPtr, false);
                        DeviceIoControl(handle, IOCTL_STORAGE_MEDIA_REMOVAL, pmrPtr, (uint)Marshal.SizeOf(pmr), IntPtr.Zero, 0, out returned, IntPtr.Zero);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(pmrPtr);
                    }

                    bool ejected = DeviceIoControl(handle, IOCTL_STORAGE_EJECT_MEDIA, IntPtr.Zero, 0, IntPtr.Zero, 0, out returned, IntPtr.Zero);
                    message = ejected ? string.Format("Drive {0}: safely ejected.", driveLetter) : string.Format("Drive {0}: locked, flushed & dismounted.", driveLetter);
                    return true;
                }
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return false;
            }
        }
    }
}
