using System.IO;
using EncodeNavi.Analysis;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Plugin.FileSource.FFmpeg;
using YukkuriMovieMaker.VideoFileWriter;
using MFVideoBitRateControlMode = YukkuriMovieMaker.Plugin.FileWriter.MediaFoundation.VideoBitRateControlMode;

namespace EncodeNavi.Recommendation
{
    internal static class Recommender
    {
        private static readonly int[] StandardShortEdges = [360, 480, 540, 720, 1080, 1440, 2160, 4320];
        private static readonly int[] AudioKbpsSteps = [64, 96, 128, 160, 192, 256, 320, 384];
        private static readonly int[] StandardFps = [24, 25, 30, 48, 50, 60, 90, 120, 144, 240];

        private const int HardwareVideoQuality = 53;
        private const int HardwareAv1Quality = 52;

        private record VideoPlan(
            string Encoder,
            string EncoderReason,
            string Options,
            string Quality,
            string QualityReason,
            string Preset,
            string PresetReason,
            string? HardwareEncoder,
            int? Kbps,
            int? HardwareQuality = null);

        private record SourceSummary(
            IReadOnlyList<VideoStreamInfo> Videos,
            IReadOnlyList<MaterialInfo> Audios);

        private record FormatPlan(
            int Width,
            int Height,
            int Fps,
            int Hz,
            bool IsMono,
            string ChannelReason,
            int AudioKbps,
            string AudioReason);

        public static EncodePlan Recommend(EncodeGoal goal, TargetPlatform platform, CustomGoal custom, OutputMethod method, ProjectInfo project, AnalysisResult analysis, CurrentOutputSettings current)
        {
            var spec = goal == EncodeGoal.Platform ? PlatformSpec.Get(platform) : null;
            var sources = Summarize(analysis);
            var notes = new List<string>();
            var items = new List<RecommendationItem>();
            var isMediaFoundation = method == OutputMethod.MediaFoundation;

            var changeHint = isMediaFoundation ? Texts.ChangeInProjectSettings : Texts.ConvertedByCommand;
            var formatTarget = isMediaFoundation ? OutputSettingTargets.General : OutputSettingTargets.VideoOptions;

            var (width, height, resolutionReason) = goal == EncodeGoal.Custom
                ? LimitResolution(RecommendResolution(EncodeGoal.Size, spec, project, sources), project, custom.MaxShortEdge)
                : RecommendResolution(goal, spec, project, sources);
            if (isMediaFoundation && (width != project.Width || height != project.Height))
                resolutionReason += Texts.MFResolutionNote;
            items.Add(new(Texts.ItemResolution, $"{width}x{height}", $"{project.Width}x{project.Height}", resolutionReason, changeHint, !isMediaFoundation) { Target = formatTarget });

            var (fps, fpsReason) = RecommendFps(goal, spec, project, sources);
            if (isMediaFoundation && fps != project.Fps)
                fpsReason += Texts.MFFpsNote;
            items.Add(new(Texts.ItemFrameRate, $"{fps} fps", $"{project.Fps} fps", fpsReason, changeHint, !isMediaFoundation) { Target = formatTarget });

            var (hz, hzReason) = RecommendSampleRate(spec, project, sources);
            items.Add(new(Texts.ItemSampleRate, $"{hz} Hz", $"{project.Hz} Hz", hzReason, changeHint, !isMediaFoundation)
            {
                Target = isMediaFoundation ? OutputSettingTargets.General : OutputSettingTargets.AudioOptions,
            });

            var (isMono, channelReason) = RecommendChannels(sources);
            var (audioKbps, audioReason) = RecommendAudioBitRate(goal, spec, isMono, sources);
            if (goal == EncodeGoal.Custom)
                (audioKbps, audioReason) = FitCustomAudio(custom, project, audioKbps, audioReason);
            var format = new FormatPlan(width, height, fps, hz, isMono, channelReason, audioKbps, audioReason);

            if (isMediaFoundation)
                AddMediaFoundationItems(goal, spec, custom, project, analysis, sources, current, format, items, notes);
            else
                return RecommendFFmpeg(goal, spec, custom, project, analysis, sources, current, format, items, notes);

            AddLoudnessItems(spec, analysis, current, items);

            AddAnalysisNotes(analysis, sources, notes);
            return new EncodePlan(items, "", "", notes);
        }

