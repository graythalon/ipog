using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using PodFlow.Storage;

namespace PodFlow.Converter
{
    public class ConversionProgressEventArgs : EventArgs
    {
        public int Percent { get; set; }
        public string Speed { get; set; }
        public string Eta { get; set; }
        public double Fps { get; set; }
        public string StatusText { get; set; }
    }

    public class VideoConverter
    {
        private Process _currentProcess;
        private volatile bool _isCancelled;
        public string LastError { get; private set; }

        public event EventHandler<ConversionProgressEventArgs> ProgressChanged;

        public static string FindFfmpeg(string baseDir)
        {
            if (!string.IsNullOrEmpty(baseDir))
            {
                string toolsPath = Path.Combine(baseDir, "tools", "ffmpeg.exe");
                if (File.Exists(toolsPath)) return toolsPath;

                string localPath = Path.Combine(baseDir, "ffmpeg.exe");
                if (File.Exists(localPath)) return localPath;

                try
                {
                    DirectoryInfo parent = Directory.GetParent(baseDir.TrimEnd('\\', '/'));
                    if (parent != null)
                    {
                        string parentTools = Path.Combine(parent.FullName, "tools", "ffmpeg.exe");
                        if (File.Exists(parentTools)) return parentTools;
                    }
                }
                catch { }
            }

            // Search system PATH so we know upfront whether ffmpeg is actually installed
            string envPath = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in envPath.Split(';'))
            {
                if (string.IsNullOrWhiteSpace(dir)) continue;
                try
                {
                    string cand = Path.Combine(dir.Trim(), "ffmpeg.exe");
                    if (File.Exists(cand)) return cand;
                }
                catch { }
            }

            return null;
        }

        public static bool NeedsAudioConversionForIpod(string filePath)
        {
            string ext = (Path.GetExtension(filePath) ?? "").ToLowerInvariant();
            return ext == ".flac" || ext == ".ogg" || ext == ".opus" || ext == ".wma" || ext == ".webm";
        }

        public static bool IsVideoFile(string filePath)
        {
            string ext = (Path.GetExtension(filePath) ?? "").ToLowerInvariant();
            return ext == ".mp4" || ext == ".m4v" || ext == ".mkv" || ext == ".avi" ||
                   ext == ".mov" || ext == ".webm" || ext == ".wmv" || ext == ".flv" || ext == ".ts";
        }

        /// <summary>
        /// Captures a crisp single video frame thumbnail via FFmpeg (used for automatic video art and manual "Grab Frame").
        /// Retries at 0s if seekFraction overshoots a very short clip.
        /// </summary>
        public static byte[] ExtractVideoThumbnailBytes(string ffmpegPath, string videoFilePath, int durationMs = 0, double seekFraction = 0.15)
        {
            if (string.IsNullOrEmpty(ffmpegPath) || !File.Exists(ffmpegPath)) return null;
            if (string.IsNullOrEmpty(videoFilePath) || !File.Exists(videoFilePath)) return null;

            double seekSec = 0.0;
            if (durationMs > 3000)
            {
                double frac = Math.Max(0.0, Math.Min(0.85, seekFraction));
                seekSec = Math.Max(1.0, Math.Min(90.0, (durationMs / 1000.0) * frac));
            }
            else if (durationMs <= 0 && seekFraction > 0.01)
            {
                seekSec = Math.Max(1.0, Math.Round(10.0 * seekFraction, 1));
            }

            byte[] captured = RunFrameCaptureOnce(ffmpegPath, videoFilePath, seekSec);
            if ((captured == null || captured.Length < 64) && seekSec > 0.0)
            {
                captured = RunFrameCaptureOnce(ffmpegPath, videoFilePath, 0.0);
            }
            if (captured == null || captured.Length < 64) return null;
            return OnlineArtworkFetcher.NormalizeCoverImage(captured);
        }

