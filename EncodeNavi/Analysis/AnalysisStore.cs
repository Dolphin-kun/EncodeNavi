using EncodeNavi.Commons;
using System.Windows;
using EncodeNavi.Settings;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.ItemEditor;
using FrameTime = YukkuriMovieMaker.Player.Video.FrameTime;
using YukkuriMovieMaker.Plugin;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.ViewModels;

namespace EncodeNavi.Analysis
{
    internal static class AnalysisStore
    {
        private static CancellationTokenSource? cancellation;
        private static WeakReference<TimelineToolInfo>? toolInfo;
        private static WeakReference<Timeline>? timeline;

        public static Timeline? Timeline => timeline is not null && timeline.TryGetTarget(out var target) ? target : null;
        public static AnalysisResult? Result { get; private set; }
        public static bool IsAnalyzing { get; private set; }
        public static string StatusText { get; private set; } = Texts.StatusInitial;

        public static event EventHandler? Changed;

        public static ProjectInfo? Project => Timeline is { } timeline ? GetProject(timeline) : null;

        public static ProjectInfo GetProject(Timeline timeline)
        {
            var videoInfo = timeline.VideoInfo;
            return new ProjectInfo(videoInfo.Width, videoInfo.Height, videoInfo.FPS, videoInfo.Hz, videoInfo.GetTimeFrom(timeline.Length));
        }

        public static void SetTimeline(Timeline target)
        {
            if (Timeline == target)
                return;
            cancellation?.Cancel();
            timeline = new(target);
            Result = null;
            Changed?.Invoke(null, EventArgs.Empty);
        }

        public static async Task AnalyzeAsync(Timeline target, Scenes scenes)
        {
            cancellation?.Cancel();
            using var current = new CancellationTokenSource();
            cancellation = current;

            if (Timeline != target)
                Result = null;
            timeline = new(target);
            IsAnalyzing = true;
            Changed?.Invoke(null, EventArgs.Empty);

            try
            {
                var project = GetProject(target);
                var references = MaterialCollector.Collect(target, scenes);
                var progress = new Progress<string>(x =>
                {
                    if (cancellation != current)
                        return;
                    StatusText = x;
                    Changed?.Invoke(null, EventArgs.Empty);
                });
                var result = await Task.Run(() => MaterialAnalyzer.AnalyzeAsync(references, project, progress, current.Token), current.Token);

                LoudnessInfo? loudness = null;
                if (EncodeNaviSettings.Default.IsLoudnessCheckEnabled)
                {
                    Result = result with { Loudness = Result?.Loudness };
                    StatusText = Texts.StatusAnalyzingLoudness;
                    Changed?.Invoke(null, EventArgs.Empty);
                    try
                    {
                        loudness = await Task.Run(() => AnalyzeLoudness(target, scenes, progress, current.Token), current.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        YukkuriMovieMaker.Commons.Log.Default.Write("EncodeNavi: timeline loudness analysis failed", ex);
                    }
                }

                Result = result with { Loudness = loudness };
                StatusText = string.Format(Texts.StatusAnalyzedFormat, result.Materials.Count, DateTime.Now.ToString("HH:mm:ss"));
            }
            catch (OperationCanceledException)
            {
                if (cancellation == current)
                    StatusText = Texts.StatusCanceled;
            }
            catch (Exception ex)
            {
                if (cancellation == current)
                    StatusText = string.Format(Texts.StatusFailedFormat, ex.Message);
            }
            finally
            {
                if (cancellation == current)
                {
                    cancellation = null;
                    IsAnalyzing = false;
                }
                Changed?.Invoke(null, EventArgs.Empty);
            }
        }

        public static void Cancel() => cancellation?.Cancel();

        public static void ClearLoudness()
        {
            if (Result is not { Loudness: not null } result)
                return;
            Result = result with { Loudness = null };
            Changed?.Invoke(null, EventArgs.Empty);
        }

        private static LoudnessInfo? AnalyzeLoudness(Timeline timeline, Scenes scenes, IProgress<string> progress, CancellationToken token)
        {
            var scene = scenes.AllScenes.FirstOrDefault(x => x.Timeline == timeline) ?? new Scene(timeline, scenes, []);
            var fps = timeline.VideoInfo.FPS;
            var start = new FrameTime(0, fps);
            var duration = new FrameTime(timeline.Length, fps);
            var editor = new EditorInfo(start, duration, start, duration, 0, null!, null!, scene, EditorType.None, null!, null!);
            using var stream = editor.CreateTimelineAudioSource();
            var totalSamples = (long)(timeline.VideoInfo.GetTimeFrom(timeline.Length).TotalSeconds * stream.Hz);
            var lastPercent = -1;
            var loudnessProgress = new Progress<double>(x =>
            {
                var percent = (int)(x * 100);
                if (percent == lastPercent)
                    return;
                lastPercent = percent;
                progress.Report(string.Format(Texts.StatusAnalyzingLoudnessPercentFormat, percent));
            });
            return LoudnessAnalyzer.Analyze(stream, totalSamples, loudnessProgress, token);
        }

        public static void SetToolInfo(TimelineToolInfo info)
        {
            toolInfo = new(info);
            if (info.Timeline is { } target && Timeline != null)
                SetTimeline(target);
        }

        public static (Timeline Timeline, Scenes Scenes)? FindTarget()
        {
            if (toolInfo is not null && toolInfo.TryGetTarget(out var info) && info is { Timeline: { } target, Scenes: { } scenes })
                return (target, scenes);
            return null;
        }

        public static (Timeline Timeline, Scenes Scenes)? FindOutputTarget(DependencyObject view) => FindOwnerProject(view) ?? FindTarget();

        private static (Timeline Timeline, Scenes Scenes)? FindOwnerProject(DependencyObject view)
        {
            try
            {
                var window = Window.GetWindow(view);
                while (window is not null && window.DataContext is not IMainViewModel)
                    window = window.Owner;
                if (window?.DataContext is not IMainViewModel mainViewModel)
                    return null;
                return Ymm4Internals.GetProject(mainViewModel);
            }
            catch
            {
            }
            return null;
        }
    }
}
