namespace Markirator.Core.Inference.WD14Models;

/// <summary>
/// Automatic image tagging service using SmilingWolf (WD14) models
/// </summary>
public interface IWD14ImageTagger : IDisposable
{
    /// <summary>
    /// Checks whether the model is loaded
    /// </summary>
    bool IsModelLoaded { get; }

    /// <summary>
    /// Loads an ONNX model for tagging
    /// </summary>
    /// <param name="modelPath">Path to the .onnx model file</param>
    /// <param name="tagsPath">Path to the tags file (csv or txt)</param>
    Task LoadModelAsync(string modelPath, string tagsPath);

    Task<Dictionary<string, List<ImageTagResult>>> GenerateTags(
        string[] imageFilePathArr,
        float threshold = 0.35f,
        int topK = 20,
        IProgress<float>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tags a single image
    /// </summary>
    /// <param name="imagePath">Path to the image</param>
    /// <param name="threshold">Confidence threshold for including a tag (0-1)</param>
    /// <param name="topK">Maximum number of tags to return</param>
    /// <returns>List of tags with confidence scores</returns>
    Task<List<ImageTagResult>> GenerateTags(string imagePath, float threshold = 0.35f, int topK = 20);
}