        private static EncodePlan RecommendFFmpeg(EncodeGoal goal, PlatformSpec? spec, CustomGoal custom, ProjectInfo project, AnalysisResult analysis, SourceSummary sources,
            CurrentOutputSettings current, FormatPlan format, List<RecommendationItem> items, List<string> notes)
        {
            var (width, height, fps, hz, isMono, channelReason, audioKbps, audioReason) = format;

            var video = goal switch
            {
                EncodeGoal.Size => PlanSizeVideo(width, height, fps, analysis.Encoders, sources),
                EncodeGoal.Platform => PlanPlatformVideo(width, height, fps, analysis.Encoders, spec!),
                EncodeGoal.Custom => PlanCustomVideo(fps, analysis.Encoders, CustomVideoKbps(custom, project, audioKbps, width, height, fps)),
                _ => PlanSpeedVideo(width, height, fps, analysis.Encoders),
            };
            var videoBitRateSetting = video.HardwareEncoder != null
                ? CurrentOutputSettings.FormatVideoBitRateSetting(VideoBitRateMode.Custom, VideoBitRateControlMode.Quality, video.HardwareQuality)
                : Texts.DoNotSpecify;

            var encoderCurrent = current.VideoEncoder == GetCodec(video.Options) ? video.Encoder : current.VideoEncoder;
            var qualityCurrent = video.HardwareEncoder != null && current.VideoBitRateSetting == videoBitRateSetting ? video.Quality : current.VideoQuality;
            var qualityTarget = video.HardwareEncoder != null ? OutputSettingTargets.VideoBitRateMode : OutputSettingTargets.VideoOptions;

            items.Add(new(Texts.ItemVideoEncoder, video.Encoder, encoderCurrent, video.EncoderReason) { Target = OutputSettingTargets.VideoOptions });
            items.Add(new(Texts.ItemVideoQuality, video.Quality, qualityCurrent, video.QualityReason) { Target = qualityTarget });
            items.Add(new(Texts.ItemPreset, video.Preset, current.Preset, video.PresetReason) { Target = OutputSettingTargets.VideoOptions });
            items.Add(new(Texts.ItemHardwareEncoder, video.HardwareEncoder != null ? "ON" : "OFF", current.HardwareEncoder, HardwareReason(goal, video, analysis.Encoders, fps))
            {
                Target = OutputSettingTargets.FFmpegHardwareEncoder,
            });

            items.Add(new(Texts.ItemAudioChannels, isMono ? Texts.Mono : Texts.Stereo, current.Channels, channelReason) { Target = OutputSettingTargets.AudioOptions });
            items.Add(new(Texts.ItemAudioBitRate, $"{audioKbps} kbps", current.AudioBitRate, audioReason) { Target = OutputSettingTargets.AudioOptions });

            items.Add(new(Texts.ItemYmm4VideoBitRate, videoBitRateSetting, current.VideoBitRateSetting,
                video.HardwareEncoder != null ? Texts.ReasonYmm4BitRateHardware : Texts.ReasonYmm4BitRateCommand)
            {
                Target = OutputSettingTargets.VideoBitRateMode,
            });

            var videoOptions = video.Options;
            if (width != project.Width || height != project.Height)
                videoOptions += $" -vf scale={width}:{height}:flags=lanczos";
            if (fps != project.Fps)
                videoOptions += $" -r {fps}";

            var audioOptions = $"-c:a aac -b:a {audioKbps}k"
                + (isMono ? " -ac 1" : "")
                + (hz != project.Hz ? $" -ar {hz}" : "");

            notes.Add(video.HardwareEncoder != null ? string.Format(Texts.NoteHardwareSettingsFormat, video.HardwareQuality) : Texts.NoteCommandMode);
            notes.Add(Texts.NoteAudioBitRate);
            notes.Add(Texts.NoteSavePreset);

            if (video.Encoder.Contains("AV1"))
                notes.Add(Texts.NoteAv1Compatibility);

            if (spec != null)
                AddPlatformLimitNotes(spec, project, video.Kbps, audioKbps, notes);
            if (goal == EncodeGoal.Custom && video.Kbps is { } customKbps)
                AddCustomSizeNote(custom, project, customKbps, audioKbps, notes);

            AddLoudnessItems(spec, analysis, current, items);

            AddAnalysisNotes(analysis, sources, notes);

            return new EncodePlan(items, videoOptions, audioOptions, notes);
        }

        private static string? GetCodec(string options)
        {
            var tokens = options.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var index = Array.IndexOf(tokens, "-c:v");
            return index >= 0 && index + 1 < tokens.Length ? tokens[index + 1] : null;
        }

        private static void AddMediaFoundationItems(EncodeGoal goal, PlatformSpec? spec, CustomGoal custom, ProjectInfo project, AnalysisResult analysis, SourceSummary sources,
            CurrentOutputSettings current, FormatPlan format, List<RecommendationItem> items, List<string> notes)
        {
            var hardware = analysis.Encoders.HardwareH264Encoder;
            var useHardware = goal == EncodeGoal.Speed && hardware != null;
            int? videoKbps = null;
            var audioKbps = SnapToAudioChoice(format.AudioKbps);

            string videoBitRate, videoBitRateReason;
            if (goal == EncodeGoal.Custom)
            {
                var (kbps, reason) = CustomVideoKbps(custom, project, audioKbps, format.Width, format.Height, format.Fps);
                videoKbps = kbps;
                videoBitRate = CurrentOutputSettings.FormatMediaFoundationVideoBitRate(MFVideoBitRateControlMode.UnconstrainedVBR, kbps, 0);
                videoBitRateReason = reason;
            }
            else if (goal == EncodeGoal.Platform)
            {
                var shortEdge = Math.Min(format.Width, format.Height);
                var kbps = spec!.GetVideoKbps(shortEdge, format.Fps);
                videoKbps = kbps;
                videoBitRate = CurrentOutputSettings.FormatMediaFoundationVideoBitRate(MFVideoBitRateControlMode.UnconstrainedVBR, kbps, 0);
                videoBitRateReason = string.Format(Texts.ReasonMFPlatformBitRateFormat, spec.VideoBitRateSource, shortEdge, format.Fps);
            }
            else
            {
                var isHighlyCompressed = sources.Videos.Count > 0 && sources.Videos.All(x => x.BitRate > 0)
                    && sources.Videos.Max(x => x.BitRate / ((double)x.Width * x.Height * Math.Max(x.Fps, 1))) < 0.04;
                var quality = isHighlyCompressed ? 55 : 60;
                videoBitRate = CurrentOutputSettings.FormatMediaFoundationVideoBitRate(MFVideoBitRateControlMode.Quality, 0, quality);
                videoBitRateReason = string.Format(Texts.ReasonMFQualityFormat, quality) + (isHighlyCompressed ? Texts.ReasonMFQualityCompressedNote : "");
            }
            items.Add(new(Texts.ItemVideoBitRate, videoBitRate, current.VideoBitRateSetting, videoBitRateReason) { Target = OutputSettingTargets.VideoBitRateMode });

            items.Add(goal == EncodeGoal.Speed
                ? new(Texts.ItemEncodeSpeed, "100", current.EncodeSpeed, Texts.ReasonEncodeSpeedMax) { Target = OutputSettingTargets.EncodeSpeed }
                : new(Texts.ItemEncodeSpeed, "50", current.EncodeSpeed, Texts.ReasonEncodeSpeedDefault) { Target = OutputSettingTargets.EncodeSpeed });

            var hardwareReason = useHardware
                ? string.Format(Texts.ReasonGpuFasterFormat, hardware, Texts.RenderBoundNote)
                : hardware != null
                    ? string.Format(Texts.ReasonMFGpuOffFormat, hardware)
                    : Texts.ReasonNoGpu;
            items.Add(new(Texts.ItemHardwareEncoder, useHardware ? "ON" : "OFF", current.HardwareEncoder, hardwareReason) { Target = OutputSettingTargets.MediaFoundationHardwareEncoder });

            items.Add(new(Texts.ItemAudioChannels, Texts.Stereo, current.Channels, format.IsMono ? Texts.ReasonMFMonoUnavailable : format.ChannelReason));

            var audioReason = audioKbps == format.AudioKbps
                ? format.AudioReason
                : string.Format(Texts.ReasonAudioSnapFormat, format.AudioReason, audioKbps);
            items.Add(new(Texts.ItemAudioBitRate, $"{audioKbps} kbps", current.AudioBitRate, audioReason) { Target = OutputSettingTargets.AudioBitRate });

            items.Add(new(Texts.ItemNoiseFix, "ON", current.NoiseFix, Texts.ReasonNoiseFix) { Target = OutputSettingTargets.NoiseFix });

            notes.Add(Texts.NoteMediaFoundation);
            if (goal == EncodeGoal.Size)
                notes.Add(Texts.NoteMFSizeTip);

            if (spec != null)
                AddPlatformLimitNotes(spec, project, videoKbps, audioKbps, notes);
            if (goal == EncodeGoal.Custom && videoKbps is { } customKbps)
                AddCustomSizeNote(custom, project, customKbps, audioKbps, notes);
        }

