using Microsoft.Extensions.Logging;
using SkiaSharp;
using YoloDotNet;
using YoloDotNet.ExecutionProvider.Cpu;
using YoloDotNet.Models;

namespace Markirator.Core.Inference.YoloModels;

internal class YoloImageTagger(ILogger<YoloImageTagger> logger) : IYoloImageTagger
{
    private Yolo? _yolo;
    private YoloTagMode _mode;
    private bool _isDisposed;

    public bool IsModelLoaded => _yolo != null;

    public async Task LoadModelAsync(string modelPath, YoloTagMode mode)
    {
        if (!File.Exists(modelPath))
            throw new FileNotFoundException($"Model file not found: {modelPath}");

        _yolo?.Dispose();
        _yolo = null;
        _mode = mode;

        _yolo = await Task.Run(() => new Yolo(new YoloOptions
        {
            ExecutionProvider = new CpuExecutionProvider(modelPath)
        }));
    }

    public async Task<List<YoloTagResult>> GenerateTags(
        string imagePath,
        float confidence = 0.25f,
        int topK = 20)
    {
        if (_yolo == null)
            throw new InvalidOperationException("Model not loaded. Call LoadModelAsync first.");

        if (!File.Exists(imagePath))
            throw new FileNotFoundException($"Image not found: {imagePath}");

        return await Task.Run(() =>
        {
            using var image = SKBitmap.Decode(imagePath);
            return _mode == YoloTagMode.Classification
                ? RunClassification(image, confidence, topK)
                : RunDetection(image, confidence, topK);
        });
    }

    public async Task<Dictionary<string, List<YoloTagResult>>> GenerateTags(
        string[] imagePaths,
        float confidence = 0.25f,
        int topK = 20,
        IProgress<float>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var results = new Dictionary<string, List<YoloTagResult>>();
        int total = imagePaths.Length;
        int processed = 0;

        foreach (var path in imagePaths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                results[path] = await GenerateTags(path, confidence, topK);
            }
            catch (Exception ex)
            {
                // A single file failure must not abort the entire batch, but must be logged
                logger.LogError(ex, "YOLO tagging failed for file {FilePath}", path);
                results[path] = [];
            }

            processed++;
            progress?.Report((float)processed / total * 100);
        }

        return results;
    }

    private List<YoloTagResult> RunClassification(SKBitmap image, float confidence, int topK)
    {
        var results = _yolo!.RunClassification(image, classes: topK);

        return [.. results
            .Where(c => c.Confidence >= confidence)
            .Select(c => new YoloTagResult(c.Label, (float)c.Confidence))];
    }

    private List<YoloTagResult> RunDetection(SKBitmap image, float confidence, int topK)
    {
        var results = _yolo!.RunObjectDetection(image, confidence: confidence, iou: 0.45);

        return [.. results
            .GroupBy(d => d.Label.Name)
            .Select(g => new YoloTagResult(g.Key, (float)g.Max(d => d.Confidence)))
            .OrderByDescending(t => t.Confidence)
            .Take(topK)];
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _yolo?.Dispose();
            _isDisposed = true;
        }
    }
}
