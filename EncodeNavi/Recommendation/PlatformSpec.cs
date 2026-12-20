namespace EncodeNavi.Recommendation
{
    internal record PlatformSpec(
        TargetPlatform Platform,
        string Name,
        int MaxLongEdge,
        int MaxShortEdge,
        int MaxFps,
        int StereoAudioKbps,
        int MonoAudioKbps,
        int MinAudioKbps,
        int SampleRate,
        TimeSpan? MaxDuration,
        long? MaxFileBytes,
        string VideoBitRateSource,
        string AudioNote,
        double TargetLufs,
        string LoudnessReason)
    {
        private static readonly (int Tier, int Width, int Height)[] NiconicoLandscapeTiers = [(1080, 1920, 1080), (720, 1280, 720), (480, 854, 480)];
        private static readonly (int Tier, int Width, int Height)[] NiconicoPortraitTiers = [(1080, 1080, 1920), (720, 720, 1280), (480, 480, 854)];
        private const int NiconicoMinTier = 360;

        public static PlatformSpec Get(TargetPlatform platform) => platform switch
        {
            TargetPlatform.YouTube => new PlatformSpec(
                platform, "YouTube", 7680, 4320, 60,
                StereoAudioKbps: 384, MonoAudioKbps: 128, MinAudioKbps: 0, SampleRate: 48000,
                MaxDuration: null, MaxFileBytes: null,
                VideoBitRateSource: Texts.SpecYouTubeBitRateSource,
                AudioNote: Texts.SpecYouTubeAudioNote,
                TargetLufs: -14,
                LoudnessReason: Texts.SpecYouTubeLoudnessReason),

            TargetPlatform.Niconico => new PlatformSpec(
                platform, Texts.PlatformNiconico, 1920, 1080, 60,
                StereoAudioKbps: 256, MonoAudioKbps: 256, MinAudioKbps: 0, SampleRate: 48000,
                MaxDuration: null, MaxFileBytes: null,
                VideoBitRateSource: Texts.SpecNiconicoBitRateSource,
                AudioNote: Texts.SpecNiconicoAudioNote,
                TargetLufs: -15,
                LoudnessReason: Texts.SpecNiconicoLoudnessReason),

            TargetPlatform.X => new PlatformSpec(
                platform, "X", 1920, 1200, 60,
                StereoAudioKbps: 192, MonoAudioKbps: 128, MinAudioKbps: 128, SampleRate: 48000,
                MaxDuration: TimeSpan.FromSeconds(140), MaxFileBytes: 512L * 1024 * 1024,
                VideoBitRateSource: Texts.SpecXBitRateSource,
                AudioNote: Texts.SpecXAudioNote,
                TargetLufs: -14,
                LoudnessReason: Texts.SpecXLoudnessReason),

            _ => throw new ArgumentOutOfRangeException(nameof(platform)),
        };

        public static (int Tier, string? NextCondition, int NextTier) GetNiconicoTier(int width, int height)
        {
            var isPortrait = height > width;
            var tiers = isPortrait ? NiconicoPortraitTiers : NiconicoLandscapeTiers;
            for (var i = 0; i < tiers.Length; i++)
            {
                if (width >= tiers[i].Width || height >= tiers[i].Height)
                    return i == 0 ? (tiers[i].Tier, null, 0) : (tiers[i].Tier, GetCondition(tiers[i - 1], isPortrait), tiers[i - 1].Tier);
            }
            return (NiconicoMinTier, GetCondition(tiers[^1], isPortrait), tiers[^1].Tier);
        }

        private static string GetCondition((int Tier, int Width, int Height) tier, bool isPortrait) =>
            string.Format(isPortrait ? Texts.NiconicoConditionPortraitFormat : Texts.NiconicoConditionLandscapeFormat, tier.Width, tier.Height);

        public int GetVideoKbps(int shortEdge, int fps)
        {
            var isHighFps = fps > 30;
            if (Platform == TargetPlatform.X)
                return shortEdge >= 1080 ? (isHighFps ? 10000 : 8000) : (isHighFps ? 6000 : 5000);

            return shortEdge switch
            {
                >= 2160 => isHighFps ? 53000 : 35000,
                >= 1440 => isHighFps ? 24000 : 16000,
                >= 1080 => isHighFps ? 12000 : 8000,
                >= 720 => isHighFps ? 7500 : 5000,
                >= 480 => isHighFps ? 4000 : 2500,
                _ => isHighFps ? 1500 : 1000,
            };
        }
    }
}
