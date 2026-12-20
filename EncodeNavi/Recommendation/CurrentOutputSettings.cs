using System.Text.RegularExpressions;
using EncodeNavi.Commons;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Plugin;
using YukkuriMovieMaker.Plugin.FileSource.FFmpeg;
using YukkuriMovieMaker.VideoFileWriter;
using MFVideoBitRateControlMode = YukkuriMovieMaker.Plugin.FileWriter.MediaFoundation.VideoBitRateControlMode;
using MFVideoBitRateMode = YukkuriMovieMaker.Plugin.FileWriter.MediaFoundation.VideoBitRateMode;

namespace EncodeNavi.Recommendation
{
    internal partial record CurrentOutputSettings(
        string VideoEncoder,
        string VideoQuality,
        string Preset,
        string VideoBitRateSetting,
        string AudioBitRate,
        string Channels,
        string HardwareEncoder,
        string EncodeSpeed,
        string NoiseFix)
    {
        public const string Unknown = "—";

        public static CurrentOutputSettings Empty { get; } = new(Unknown, Unknown, Unknown, Unknown, Unknown, Unknown, Unknown, Unknown, Unknown);

        public string LoudnessMode { get; init; } = Unknown;
        public string LoudnessTarget { get; init; } = Unknown;
        public string CompressorMode { get; init; } = Unknown;
        public string PeakLimit { get; init; } = Unknown;

        public static CurrentOutputSettings Read(OutputMethod method)
        {
            try
            {
                var settings = method == OutputMethod.MediaFoundation ? ReadMediaFoundation() : ReadFFmpeg();
                var writer = SettingsBase<VideoFileWriterSettings>.Default;
                return settings with
                {
                    LoudnessMode = EnumEx.GetDisplayName(writer.LoudnessNormalization.Mode),
                    LoudnessTarget = FormatLufs(writer.LoudnessNormalization.Target),
                    CompressorMode = EnumEx.GetDisplayName(writer.Compressor.RatioMode),
                    PeakLimit = FormatDb(writer.Compressor.PeakLimit),
                };
            }
            catch
            {
                return Empty;
            }
        }

        public static string FormatLufs(double value) => $"{value:0.0} LUFS";

        public static string FormatDb(double value) => $"{value:0.0} dB";

        private static CurrentOutputSettings ReadFFmpeg()
        {
            var settings = SettingsBase<FFmpegVideoFileWriterSettings>.Default;
            var videoArgs = settings.VideoArgs;
            var audioArgs = settings.AudioArgs;

            var videoQuality = videoArgs.TryGetValue("crf:v", out var crf) ? $"CRF {crf}"
                : videoArgs.TryGetValue("b:v", out var videoBitRate) ? FormatKbps(videoBitRate)
                : Texts.NotSpecified;

            return Empty with
            {
                VideoEncoder = videoArgs.GetValueOrDefault("c:v", "h264"),
                VideoQuality = videoQuality,
                Preset = videoArgs.TryGetValue("preset", out var preset) ? preset
                    : videoArgs.TryGetValue("cpu-used", out var cpuUsed) ? $"cpu-used {cpuUsed}"
                    : Texts.NotSpecified,
                VideoBitRateSetting = FormatVideoBitRateSetting(settings),
                AudioBitRate = audioArgs.TryGetValue("b:a", out var audioBitRate) ? FormatKbps(audioBitRate) : Texts.NotSpecified,
                Channels = audioArgs.GetValueOrDefault("ac") == "1" ? Texts.Mono : Texts.Stereo,
                HardwareEncoder = settings.IsHardwareEncoderEnabled ? "ON" : "OFF",
            };
        }

        private static CurrentOutputSettings ReadMediaFoundation()
        {
            if (Ymm4Internals.GetMediaFoundationSettings() is not { } settings)
                return Empty;

            var videoBitRateSetting = Ymm4Internals.GetVideoBitRateMode(settings) == MFVideoBitRateMode.Auto
                ? Texts.Auto
                : FormatMediaFoundationVideoBitRate(Ymm4Internals.GetVideoBitRateControlMode(settings), Ymm4Internals.GetVideoBitRate(settings), Ymm4Internals.GetVideoQuality(settings));

            return Empty with
            {
                VideoEncoder = "H.264",
                VideoBitRateSetting = videoBitRateSetting,
                AudioBitRate = $"{(int)Ymm4Internals.GetAudioBitRate(settings)} kbps",
                Channels = Texts.Stereo,
                HardwareEncoder = Ymm4Internals.GetIsHardwareAcceleration(settings) ? "ON" : "OFF",
                EncodeSpeed = Ymm4Internals.GetEncodeSpeed(settings).ToString(),
                NoiseFix = Ymm4Internals.GetIsFFmpegAACEncoderEnabled(settings) ? "ON" : "OFF",
            };
        }

        public static string FormatVideoBitRateSetting(VideoBitRateMode mode, VideoBitRateControlMode controlMode, int? quality)
        {
            if (mode == VideoBitRateMode.None)
                return Texts.DoNotSpecify;

            var modeName = mode == VideoBitRateMode.Auto ? Texts.Auto : Texts.Manual;
            return controlMode == VideoBitRateControlMode.Quality
                ? string.Format(Texts.VideoBitRateQualityFormat, modeName, quality)
                : string.Format(Texts.VideoBitRateConstantFormat, modeName);
        }

        public static string FormatMediaFoundationVideoBitRate(MFVideoBitRateControlMode control, int kbps, int quality) => control switch
        {
            MFVideoBitRateControlMode.Quality => string.Format(Texts.MFVideoBitRateQualityFormat, quality),
            MFVideoBitRateControlMode.UnconstrainedVBR => string.Format(Texts.MFVideoBitRateAverageFormat, kbps),
            _ => string.Format(Texts.MFVideoBitRateConstantFormat, kbps),
        };

        private static string FormatVideoBitRateSetting(FFmpegVideoFileWriterSettings settings) =>
            FormatVideoBitRateSetting(settings.VideoBitRateMode, settings.VideoBitRateControlMode, settings.VideoQuality);

        private static string FormatKbps(string value)
        {
            var match = NumberRegex().Match(value);
            if (!match.Success || !long.TryParse(match.Value, out var number))
                return value;
            return $"{(number >= 10000 ? number / 1000 : number)} kbps";
        }

        [GeneratedRegex(@"\d+")]
        private static partial Regex NumberRegex();
    }
}
