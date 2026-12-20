using System.ComponentModel.DataAnnotations;

namespace EncodeNavi.Recommendation
{
    internal enum ResolutionLimit
    {
        [Display(Name = nameof(Texts.ResolutionLimitProject), Description = nameof(Texts.ResolutionLimitProject), ResourceType = typeof(Texts))]
        Project,

        [Display(Name = "2160p", Description = "2160p")]
        P2160,

        [Display(Name = "1440p", Description = "1440p")]
        P1440,

        [Display(Name = "1080p", Description = "1080p")]
        P1080,

        [Display(Name = "720p", Description = "720p")]
        P720,

        [Display(Name = "480p", Description = "480p")]
        P480,

        [Display(Name = "360p", Description = "360p")]
        P360,
    }

    internal static class ResolutionLimitExtensions
    {
        public static int? ToShortEdge(this ResolutionLimit limit) => limit switch
        {
            ResolutionLimit.P2160 => 2160,
            ResolutionLimit.P1440 => 1440,
            ResolutionLimit.P1080 => 1080,
            ResolutionLimit.P720 => 720,
            ResolutionLimit.P480 => 480,
            ResolutionLimit.P360 => 360,
            _ => null,
        };
    }
}
