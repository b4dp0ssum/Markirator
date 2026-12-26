using Markirator.Core.UseCases.Tools.ImageGrouping;

namespace Markirator.Core.UseCases.Complex.GroupImagesPerceptualHash;

public sealed record GroupImagesPerceptualHash_Result(
    ImageGroup[] Groups, int Hashed, int Cached, int Skipped, string[] Errors)
{
    public int GroupCount => Groups.Count(g => !g.IsUngrouped);
    public int UngroupedCount => Groups.Where(g => g.IsUngrouped).Sum(g => g.Files.Length);
}
