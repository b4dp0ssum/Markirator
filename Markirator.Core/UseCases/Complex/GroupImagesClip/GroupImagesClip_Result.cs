using Markirator.Core.UseCases.Tools.ImageGrouping;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Complex.GroupImagesClip;

public sealed record ClipImageGroup(string Name, FileInfo[] Files) : ImageGroup(Name, Files)
{
    public override string ToString() => $"{Name} — {Files.Length} image(s)";
}

public sealed record GroupImagesClip_Result(
    ClipImageGroup[] Groups,
    int Encoded,
    int Cached,
    int Skipped,
    string[] Errors)
{
    public int GroupCount => Groups.Count(g => !g.IsUngrouped);
    public int UngroupedCount => Groups.Where(g => g.IsUngrouped).Sum(g => g.Files.Length);
}
