using System;
using System.IO;
using System.Collections.Generic;

namespace PodFlow.Models
{
    public class IpodDevice
    {
        public string RootPath { get; set; }
        public string VolumeLabel { get; set; }
        public string ModelName { get; set; }
        public string ModelNumStr { get; set; }
        public string SerialNumber { get; set; }
        public string FileSystem { get; set; }
        public string FirewireGuid { get; set; }
        public string GuidSource { get; set; }
        public string UsbPid { get; set; }
        public int MusicDirsCount { get; set; }
        public bool IsInitialized { get; set; }
        public bool SupportsVideo { get; set; }
        public bool RequiresHash58 { get; set; }
        public bool Hash58Verified { get; set; }

        public long TotalBytes { get; set; }
        public long FreeBytes { get; set; }
        public long UsedBytes { get; set; }

        public double UsedPercentage
        {
            get
            {
                if (TotalBytes <= 0) return 0;
                return Math.Min(100.0, Math.Max(0.0, ((double)UsedBytes / TotalBytes) * 100.0));
            }
        }

        public string StorageSummary
        {
            get
            {
                if (TotalBytes <= 0) return "0 GB / 0 GB";
                double usedGb = (double)UsedBytes / (1024.0 * 1024.0 * 1024.0);
                double totalGb = (double)TotalBytes / (1024.0 * 1024.0 * 1024.0);
                if (usedGb < 0.1 && UsedBytes > 0)
                {
                    double usedMb = (double)UsedBytes / (1024.0 * 1024.0);
                    return string.Format("{0:0.1} MB / {1:0.0} GB", usedMb, totalGb);
                }
                return string.Format("{0:0.1} / {1:0.0} GB", usedGb, totalGb);
            }
        }

        public string FreeSummary
        {
            get
            {
                if (TotalBytes <= 0) return "--";
                double freeGb = (double)FreeBytes / (1024.0 * 1024.0 * 1024.0);
                return string.Format("{0:0.1} GB free", freeGb);
            }
        }

        public string ShortDriveTag
        {
            get
            {
                string dl = IpodHardwareProbe.ExtractDriveLetter(RootPath);
                if (!string.IsNullOrEmpty(dl)) return dl + ":";
                try { return Path.GetFileName(RootPath.TrimEnd('\\', '/')); } catch { return ""; }
            }
        }

        public override string ToString()
        {
            string name = !string.IsNullOrWhiteSpace(VolumeLabel) ? VolumeLabel : ModelName;
            if (string.IsNullOrWhiteSpace(name)) name = "iPod";
            string drive = ShortDriveTag;
            return !string.IsNullOrEmpty(drive) ? string.Format("{0} ({1})", name, drive) : name;
        }

        public void RefreshSpace()
        {
            try
            {
                string driveLetter = Path.GetPathRoot(RootPath);
                if (!string.IsNullOrEmpty(driveLetter))
                {
                    DriveInfo dInfo = new DriveInfo(driveLetter);
                    if (dInfo.IsReady)
                    {
                        TotalBytes = dInfo.TotalSize;
                        FreeBytes = dInfo.AvailableFreeSpace;
                        UsedBytes = TotalBytes - FreeBytes;
                        FileSystem = dInfo.DriveFormat;
                        if (string.IsNullOrEmpty(VolumeLabel)) VolumeLabel = dInfo.VolumeLabel;
                    }
                }
            }
            catch { }
        }

        public static List<IpodDevice> DetectConnectedDevices()
        {
            List<IpodDevice> devices = new List<IpodDevice>();

            try
            {
                DriveInfo[] allDrives = DriveInfo.GetDrives();
                foreach (DriveInfo drive in allDrives)
                {
                    try
                    {
                        if (!drive.IsReady) continue;
                        string root = drive.RootDirectory.FullName;
                        if (root.StartsWith("C:", StringComparison.OrdinalIgnoreCase)) continue;

                        string ipodControl = Path.Combine(root, "iPod_Control");
                        if (Directory.Exists(ipodControl))
                        {
                            IpodDevice dev = InspectDirectory(root, drive.VolumeLabel, false);
                            if (dev != null) devices.Add(dev);
                        }
                        else if (drive.DriveType == DriveType.Removable)
                        {
                            IpodDevice removable = InspectDirectory(root, drive.VolumeLabel, true);
                            if (removable != null) devices.Add(removable);
                        }
                    }
                    catch { }
                }
            }
            catch { }

            // Put initialized iPods (iPod_Control present) ahead of generic removable USB drives
            devices.Sort((a, b) => b.IsInitialized.CompareTo(a.IsInitialized));
            return devices;
        }