        private const double DefaultTargetLufs = -14;
        private static readonly (int Post, int Delivered)[] NiconicoAudioTiers = [(128, 128), (192, 192), (256, 320)];
        private const double TargetPeakLimitDb = -1;
        private const double LoudnessTolerance = 1;

        private static void AddLoudnessItems(PlatformSpec? spec, AnalysisResult analysis, CurrentOutputSettings current, List<RecommendationItem> items)
        {
            if (analysis.Loudness is not { } loudness)
                return;

            var targetLufs = spec?.TargetLufs ?? DefaultTargetLufs;
            var measured = string.Format(Texts.LoudnessMeasuredFormat, loudness.IntegratedLufs, loudness.PeakDb);
            var difference = targetLufs - loudness.IntegratedLufs;
            var targetReason = spec?.LoudnessReason ?? Texts.ReasonLoudnessDefaultTarget;
            var modeReason = Math.Abs(difference) <= LoudnessTolerance
                ? string.Format(Texts.ReasonLoudnessOnTargetFormat, measured)
                : difference > 0
                    ? string.Format(Texts.ReasonLoudnessQuieterFormat, measured, difference)
                    : string.Format(Texts.ReasonLoudnessLouderFormat, measured, -difference);

            items.Add(new(Texts.ItemLoudnessMode, EnumEx.GetDisplayName(LoudnessFixMode.Both), current.LoudnessMode, modeReason) { Target = OutputSettingTargets.LoudnessMode });
            items.Add(new(Texts.ItemLoudnessTarget, CurrentOutputSettings.FormatLufs(targetLufs), current.LoudnessTarget, targetReason) { Target = OutputSettingTargets.LoudnessTarget });

            var predictedPeak = loudness.PeakDb + difference;
            var compressorReason = predictedPeak > TargetPeakLimitDb
                ? string.Format(Texts.ReasonCompressorClipFormat, predictedPeak)
                : string.Format(Texts.ReasonCompressorSafeFormat, predictedPeak);
            items.Add(new(Texts.ItemCompressor, EnumEx.GetDisplayName(CompressorRatioMode.Auto), current.CompressorMode, compressorReason) { Target = OutputSettingTargets.CompressorMode });
            items.Add(new(Texts.ItemPeakLimit, CurrentOutputSettings.FormatDb(TargetPeakLimitDb), current.PeakLimit, Texts.ReasonPeakLimit) { Target = OutputSettingTargets.PeakLimit });
        }

        private static readonly int[] AudioBitRateChoices = [96, 128, 160, 192, 256, 320, 384, 512, 576];

        private static int SnapToAudioChoice(int kbps) => AudioBitRateChoices.FirstOrDefault(x => x >= kbps, AudioBitRateChoices[^1]);

        private static SourceSummary Summarize(AnalysisResult analysis)
        {
            var videos = analysis.Materials
                .Where(x => x.Reference.UsesVideo && x.Probe?.Video is { IsStillImage: false, Width: > 0, Height: > 0 })
                .Select(x => x.Probe!.Video!)
                .ToList();
            var audios = analysis.Materials
                .Where(x => x.Reference.UsesAudio && x.Probe?.Audio != null && x.AudioContent?.IsSilent != true)
                .ToList();
            return new SourceSummary(videos, audios);
        }

