using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Tools.ImageGrouping;

public record ImageGroup(string Name, FileInfo[] Files)
{
    public bool IsUngrouped { get; init; }
    public string Description { get; init; } = string.Empty;
    public override string ToString() => $"{Name} — {Files.Length} image(s)";
}
