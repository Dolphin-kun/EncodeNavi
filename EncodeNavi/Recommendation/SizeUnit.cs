using System.ComponentModel.DataAnnotations;

namespace EncodeNavi.Recommendation
{
    internal enum SizeUnit
    {
        [Display(Name = "KB", Description = "KB")]
        KB,

        [Display(Name = "MB", Description = "MB")]
        MB,

        [Display(Name = "GB", Description = "GB")]
        GB,
    }

    internal static class SizeUnitExtensions
    {
        public static double GetBytesPerUnit(this SizeUnit unit) => unit switch
        {
            SizeUnit.KB => 1024d,
            SizeUnit.GB => 1024d * 1024 * 1024,
            _ => 1024d * 1024,
        };
    }
}