        private static (int Width, int Height, string Reason) RecommendResolution(EncodeGoal goal, PlatformSpec? spec, ProjectInfo project, SourceSummary sources)
        {
            var projectText = $"{project.Width}x{project.Height}";
            var projectShortEdge = Math.Min(project.Width, project.Height);

            if (goal == EncodeGoal.Speed)
                return (project.Width, project.Height, Texts.ReasonResolutionSpeed);

            if (spec != null)
            {
                var longEdge = Math.Max(project.Width, project.Height);
                var scale = Math.Min(1.0, Math.Min((double)spec.MaxLongEdge / longEdge, (double)spec.MaxShortEdge / projectShortEdge));
                if (scale < 1)
                {
                    var (w, h) = Scale(project, scale);
                    return spec.Platform == TargetPlatform.Niconico
                        ? (w, h, Texts.ReasonResolutionNiconicoDownscale)
                        : (w, h, string.Format(Texts.ReasonResolutionPlatformDownscaleFormat, spec.Name, spec.MaxLongEdge, spec.MaxShortEdge));
                }
                return spec.Platform == TargetPlatform.Niconico
                    ? (project.Width, project.Height, string.Format(Texts.ReasonResolutionKeepProjectFormat, projectText) + NiconicoTierNote(project.Width, project.Height))
                    : (project.Width, project.Height, string.Format(Texts.ReasonResolutionPlatformKeepFormat, spec.Name, projectText));
            }

            if (sources.Videos.Count == 0)
                return (project.Width, project.Height, Texts.ReasonResolutionNoVideo);

            var largest = sources.Videos.MaxBy(x => (long)x.Width * x.Height)!;
            var sourceShortEdge = Math.Min(largest.Width, largest.Height);
            if (sourceShortEdge >= projectShortEdge)
                return (project.Width, project.Height, string.Format(Texts.ReasonResolutionSourceLargerFormat, largest.Width, largest.Height));

            var targetShortEdge = Math.Min(StandardShortEdges.First(x => x >= sourceShortEdge), projectShortEdge);
            var (width, height) = Scale(project, (double)targetShortEdge / projectShortEdge);
            if (width == project.Width && height == project.Height)
                return (width, height, string.Format(Texts.ReasonResolutionStandardIsProjectFormat, largest.Width, largest.Height));

            return (width, height, string.Format(Texts.ReasonResolutionSourceSmallerFormat, largest.Width, largest.Height, projectText));
        }

        private static (int Width, int Height, string Reason) LimitResolution((int Width, int Height, string Reason) recommended, ProjectInfo project, int? maxShortEdge)
        {
            var projectShortEdge = Math.Min(project.Width, project.Height);
            if (maxShortEdge is not { } limit || Math.Min(recommended.Width, recommended.Height) <= limit)
                return recommended;
            var (width, height) = Scale(project, (double)limit / projectShortEdge);
            return (width, height, string.Format(Texts.ReasonResolutionCustomLimitFormat, limit));
        }

        private static string NiconicoTierNote(int width, int height)
        {
            var (tier, nextCondition, nextTier) = PlatformSpec.GetNiconicoTier(width, height);
            var note = string.Format(Texts.ReasonNiconicoTierFormat, width, height, tier);
            return nextCondition is null
                ? note
                : note + string.Format(Texts.ReasonNiconicoNextTierFormat, nextTier, nextCondition);
        }

        private static (int Width, int Height) Scale(ProjectInfo project, double scale) =>
            (ToEven(project.Width * scale), ToEven(project.Height * scale));

        private static int ToEven(double value) => Math.Max(2, (int)Math.Round(value / 2) * 2);

        private static (int Fps, string Reason) RecommendFps(EncodeGoal goal, PlatformSpec? spec, ProjectInfo project, SourceSummary sources)
        {
            if (goal == EncodeGoal.Speed)
                return (project.Fps, Texts.ReasonFpsSpeed);

            if (spec != null)
            {
                if (project.Fps > spec.MaxFps)
                    return (spec.MaxFps, string.Format(Texts.ReasonFpsPlatformCapFormat, spec.Name, spec.MaxFps));
                return (project.Fps, string.Format(Texts.ReasonFpsPlatformKeepFormat, spec.Name, spec.MaxFps));
            }

            if (sources.Videos.Count == 0)
                return (project.Fps, project.Fps > 30 ? Texts.ReasonFpsNoVideoHigh : Texts.ReasonFpsNoVideo);

            var sourceFps = sources.Videos.Max(x => x.Fps);
            var standardFps = StandardFps.FirstOrDefault(x => x >= sourceFps * 0.98, (int)Math.Ceiling(sourceFps));
            if (standardFps >= project.Fps)
                return (project.Fps, string.Format(Texts.ReasonFpsSourceHigherFormat, sourceFps));

            var fps = Math.Min(project.Fps, standardFps >= 24 ? standardFps : 30);
            return (fps, string.Format(Texts.ReasonFpsSourceLowerFormat, sourceFps));
        }

        private static (int Hz, string Reason) RecommendSampleRate(PlatformSpec? spec, ProjectInfo project, SourceSummary sources)
        {
            if (spec != null)
                return (spec.SampleRate, string.Format(Texts.ReasonSampleRatePlatformFormat, spec.Name, spec.SampleRate));

            if (project.Hz is not (44100 or 48000))
                return (48000, string.Format(Texts.ReasonSampleRateUnusualFormat, project.Hz) + Texts.SampleRateSizeNote);

            var reason = Texts.ReasonSampleRateKeep;
            var rates = sources.Audios.Select(x => x.Probe!.Audio!.SampleRate).Where(x => x > 0).Distinct().ToList();
            if (rates.Count == 1 && rates[0] is 44100 or 48000 && rates[0] != project.Hz)
                reason += string.Format(Texts.ReasonSampleRateSourceHintFormat, rates[0]);
            return (project.Hz, reason + Texts.SampleRateSizeNote);
        }

