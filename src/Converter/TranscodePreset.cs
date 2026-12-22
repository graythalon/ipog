using System.Collections.Generic;

namespace PodFlow.Converter
{
    public class TranscodePreset
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public int TargetWidth { get; set; }
        public int TargetHeight { get; set; }
        public int Fps { get; set; }
        public string VideoCodec { get; set; }
        public string VideoBitrate { get; set; }
        public string MaxRate { get; set; }
        public string BufSize { get; set; }
        public string VideoProfile { get; set; }
        public string VideoLevel { get; set; }
        public string AudioBitrate { get; set; }
        public string FileExtension { get; set; }

        public override string ToString()
        {
            return Name;
        }

        public static List<TranscodePreset> GetPresets()
        {
            return new List<TranscodePreset>
            {
                new TranscodePreset
                {
                    Id = "classic_hq_640",
                    Name = "iPod Classic · 640×480 H.264 (Best)",
                    TargetWidth = 640,
                    TargetHeight = 480,
                    Fps = 30,
                    VideoCodec = "libx264",
                    VideoBitrate = "1400k",
                    MaxRate = "1500k",
                    BufSize = "2000k",
                    VideoProfile = "baseline",
                    VideoLevel = "3.0",
                    AudioBitrate = "160k",
                    FileExtension = "m4v"
                },
                new TranscodePreset
                {
                    Id = "classic_wide_640",
                    Name = "iPod Classic · 640×360 Widescreen",
                    TargetWidth = 640,
                    TargetHeight = 360,
                    Fps = 30,
                    VideoCodec = "libx264",
                    VideoBitrate = "1300k",
                    MaxRate = "1500k",
                    BufSize = "2000k",
                    VideoProfile = "baseline",
                    VideoLevel = "3.0",
                    AudioBitrate = "160k",
                    FileExtension = "m4v"
                },
                new TranscodePreset
                {
                    Id = "classic_320",
                    Name = "iPod Classic / Nano · 320×240 Compact",
                    TargetWidth = 320,
                    TargetHeight = 240,
                    Fps = 30,
                    VideoCodec = "libx264",
                    VideoBitrate = "700k",
                    MaxRate = "768k",
                    BufSize = "1200k",
                    VideoProfile = "baseline",
                    VideoLevel = "1.3",
                    AudioBitrate = "128k",
                    FileExtension = "m4v"
                },
                new TranscodePreset
                {
                    Id = "classic_mpeg4",
                    Name = "iPod Classic · 640×480 MPEG-4 Legacy",
                    TargetWidth = 640,
                    TargetHeight = 480,
                    Fps = 30,
                    VideoCodec = "mpeg4",
                    VideoBitrate = "1500k",
                    MaxRate = "2000k",
                    BufSize = "2500k",
                    AudioBitrate = "160k",
                    FileExtension = "mp4"
                }
            };
        }
    }
}
