using System.ComponentModel.DataAnnotations;

namespace EncodeNavi.Settings
{
    internal enum OutputHintTheme
    {
        [Display(Name = nameof(Texts.HintThemeDefault), Description = nameof(Texts.HintThemeDefault), ResourceType = typeof(Texts))]
        Default,

        [Display(Name = nameof(Texts.HintThemeColor), Description = nameof(Texts.HintThemeColor), ResourceType = typeof(Texts))]
        Color,

        [Display(Name = nameof(Texts.HintThemeCyber), Description = nameof(Texts.HintThemeCyber), ResourceType = typeof(Texts))]
        Cyber,

        [Display(Name = nameof(Texts.HintThemePop), Description = nameof(Texts.HintThemePop), ResourceType = typeof(Texts))]
        Pop,

        [Display(Name = nameof(Texts.HintThemeSketch), Description = nameof(Texts.HintThemeSketch), ResourceType = typeof(Texts))]
        Sketch,
    }
}