        private static (bool IsMono, string Reason) RecommendChannels(SourceSummary sources)
        {
            if (sources.Audios.Count == 0)
                return (false, Texts.ReasonChannelsNoAudio);

            var stereo = sources.Audios.Where(x => !IsMono(x)).ToList();
            if (stereo.Count > 0)
            {
                var names = string.Join(Texts.ListSeparator, stereo.Take(2).Select(x => Path.GetFileName(x.Reference.FilePath)));
                return (false, string.Format(Texts.ReasonChannelsStereoFormat, names, stereo.Count > 2 ? Texts.AndMore : ""));
            }

            if (sources.Audios.Any(x => x.Reference.IsPanned))
                return (false, Texts.ReasonChannelsPanned);

            return (true, Texts.ReasonChannelsMono);
        }

        private static bool IsMono(MaterialInfo material) =>
            material.Probe!.Audio!.Channels == 1 || material.AudioContent?.IsMono == true;

        private static (int Kbps, string Reason) RecommendAudioBitRate(EncodeGoal goal, PlatformSpec? spec, bool isMono, SourceSummary sources)
        {
            var reasons = new List<string>();
            var contents = sources.Audios.Select(x => x.AudioContent).OfType<AudioContentInfo>().ToList();
            var monoNote = isMono ? Texts.MonoNote : "";

            double? bandwidth = contents.Count > 0 ? contents.Max(x => x.BandwidthHz) : null;
            if (bandwidth is { } bw)
                reasons.Add(string.Format(Texts.ReasonAudioBandwidthFormat, bw / 1000, contents.All(x => x.IsHighCut) ? Texts.AudioAllHighCutNote : ""));
            else
                reasons.Add(Texts.ReasonAudioUnknown);

            var kbps = ContentKbps(isMono, bandwidth);

            var streams = sources.Audios.Select(x => x.Probe!.Audio!).ToList();
            if (streams.Count > 0 && streams.All(x => !x.IsLossless && x.BitRate > 0))
            {
                var sourceKbps = (int)(streams.Max(x => x.BitRate) / 1000);
                var cap = SnapUp(sourceKbps);
                if (cap < kbps)
                {
                    kbps = cap;
                    reasons.Add(string.Format(Texts.ReasonAudioSourceCapFormat, sourceKbps));
                }
            }

            switch (goal)
            {
                case EncodeGoal.Size:
                    reasons.Add(string.Format(Texts.ReasonAudioSizeFormat, kbps, monoNote));
                    return (kbps, JoinSentences(reasons));

                case EncodeGoal.Speed:
                    reasons.Add(Texts.ReasonAudioSpeed);
                    return (kbps, JoinSentences(reasons));

                case EncodeGoal.Custom:
                    reasons.Add(string.Format(Texts.ReasonAudioCustomFormat, kbps, monoNote));
                    return (kbps, JoinSentences(reasons));

                case EncodeGoal.Platform when spec!.Platform == TargetPlatform.Niconico:
                    var desired = (int)(kbps * 1.5);
                    var (post, delivered) = NiconicoAudioTiers.FirstOrDefault(x => x.Delivered >= desired, NiconicoAudioTiers[^1]);
                    reasons.Add(spec.AudioNote);
                    reasons.Add(post == NiconicoAudioTiers[^1].Post
                        ? string.Format(Texts.ReasonAudioNiconicoMaxFormat, post, delivered)
                        : string.Format(Texts.ReasonAudioNiconicoFormat, kbps, post, delivered));
                    return (post, JoinSentences(reasons));

                default:
                    var limit = isMono ? spec!.MonoAudioKbps : spec!.StereoAudioKbps;
                    var withHeadroom = SnapUp((int)(kbps * 1.5));
                    var recommended = Math.Clamp(withHeadroom, Math.Min(spec.MinAudioKbps, limit), limit);
                    reasons.Add(spec.AudioNote);
                    reasons.Add(recommended < limit ? string.Format(Texts.ReasonAudioPlatformHeadroomFormat, kbps) : Texts.ReasonAudioPlatformFull);
                    return (recommended, JoinSentences(reasons));
            }
        }

        private static string JoinSentences(IEnumerable<string> sentences) => string.Join(Texts.SentenceSeparator, sentences);

        private static int ContentKbps(bool isMono, double? bandwidth)
        {
            if (isMono)
                return bandwidth is null or >= 13000 ? 96 : 64;
            return bandwidth switch
            {
                null or >= 17000 => 160,
                >= 13000 => 128,
                _ => 96,
            };
        }

        private static int SnapUp(int kbps) => AudioKbpsSteps.FirstOrDefault(x => x >= kbps, AudioKbpsSteps[^1]);

