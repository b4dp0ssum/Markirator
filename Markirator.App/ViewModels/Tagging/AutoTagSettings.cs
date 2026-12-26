namespace Markirator.App.ViewModels.Tagging;

/// <summary>
/// Auto-tagging settings
/// </summary>
public class AutoTagSettings
{
    /// <summary>
    /// Path to the ONNX model file
    /// </summary>
    public string ModelPath { get; set; } = string.Empty;

    /// <summary>
    /// Path to the tags file
    /// </summary>
    public string TagsPath { get; set; } = string.Empty;

    /// <summary>
    /// Tag confidence threshold (0-1)
    /// </summary>
    public float Threshold { get; set; } = 0.35f;

    /// <summary>
    /// Maximum number of tags
    /// </summary>
    public int TopK { get; set; } = 20;
}
