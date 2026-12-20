using System.Reflection;
using EncodeNavi.Commons;
using EncodeNavi.OutputDialog;
using EncodeNavi.View;
using EncodeNavi.ViewModel;
using YukkuriMovieMaker.Plugin;
using YukkuriMovieMaker.Plugin.Update;

namespace EncodeNavi
{
    [PluginDetails(AuthorName = "いるかぁぁ")]
    public class EncodeNaviPlugin : IToolPlugin
    {
        public string Name => Texts.PluginName;
        public Type ViewModelType => typeof(EncodeNaviViewModel);
        public Type ViewType => typeof(EncodeNaviControl);

        public PluginDetailsAttribute Details => GetType().GetCustomAttribute<PluginDetailsAttribute>() ?? new();

        public IPluginUpdater? Updater { get; } = new Ymm4InfoPluginUpdater<EncodeNaviPlugin>("8444608653526729");

        public EncodeNaviPlugin()
        {
            OutputDialogHook.Register();
            ProgressPreviewHook.Register();
        }
    }
}