        private static VideoPlan PlanSizeVideo(int width, int height, int fps, EncoderCapabilities encoders, SourceSummary sources)
        {
            var shortEdge = Math.Min(width, height);

            var bitsPerPixel = sources.Videos.Count > 0 && sources.Videos.All(x => x.BitRate > 0)
                ? sources.Videos.Max(x => x.BitRate / ((double)x.Width * x.Height * Math.Max(x.Fps, 1)))
                : (double?)null;
            var isHighlyCompressed = bitsPerPixel < 0.04;
            var compressedNote = isHighlyCompressed ? string.Format(Texts.CompressedSourceNoteFormat, bitsPerPixel) : "";

            var threads = EncoderCapabilities.CpuThreads;
            var cpuText = string.Format(Texts.CpuThreadsFormat, threads);
            var svtAv1 = ChooseSvtAv1Preset(encoders.SvtAv1Fps, fps, threads);
            var isCpuTooSlow = encoders.SvtAv1Fps is { } measured ? measured < fps * SlowCpuRatio : threads < MediumCpuThreads;

            if (isCpuTooSlow && encoders.HardwareAv1Encoder is { } av1Hardware)
            {
                var cq = QualityToHardwareScale(HardwareAv1Quality, 63);
                return new VideoPlan(
                    $"{av1Hardware} (AV1 / GPU)",
                    string.Format(Texts.ReasonAv1GpuFormat, svtAv1.SpeedText),
                    "-c:v libsvtav1",
                    string.Format(Texts.HardwareQualityFormat, HardwareAv1Quality, cq),
                    string.Format(Texts.ReasonAv1GpuQualityFormat, HardwareAv1Quality, cq),
                    Texts.NotSpecified,
                    Texts.ReasonPresetGpu,
                    av1Hardware, null, HardwareAv1Quality);
            }

            if (encoders.Has("libsvtav1"))
            {
                var crf = (shortEdge <= 720 ? 30 : shortEdge <= 1080 ? 32 : shortEdge <= 1440 ? 34 : 36) + (isHighlyCompressed ? 2 : 0);
                var preset = svtAv1.Preset;
                return new VideoPlan(
                    "libsvtav1 (AV1)",
                    Texts.ReasonSvtAv1Size,
                    $"-c:v libsvtav1 -crf {crf} -preset {preset} -pix_fmt yuv420p",
                    $"CRF {crf}",
                    string.Format(Texts.ReasonSvtAv1CrfFormat, shortEdge, crf, compressedNote),
                    preset.ToString(),
                    string.Format(Texts.ReasonSvtAv1PresetFormat, svtAv1.SpeedText, preset),
                    null, null);
            }

            if (encoders.Has("libx264"))
            {
                var crf = (shortEdge <= 720 ? 20 : shortEdge <= 1080 ? 21 : 22) + (isHighlyCompressed ? 2 : 0);
                var preset = GetX264Preset(threads);
                return new VideoPlan(
                    "libx264 (H.264)",
                    Texts.ReasonX264Size,
                    $"-c:v libx264 -crf {crf} -preset {preset} -pix_fmt yuv420p",
                    $"CRF {crf}",
                    string.Format(Texts.ReasonX264CrfFormat, crf, compressedNote),
                    preset,
                    string.Format(Texts.ReasonX264PresetFormat, cpuText, preset),
                    null, null);
            }

            if (encoders.Has("libvpx-vp9"))
            {
                var crf = (shortEdge <= 720 ? 32 : shortEdge <= 1080 ? 31 : shortEdge <= 1440 ? 24 : 15) + (isHighlyCompressed ? 2 : 0);
                var cpuUsed = GetVp9CpuUsed(threads);
                return new VideoPlan(
                    "libvpx-vp9 (VP9)",
                    Texts.ReasonVp9Size,
                    $"-c:v libvpx-vp9 -crf {crf} -b:v 0 -deadline good -cpu-used {cpuUsed} -row-mt 1 -pix_fmt yuv420p",
                    $"CRF {crf}",
                    string.Format(Texts.ReasonVp9CrfFormat, compressedNote),
                    $"cpu-used {cpuUsed}",
                    string.Format(Texts.ReasonVp9CpuUsedFormat, cpuText, cpuUsed),
                    null, null);
            }

            var kbps = EstimateKbps(width, height, fps, 0.06);
            return OpenH264Plan(kbps, Texts.ReasonOpenH264Size, string.Format(Texts.ReasonOpenH264SizeQualityFormat, width, height, fps));
        }

        private static VideoPlan PlanPlatformVideo(int width, int height, int fps, EncoderCapabilities encoders, PlatformSpec spec)
        {
            var shortEdge = Math.Min(width, height);
            var kbps = spec.GetVideoKbps(shortEdge, fps);
            var qualityReason = string.Format(Texts.ReasonPlatformBitRateFormat, spec.VideoBitRateSource, shortEdge, fps);
            var hardwareNote = encoders.HardwareH264Encoder != null ? string.Format(Texts.PlatformHardwareNoteFormat, encoders.HardwareH264Encoder) : "";

            if (encoders.Has("libx264"))
            {
                var preset = GetX264Preset(EncoderCapabilities.CpuThreads);
                return new VideoPlan(
                    "libx264 (H.264)",
                    string.Format(Texts.ReasonPlatformX264Format, spec.Name, hardwareNote),
                    $"-c:v libx264 -preset {preset} -b:v {kbps}k -maxrate {kbps * 3 / 2}k -bufsize {kbps * 2}k -profile:v high -pix_fmt yuv420p",
                    $"{kbps} kbps",
                    qualityReason,
                    preset,
                    string.Format(Texts.ReasonBitRatePresetFormat, string.Format(Texts.CpuThreadsFormat, EncoderCapabilities.CpuThreads), preset),
                    null, kbps);
            }

            return OpenH264Plan(kbps, string.Format(Texts.ReasonPlatformOpenH264Format, spec.Name, hardwareNote), qualityReason);
        }

        private const double CustomSizeMargin = 0.95;
        private const double CustomAudioShare = 0.2;
        private const int MinVideoKbps = 100;
        private const double LowBitsPerPixel = 0.02;

        private static int CustomTotalKbps(CustomGoal custom, ProjectInfo project)
        {
            var seconds = project.Duration.TotalSeconds;
            return seconds > 0 ? (int)(custom.TargetBytes * 8 / 1000 / seconds * CustomSizeMargin) : 0;
        }

        private static (int Kbps, string Reason) FitCustomAudio(CustomGoal custom, ProjectInfo project, int audioKbps, string reason)
        {
            var limit = (int)(CustomTotalKbps(custom, project) * CustomAudioShare);
            if (audioKbps <= limit)
                return (audioKbps, reason);
            var fitted = AudioKbpsSteps.LastOrDefault(x => x <= limit, AudioKbpsSteps[0]);
            if (fitted >= audioKbps)
                return (audioKbps, reason);
            return (fitted, string.Format(Texts.ReasonCustomAudioFitFormat, reason, fitted));
        }

