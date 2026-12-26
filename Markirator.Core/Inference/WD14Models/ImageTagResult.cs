namespace Markirator.Core.Inference.WD14Models;

/// <summary>
/// Image tagging result
/// </summary>
public class ImageTagResult
{
    public string Tag { get; set; } = string.Empty;
    public float Confidence { get; set; }
}
