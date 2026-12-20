using System.IO;
using EncodeNavi.Analysis;

namespace EncodeNavi.ViewModel
{
    internal record MaterialRow(string FileName, string FilePath, string Video, string Audio, string? Error)
    {
        public bool HasError => Error != null;

        public static MaterialRow From(MaterialInfo material)
        {
            var reference = material.Reference;
            var probe = material.Probe;

            var video = !reference.UsesVideo ? ""
                : probe?.Video is { } v ? FormatVideo(v)
                : probe != null ? Texts.MaterialNoVideo
                : "";

            var audio = !reference.UsesAudio ? (reference.UsesVideo ? Texts.MaterialAudioMuted : "")
                : probe?.Audio is { } a ? FormatAudio(a, material.AudioContent)
                : probe != null ? Texts.MaterialNoAudio
                : "";

            return new MaterialRow(Path.GetFileName(reference.FilePath), reference.FilePath, video, audio, material.Error);
        }

        private static string FormatVideo(VideoStreamInfo video)
        {
            if (video.IsStillImage)
                return string.Format(Texts.MaterialStillImageFormat, video.Codec, video.Width, video.Height);

            var bitRate = video.BitRate > 0 ? $" {video.BitRate / 1000:N0} kbps" : "";
            return string.Format(Texts.MaterialVideoFormat, video.Codec, video.Width, video.Height, video.Fps.ToString("0.##"), video.BitDepth, video.PixelFormat, bitRate);
        }

        private static string FormatAudio(AudioStreamInfo audio, AudioContentInfo? content)
        {
            var channels = audio.Channels switch { 1 => Texts.Mono, 2 => Texts.Stereo, var n => string.Format(Texts.MaterialChannelsFormat, n) };
            var bitRate = audio.IsLossless ? Texts.MaterialLossless : audio.BitRate > 0 ? $" {audio.BitRate / 1000:N0} kbps" : "";
            var text = string.Format(Texts.MaterialAudioFormat, audio.Codec, audio.SampleRate, channels, bitRate);

            if (content is null)
                return text + Texts.MaterialContentUnknown;
            if (content.IsSilent)
                return text + Texts.MaterialSilent;

            var monoNote = audio.Channels >= 2 && content.IsMono ? Texts.MaterialContentMono : "";
            var cutNote = content.IsHighCut ? Texts.MaterialHighCut : "";
            return text + string.Format(Texts.MaterialBandwidthFormat, (content.BandwidthHz / 1000).ToString("0.0"), cutNote, monoNote);
        }
    }
}