        private static (int Kbps, string Reason) CustomVideoKbps(CustomGoal custom, ProjectInfo project, int audioKbps, int width, int height, int fps)
        {
            var available = CustomTotalKbps(custom, project) - audioKbps;
            var kbps = Math.Max(MinVideoKbps, available);
            var reason = string.Format(Texts.ReasonCustomBitRateFormat, custom.TargetText, project.Duration.ToString(@"hh\:mm\:ss"), audioKbps);
            if (available < MinVideoKbps)
                return (kbps, reason + Texts.ReasonCustomTooSmall);
            if (kbps * 1000.0 / ((double)width * height * Math.Max(fps, 1)) < LowBitsPerPixel)
                reason += string.Format(Texts.ReasonCustomLowBitRateFormat, width, height, fps);
            return (kbps, reason);
        }

        private static VideoPlan PlanCustomVideo(int fps, EncoderCapabilities encoders, (int Kbps, string Reason) target)
        {
            var (kbps, qualityReason) = target;
            var threads = EncoderCapabilities.CpuThreads;
            var cpuText = string.Format(Texts.CpuThreadsFormat, threads);

            if (encoders.Has("libsvtav1"))
            {
                var svtAv1 = ChooseSvtAv1Preset(encoders.SvtAv1Fps, fps, threads);
                return new VideoPlan(
                    "libsvtav1 (AV1)",
                    Texts.ReasonCustomSvtAv1,
                    $"-c:v libsvtav1 -b:v {kbps}k -preset {svtAv1.Preset} -pix_fmt yuv420p",
                    $"{kbps} kbps",
                    qualityReason,
                    svtAv1.Preset.ToString(),
                    string.Format(Texts.ReasonCustomSvtAv1PresetFormat, svtAv1.SpeedText, svtAv1.Preset),
                    null, kbps);
            }

            if (encoders.Has("libx264"))
            {
                var preset = GetX264Preset(threads);
                return new VideoPlan(
                    "libx264 (H.264)",
                    Texts.ReasonCustomX264,
                    $"-c:v libx264 -preset {preset} -b:v {kbps}k -maxrate {kbps * 3 / 2}k -bufsize {kbps * 2}k -pix_fmt yuv420p",
                    $"{kbps} kbps",
                    qualityReason,
                    preset,
                    string.Format(Texts.ReasonBitRatePresetFormat, cpuText, preset),
                    null, kbps);
            }

            if (encoders.Has("libvpx-vp9"))
            {
                var cpuUsed = GetVp9CpuUsed(threads);
                return new VideoPlan(
                    "libvpx-vp9 (VP9)",
                    Texts.ReasonCustomVp9,
                    $"-c:v libvpx-vp9 -b:v {kbps}k -deadline good -cpu-used {cpuUsed} -row-mt 1 -pix_fmt yuv420p",
                    $"{kbps} kbps",
                    qualityReason,
                    $"cpu-used {cpuUsed}",
                    string.Format(Texts.ReasonVp9CpuUsedFormat, cpuText, cpuUsed),
                    null, kbps);
            }

            return OpenH264Plan(kbps, Texts.ReasonCustomOpenH264, qualityReason);
        }

        private static void AddCustomSizeNote(CustomGoal custom, ProjectInfo project, int videoKbps, int audioKbps, List<string> notes)
        {
            var bytes = (long)((videoKbps + audioKbps) * 1000 / 8 * project.Duration.TotalSeconds);
            notes.Add(string.Format(Texts.NoteCustomSizeFormat, bytes / 1024.0 / 1024, custom.TargetText));
        }

        private static VideoPlan PlanSpeedVideo(int width, int height, int fps, EncoderCapabilities encoders)
        {
            if (encoders.HardwareH264Encoder is { } hardware)
            {
                return new VideoPlan(
                    $"{hardware} (H.264 / GPU)",
                    string.Format(Texts.ReasonSpeedGpuFormat, hardware, Texts.RenderBoundNote),
                    "-c:v h264",
                    string.Format(Texts.HardwareQualityFormat, HardwareVideoQuality, 24),
                    string.Format(Texts.ReasonSpeedGpuQualityFormat, HardwareVideoQuality),
                    Texts.NotSpecified,
                    Texts.ReasonPresetGpu,
                    hardware, null, HardwareVideoQuality);
            }

            if (encoders.Has("libx264"))
            {
                return new VideoPlan(
                    "libx264 (H.264)",
                    Texts.ReasonSpeedX264,
                    "-c:v libx264 -crf 22 -preset veryfast -pix_fmt yuv420p",
                    "CRF 22",
                    Texts.ReasonSpeedX264Crf,
                    "veryfast",
                    Texts.ReasonSpeedX264Preset,
                    null, null);
            }

            if (encoders.Has("libopenh264"))
            {
                var kbps = EstimateKbps(width, height, fps, 0.08);
                return OpenH264Plan(kbps, Texts.ReasonSpeedOpenH264, string.Format(Texts.ReasonSpeedOpenH264QualityFormat, width, height, fps));
            }

            return new VideoPlan(
                "libsvtav1 (AV1)",
                Texts.ReasonSpeedSvtAv1,
                "-c:v libsvtav1 -crf 34 -preset 10 -pix_fmt yuv420p",
                "CRF 34",
                Texts.ReasonSpeedSvtAv1Crf,
                "10",
                Texts.ReasonSpeedSvtAv1Preset,
                null, null);
        }

