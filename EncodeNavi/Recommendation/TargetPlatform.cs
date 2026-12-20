using System.ComponentModel.DataAnnotations;

namespace EncodeNavi.Recommendation
{
    internal enum TargetPlatform
    {
        [Display(Name = "YouTube", Description = "YouTube")]
        YouTube,

        [Display(Name = nameof(Texts.PlatformNiconico), Description = nameof(Texts.PlatformNiconico), ResourceType = typeof(Texts))]
        Niconico,

        [Display(Name = "X (Twitter)", Description = "X (Twitter)")]
        X,
    }
}
