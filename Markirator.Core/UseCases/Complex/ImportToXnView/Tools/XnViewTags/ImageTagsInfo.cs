namespace Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;

internal class ImageTagsInfo
{
    public string FilePath { get; set; } = string.Empty;

    public List<string> Tags { get; set; } = new List<string>();

    public int? UserRate { get; set; }

    // CTOR -- for DESERIALIZE
    public ImageTagsInfo()
    {
    }

    // CTOR
    public ImageTagsInfo(string filePath)
    {
        FilePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
    }
}
