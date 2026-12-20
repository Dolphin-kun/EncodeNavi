using System.ComponentModel.DataAnnotations;

namespace EncodeNavi.Recommendation
{
    internal enum EncodeGoal
    {
        [Display(Name = nameof(Texts.GoalSize), Description = nameof(Texts.GoalSizeDescription), ResourceType = typeof(Texts))]
        Size,

        [Display(Name = nameof(Texts.GoalPlatform), Description = nameof(Texts.GoalPlatformDescription), ResourceType = typeof(Texts))]
        Platform,

        [Display(Name = nameof(Texts.GoalSpeed), Description = nameof(Texts.GoalSpeedDescription), ResourceType = typeof(Texts))]
        Speed,

        [Display(Name = nameof(Texts.GoalCustom), Description = nameof(Texts.GoalCustomDescription), ResourceType = typeof(Texts))]
        Custom,
    }
}