        private static VideoPlan OpenH264Plan(int kbps, string encoderReason, string qualityReason) => new(
            "libopenh264 (H.264)",
            encoderReason,
            $"-c:v libopenh264 -rc_mode bitrate -b:v {kbps}k -profile high -pix_fmt yuv420p",
            $"{kbps} kbps",
            qualityReason,
            Texts.NotSpecified,
            Texts.ReasonOpenH264NoPreset,
            null, kbps);

        private const int FastCpuThreads = 16;
        private const int MediumCpuThreads = 8;

        private const double SlowCpuRatio = 0.5;
        private const double RealtimeMargin = 1.25;

        private static readonly (int Preset, double Speed)[] SvtAv1PresetSpeeds = [(5, 0.4), (6, 0.5), (8, 1.0)];
        private const int SvtAv1FastPreset = 10;
        private const double SvtAv1FastSpeed = 1.6;

        private record SvtAv1Choice(int Preset, double? Fps, string SpeedText);

        private static SvtAv1Choice ChooseSvtAv1Preset(double? measuredFps, int fps, int threads)
        {
            if (measuredFps is not { } fps8)
            {
                var preset = threads >= FastCpuThreads ? 5 : threads >= MediumCpuThreads ? 6 : 8;
                return new(preset, null, string.Format(Texts.CpuThreadsFormat, threads));
            }

            var (chosen, speed) = SvtAv1PresetSpeeds.FirstOrDefault(x => fps8 * x.Speed >= fps * RealtimeMargin);
            if (chosen == 0)
                (chosen, speed) = fps8 >= fps * SlowCpuRatio ? (EncoderCapabilities.SvtAv1MeasurePreset, 1.0) : (SvtAv1FastPreset, SvtAv1FastSpeed);
            return new(chosen, fps8 * speed, string.Format(Texts.SvtAv1MeasuredFormat, EncoderCapabilities.SvtAv1MeasurePreset, fps8));
        }

        private static string GetX264Preset(int threads) => threads >= FastCpuThreads ? "slow" : threads >= MediumCpuThreads ? "medium" : "fast";

        private static int GetVp9CpuUsed(int threads) => threads >= FastCpuThreads ? 2 : threads >= MediumCpuThreads ? 3 : 4;

        private static int QualityToHardwareScale(int quality, int max) =>
            (int)Math.Round((100 - Math.Clamp(quality, 0, 100)) / 100.0 * max, MidpointRounding.AwayFromZero);

        private static int EstimateKbps(int width, int height, int fps, double bitsPerPixel)
        {
            var kbps = width * (double)height * fps * bitsPerPixel / 1000;
            return Math.Clamp((int)Math.Round(kbps / 100) * 100, 500, 100000);
        }

        private static string HardwareReason(EncodeGoal goal, VideoPlan video, EncoderCapabilities encoders, int fps)
        {
            if (video.HardwareEncoder != null)
                return string.Format(Texts.ReasonGpuEncodeFormat, video.HardwareEncoder, Texts.RenderBoundNote);

            var availability = encoders.HardwareH264Encoder != null
                ? string.Format(Texts.GpuAvailableFormat, encoders.HardwareH264Encoder)
                : Texts.GpuNotFound;
            return goal switch
            {
                EncodeGoal.Size => availability + GpuSpeedText(video, encoders, fps) + Texts.ReasonHardwareSize,
                EncodeGoal.Platform => availability + Texts.ReasonHardwarePlatform,
                EncodeGoal.Custom => availability + Texts.ReasonHardwareCustom,
                _ => availability + Texts.ReasonHardwareSpeed,
            };
        }

        private static string GpuSpeedText(VideoPlan video, EncoderCapabilities encoders, int fps)
        {
            if (!video.Encoder.StartsWith("libsvtav1", StringComparison.Ordinal)
                || encoders.HardwareH264Fps is not { } hardwareFps
                || ChooseSvtAv1Preset(encoders.SvtAv1Fps, fps, EncoderCapabilities.CpuThreads).Fps is not { } svtAv1Fps)
                return "";
            return string.Format(Texts.GpuSpeedFormat, hardwareFps / svtAv1Fps, Texts.RenderBoundNote);
        }

        private static void AddPlatformLimitNotes(PlatformSpec spec, ProjectInfo project, int? videoKbps, int audioKbps, List<string> notes)
        {
            if (spec.MaxDuration is { } maxDuration && project.Duration > maxDuration)
                notes.Add(string.Format(Texts.NoteDurationOverFormat, project.Duration.ToString(@"mm\:ss"), spec.Name, maxDuration.ToString(@"m\:ss")));

            if (videoKbps is { } kbps)
            {
                var bytes = (long)((kbps + audioKbps) * 1000 / 8 * project.Duration.TotalSeconds);
                var sizeText = string.Format(Texts.SizeEstimateFormat, bytes / 1024.0 / 1024);
                if (spec.MaxFileBytes is { } maxBytes && bytes > maxBytes)
                    notes.Add(string.Format(Texts.NoteSizeOverFormat, sizeText, spec.Name, maxBytes / 1024 / 1024));
                else
                    notes.Add(sizeText);
            }
        }

        private static void AddAnalysisNotes(AnalysisResult analysis, SourceSummary sources, List<string> notes)
        {
            var errors = analysis.Materials.Count(x => x.Error != null);
            if (errors > 0)
                notes.Add(string.Format(Texts.NoteAnalysisErrorsFormat, errors));

            if (analysis.Materials.Count == 0)
                notes.Add(Texts.NoteNoMaterials);
            else if (sources.Videos.Count == 0 && sources.Audios.Count == 0)
                notes.Add(Texts.NoteNoAnalyzableMaterials);

            notes.Add(Texts.NoteAnalysisScope);
        }
    }
}
