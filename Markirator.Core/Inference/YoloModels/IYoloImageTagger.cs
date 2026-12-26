namespace Markirator.Core.Inference.YoloModels;

internal interface IYoloImageTagger : IDisposable
{
    bool IsModelLoaded { get; }

    Task LoadModelAsync(string modelPath, YoloTagMode mode);

    Task<List<YoloTagResult>> GenerateTags(
        string imagePath,
        float confidence = 0.25f,
        int topK = 20);

    Task<Dictionary<string, List<YoloTagResult>>> GenerateTags(
        string[] imagePaths,
        float confidence = 0.25f,
        int topK = 20,
        IProgress<float>? progress = null,
        CancellationToken cancellationToken = default);
}
