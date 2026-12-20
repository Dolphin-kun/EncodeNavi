using System.Reflection;
using System.Runtime.CompilerServices;
using YukkuriMovieMaker.Plugin.FileWriter.MediaFoundation;
using YukkuriMovieMaker.Project;

namespace EncodeNavi.Commons
{
    internal static class Ymm4Internals
    {
        private const string MainViewModelType = "YukkuriMovieMaker.ViewModels.MainViewModel, YukkuriMovieMaker";
        private const string MainModelType = "YukkuriMovieMaker.Project.MainModel, YukkuriMovieMaker";
        private const string MediaFoundationSettingsType = "YukkuriMovieMaker.Plugin.FileWriter.MediaFoundation.MFVideoFileWriterSettings, YukkuriMovieMaker.Plugin.FileSource.MediaFoundation";

        public static (Timeline Timeline, Scenes Scenes)? GetProject(object mainViewModel)
        {
            if (Type.GetType(MainViewModelType)?.GetField("model", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(mainViewModel) is not { } model)
                return null;
            return (GetTimeline(model), GetScenes(model));
        }

        public static object? GetMediaFoundationSettings() =>
            Type.GetType(MediaFoundationSettingsType)?.GetProperty("Default", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)?.GetValue(null);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Timeline")]
        private static extern Timeline GetTimeline([UnsafeAccessorType(MainModelType)] object model);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Scenes")]
        private static extern Scenes GetScenes([UnsafeAccessorType(MainModelType)] object model);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_VideoBitRateMode")]
        public static extern VideoBitRateMode GetVideoBitRateMode([UnsafeAccessorType(MediaFoundationSettingsType)] object settings);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_VideoBitRateControlMode")]
        public static extern VideoBitRateControlMode GetVideoBitRateControlMode([UnsafeAccessorType(MediaFoundationSettingsType)] object settings);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_VideoBitRate")]
        public static extern int GetVideoBitRate([UnsafeAccessorType(MediaFoundationSettingsType)] object settings);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_VideoQuality")]
        public static extern int GetVideoQuality([UnsafeAccessorType(MediaFoundationSettingsType)] object settings);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_AudioBitRate")]
        public static extern AudioBitRate GetAudioBitRate([UnsafeAccessorType(MediaFoundationSettingsType)] object settings);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_IsHardwareAcceleration")]
        public static extern bool GetIsHardwareAcceleration([UnsafeAccessorType(MediaFoundationSettingsType)] object settings);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_EncodeSpeed")]
        public static extern int GetEncodeSpeed([UnsafeAccessorType(MediaFoundationSettingsType)] object settings);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_IsFFmpegAACEncoderEnabled")]
        public static extern bool GetIsFFmpegAACEncoderEnabled([UnsafeAccessorType(MediaFoundationSettingsType)] object settings);
    }
}