        public static IpodDevice InspectDirectory(string rootPath, string volumeLabel = null, bool allowUninitialized = false)
        {
            if (string.IsNullOrEmpty(rootPath) || !Directory.Exists(rootPath)) return null;

            string ipodControl = Path.Combine(rootPath, "iPod_Control");
            bool hasIpodControl = Directory.Exists(ipodControl);
            if (!hasIpodControl && !allowUninitialized) return null;

            IpodHardwareInfo hw = IpodHardwareProbe.Probe(rootPath);

            IpodDevice dev = new IpodDevice
            {
                RootPath = rootPath,
                VolumeLabel = volumeLabel ?? "",
                IsInitialized = hasIpodControl,
                FileSystem = "FAT32",
                ModelName = "iPod",
                ModelNumStr = hw.ModelNumStr ?? "",
                SerialNumber = hw.SerialNumber ?? "",
                FirewireGuid = hw.FirewireGuid ?? "",
                GuidSource = hw.GuidSource ?? "",
                UsbPid = hw.UsbPid ?? "",
                MusicDirsCount = hw.MusicDirsCount > 0 ? hw.MusicDirsCount : 50,
                RequiresHash58 = hw.RequiresHash58,
                Hash58Verified = hw.Hash58Verified,
                SupportsVideo = true
            };

            dev.RefreshSpace();
            IdentifyModel(dev);
            return dev;
        }

        public static void EnsureInitialized(string rootPath, int musicDirs = 50)
        {
            string ipodControl = Path.Combine(rootPath, "iPod_Control");
            Directory.CreateDirectory(Path.Combine(ipodControl, "Device"));
            Directory.CreateDirectory(Path.Combine(ipodControl, "iTunes"));
            Directory.CreateDirectory(Path.Combine(ipodControl, "Artwork"));
            string musicDir = Path.Combine(ipodControl, "Music");
            Directory.CreateDirectory(musicDir);
            int count = Math.Max(20, Math.Min(50, musicDirs));
            for (int i = 0; i < count; i++)
            {
                Directory.CreateDirectory(Path.Combine(musicDir, string.Format("F{0:D2}", i)));
            }
        }

        private static void IdentifyModel(IpodDevice dev)
        {
            string num = (dev.ModelNumStr ?? "").ToUpperInvariant();
            string sn = (dev.SerialNumber ?? "").ToUpperInvariant();
            string tail = sn.Length >= 3 ? sn.Substring(sn.Length - 3) : "";
            string pid = (dev.UsbPid ?? "").ToUpperInvariant();

            if (num.Contains("C293") || num.Contains("C297") || tail == "9ZS" || tail == "9ZU")
            {
                dev.ModelName = "iPod Classic 7G";
                dev.SupportsVideo = true;
                dev.RequiresHash58 = true;
            }
            else if (num.Contains("B562") || num.Contains("B565") || tail == "2C5" || tail == "2C7")
            {
                dev.ModelName = "iPod Classic 6.5G";
                dev.SupportsVideo = true;
                dev.RequiresHash58 = true;
            }
            else if (num.Contains("B029") || num.Contains("B147") || num.Contains("B145") || num.Contains("B150") ||
                     tail == "Y5N" || tail == "YMV" || tail == "YMU" || tail == "YMX" || pid == "1261")
            {
                dev.ModelName = "iPod Classic";
                dev.SupportsVideo = true;
                dev.RequiresHash58 = true;
            }
            else if (num.Contains("A444") || num.Contains("A446") || num.Contains("A448") || num.Contains("A450") ||
                     num.Contains("A002") || num.Contains("A146") || num.Contains("A003") || num.Contains("A147") || pid == "1209")
            {
                dev.ModelName = "iPod Video 5G";
                dev.SupportsVideo = true;
            }
            else if (num.Contains("A978") || num.Contains("B261") || pid == "1262")
            {
                dev.ModelName = "iPod Nano 3G";
                dev.SupportsVideo = true;
                dev.RequiresHash58 = true;
            }
            else if (num.Contains("B598") || num.Contains("B754") || pid == "1263")
            {
                dev.ModelName = "iPod Nano 4G";
                dev.SupportsVideo = true;
                dev.RequiresHash58 = true;
            }
            else if (num.Contains("9160") || num.Contains("9434") || num.Contains("9800"))
            {
                dev.ModelName = "iPod Mini";
                dev.SupportsVideo = false;
            }
            else
            {
                dev.ModelName = !string.IsNullOrWhiteSpace(dev.VolumeLabel) ? dev.VolumeLabel : "iPod Classic";
                dev.SupportsVideo = true;
            }
        }
    }
}