        private static byte[] RunFrameCaptureOnce(string ffmpegPath, string videoFilePath, double seekSec)
        {
            string tmpJpg = Path.Combine(Path.GetTempPath(), string.Format("podflow_frame_{0}.jpg", Guid.NewGuid().ToString("N").Substring(0, 10)));
            try
            {
                string seekArg = seekSec > 0.0
                    ? string.Format(CultureInfo.InvariantCulture, "-ss {0:0.##} ", seekSec)
                    : "";
                string args = string.Format(
                    "-hide_banner -loglevel error {0}-i \"{1}\" -frames:v 1 -vf \"scale='min(480,iw)':-2\" -q:v 3 -f image2 -y \"{2}\"",
                    seekArg, videoFilePath, tmpJpg);

                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = ffmpegPath,
                    Arguments = args,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardError = true,
                    RedirectStandardOutput = false
                };

                using (Process p = Process.Start(psi))
                {
                    if (!p.WaitForExit(10000))
                    {
                        try { p.Kill(); } catch { }
                        return null;
                    }
                    if (p.ExitCode == 0 && File.Exists(tmpJpg))
                    {
                        FileInfo fi = new FileInfo(tmpJpg);
                        if (fi.Length >= 64) return File.ReadAllBytes(tmpJpg);
                    }
                }
            }
            catch { }
            finally
            {
                if (File.Exists(tmpJpg)) try { File.Delete(tmpJpg); } catch { }
            }
            return null;
        }

        /// <summary>
        /// Converts non-native audio (FLAC/OGG/Opus/WMA) to iPod-native 256kbps AAC (.m4a) preserving metadata.
        /// </summary>
        public async Task<bool> ConvertAudioToM4aAsync(string ffmpegPath, string inputFile, string outputFile)
        {
            _isCancelled = false;
            LastError = null;
            if (string.IsNullOrEmpty(ffmpegPath) || !File.Exists(ffmpegPath))
            {
                LastError = "FFmpeg not found. Place ffmpeg.exe in the tools\\ folder or use the Portable release ZIP.";
                return false;
            }
            string outDir = Path.GetDirectoryName(outputFile);
            if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir)) Directory.CreateDirectory(outDir);

            string args = string.Format("-hide_banner -i \"{0}\" -vn -c:a aac -b:a 256k -ar 44100 -ac 2 -map_metadata 0 -movflags +faststart -y \"{1}\"",
                inputFile, outputFile);

            return await RunFfmpegAsync(ffmpegPath, args, outputFile);
        }

        /// <summary>
        /// Converts any video into 100% hardware-compliant iPod Classic H.264 Baseline L3.0 / MPEG-4 format.
        /// Uses FFmpeg's native '-f ipod' muxer so the official Apple M4V brand and iPod uuid atom are written!
        /// </summary>
        public async Task<bool> ConvertAsync(string ffmpegPath, string inputFile, string outputFile, TranscodePreset preset)
        {
            _isCancelled = false;
            LastError = null;
            if (string.IsNullOrEmpty(ffmpegPath) || !File.Exists(ffmpegPath))
            {
                LastError = "FFmpeg not found. Place ffmpeg.exe in the tools\\ folder or use the Portable release ZIP.";
                return false;
            }
            string outDir = Path.GetDirectoryName(outputFile);
            if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir)) Directory.CreateDirectory(outDir);

            int w = (preset != null && preset.TargetWidth > 0) ? preset.TargetWidth : 640;
            int h = (preset != null && preset.TargetHeight > 0) ? preset.TargetHeight : 480;
            int fps = (preset != null && preset.Fps > 0) ? preset.Fps : 30;
            string vBitrate = (preset != null && !string.IsNullOrEmpty(preset.VideoBitrate)) ? preset.VideoBitrate : "1400k";
            string maxRate = (preset != null && !string.IsNullOrEmpty(preset.MaxRate)) ? preset.MaxRate : "1500k";
            string bufSize = (preset != null && !string.IsNullOrEmpty(preset.BufSize)) ? preset.BufSize : "2000k";
            string aBitrate = (preset != null && !string.IsNullOrEmpty(preset.AudioBitrate)) ? preset.AudioBitrate : "160k";

            // Aspect-preserving even-dimension scale (guaranteed compatible with yuv420p & iPod Classic)
            string scaleFilter = string.Format("scale='min({0},iw)':'min({1},ih)':force_original_aspect_ratio=decrease,scale=trunc(iw/2)*2:trunc(ih/2)*2,setsar=1", w, h);

            string args;
            if (preset == null || preset.VideoCodec == "libx264")
            {
                string profile = (preset != null && !string.IsNullOrEmpty(preset.VideoProfile)) ? preset.VideoProfile : "baseline";
                string level = (preset != null && !string.IsNullOrEmpty(preset.VideoLevel)) ? preset.VideoLevel : "3.0";

                // Exact iPod Classic 5G/5.5G/6G/6.5G/7G constraints:
                // -f ipod writes official M4V brand + Apple 640x480 uuid atom, CFR framerate, Baseline L3.0, 0 B-frames, 1 ref, AAC-LC <= 160k 44.1kHz stereo
                args = string.Format(
                    "-hide_banner -i \"{0}\" -map 0:v:0 -map 0:a:0? -sn -c:v libx264 -profile:v {1} -level {2} -pix_fmt yuv420p " +
                    "-x264-params \"cabac=0:ref=1:bframes=0:weightp=0:8x8dct=0\" -b:v {3} -maxrate {4} -bufsize {5} -vsync cfr -r {6} " +
                    "-vf \"{7}\" -c:a aac -profile:a aac_low -b:a {8} -ar 44100 -ac 2 -f ipod -movflags +faststart -y \"{9}\"",
                    inputFile, profile, level, vBitrate, maxRate, bufSize, fps, scaleFilter, aBitrate, outputFile);
            }
            else
            {
                args = string.Format(
                    "-hide_banner -i \"{0}\" -map 0:v:0 -map 0:a:0? -sn -c:v mpeg4 -vtag mp4v -b:v {1} -maxrate {2} -bufsize {3} -vsync cfr -r {4} " +
                    "-vf \"{5}\" -c:a aac -profile:a aac_low -b:a {6} -ar 44100 -ac 2 -movflags +faststart -y \"{7}\"",
                    inputFile, vBitrate, maxRate, bufSize, fps, scaleFilter, aBitrate, outputFile);
            }

            return await RunFfmpegAsync(ffmpegPath, args, outputFile);
        }

        private async Task<bool> RunFfmpegAsync(string ffmpegPath, string args, string outputFile)
        {
            return await Task.Run(() =>
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = ffmpegPath,
                        Arguments = args,
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        RedirectStandardError = true,
                        RedirectStandardOutput = false
                    };

                    _currentProcess = new Process { StartInfo = psi };
                    double totalSeconds = 0;
                    string lastNonEmptyLine = "";

                    _currentProcess.ErrorDataReceived += (s, e) =>
                    {
                        if (string.IsNullOrEmpty(e.Data)) return;
                        string line = e.Data;
                        lastNonEmptyLine = line;

                        if (totalSeconds <= 0)
                        {
                            Match durMatch = Regex.Match(line, @"Duration:\s*(\d{2}):(\d{2}):(\d{2})\.(\d+)");
                            if (durMatch.Success)
                            {
                                int hr = int.Parse(durMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                                int min = int.Parse(durMatch.Groups[2].Value, CultureInfo.InvariantCulture);
                                int sec = int.Parse(durMatch.Groups[3].Value, CultureInfo.InvariantCulture);
                                totalSeconds = (hr * 3600) + (min * 60) + sec;
                            }
                        }

                        Match timeMatch = Regex.Match(line, @"time=(\d{2}):(\d{2}):(\d{2})\.(\d+)");
                        Match speedMatch = Regex.Match(line, @"speed=\s*([\d.]+)x");
                        Match fpsMatch = Regex.Match(line, @"fps=\s*([\d.]+)");

                        if (timeMatch.Success && totalSeconds > 0)
                        {
                            int hr = int.Parse(timeMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                            int min = int.Parse(timeMatch.Groups[2].Value, CultureInfo.InvariantCulture);
                            int sec = int.Parse(timeMatch.Groups[3].Value, CultureInfo.InvariantCulture);
                            double curSec = (hr * 3600) + (min * 60) + sec;

                            int pct = Math.Min(99, Math.Max(1, (int)Math.Round((curSec / totalSeconds) * 100)));
                            double speedNum = 1.0;
                            if (speedMatch.Success)
                                double.TryParse(speedMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out speedNum);
                            double fpsVal = 0;
                            if (fpsMatch.Success)
                                double.TryParse(fpsMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out fpsVal);

                            string speedStr = speedMatch.Success ? speedMatch.Groups[1].Value + "x" : "";
                            int etaSec = (speedNum > 0.01) ? (int)Math.Max(0, (totalSeconds - curSec) / speedNum) : 0;
                            string etaStr = string.Format("{0:D2}:{1:D2}", etaSec / 60, etaSec % 60);

                            var handler = ProgressChanged;
                            if (handler != null)
                            {
                                handler(this, new ConversionProgressEventArgs
                                {
                                    Percent = pct,
                                    Speed = speedStr,
                                    Fps = fpsVal,
                                    Eta = etaStr,
                                    StatusText = string.Format("{0}%  ·  {1}  ·  ETA {2}", pct, string.IsNullOrEmpty(speedStr) ? "encoding" : speedStr, etaStr)
                                });
                            }
                        }
                    };

                    _currentProcess.Start();
                    _currentProcess.BeginErrorReadLine();
                    _currentProcess.WaitForExit();

                    if (_isCancelled)
                    {
                        if (File.Exists(outputFile)) try { File.Delete(outputFile); } catch { }
                        LastError = "Cancelled";
                        return false;
                    }

                    if (_currentProcess.ExitCode == 0 && File.Exists(outputFile))
                    {
                        var handler = ProgressChanged;
                        if (handler != null)
                        {
                            handler(this, new ConversionProgressEventArgs
                            {
                                Percent = 100,
                                Speed = "",
                                Eta = "00:00",
                                StatusText = "100%"
                            });
                        }
                        return true;
                    }

                    LastError = string.IsNullOrEmpty(lastNonEmptyLine) ? string.Format("FFmpeg exit code {0}", _currentProcess.ExitCode) : lastNonEmptyLine;
                    return false;
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    return false;
                }
                finally
                {
                    _currentProcess = null;
                }
            });
        }

        public void Cancel()
        {
            _isCancelled = true;
            try
            {
                Process p = _currentProcess;
                if (p != null && !p.HasExited) p.Kill();
            }
            catch { }
        }
    }
}
