using Markirator.Core.Inference.Faces;
using Markirator.Core.Inference.LlmModels;
using Markirator.Core.Llm.Settings;
using Markirator.Core.Media;

namespace Markirator.Core.UseCases.Tools.MediaDescription;

internal class MediaDescriptionBuilder(
    ILlmSettings settings,
    ILlmDescriber describer,
    IFaceRecognizer faceRecognizer,
    IVideoFrameExtractor videoFrameExtractor)
    : IMediaDescriptionBuilder
{
    public bool IsSupported(string filePath) => IsImage(filePath) || IsVideo(filePath);

    public Task<MediaDescription> Build(string filePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"File not found: {filePath}", filePath);

        if (IsImage(filePath))
            return BuildForImage(filePath, cancellationToken);

        if (IsVideo(filePath))
            return BuildForVideo(filePath, cancellationToken);

        throw new NotSupportedException($"Unsupported media file: {filePath}");
    }

    private async Task<MediaDescription> BuildForImage(string filePath, CancellationToken cancellationToken)
    {
        using var image = ImageTools.LoadResized(filePath, settings.MaxImageWidth, settings.MaxImageHeight);

        var faces = faceRecognizer.GetFaceEmbeddings(image);
        var description = await describer.DescribeImage(ImageTools.ToJpegBytes(image), cancellationToken);

        return new MediaDescription(description, faces);
    }

    private async Task<MediaDescription> BuildForVideo(string filePath, CancellationToken cancellationToken)
    {
        var frames = await videoFrameExtractor.ExtractFrames(
            filePath,
            settings.VideoSplitPercent,
            settings.MaxVideoWidth,
            settings.MaxVideoHeight,
            cancellationToken);

        if (frames.Count == 0)
            throw new InvalidOperationException($"No frames extracted from video: {filePath}");

        try
        {
            var jpegFrames = new List<byte[]>(frames.Count);
            var faces = new List<float[]>();

            foreach (var frame in frames)
            {
                cancellationToken.ThrowIfCancellationRequested();

                jpegFrames.Add(ImageTools.ToJpegBytes(frame));

                // The same face appears in multiple frames: keep the best embedding
                faces = faceRecognizer.UpdateFacesWithQuality(
                    faces,
                    faceRecognizer.GetFaceEmbeddings(frame),
                    similarityThreshold: 0.2f,
                    embeddingQualityThreshold: 0.8f);
            }

            var description = await describer.DescribeVideo(jpegFrames, cancellationToken);

            return new MediaDescription(description, faces);
        }
        finally
        {
            foreach (var frame in frames)
                frame.Dispose();
        }
    }

    private bool IsImage(string filePath) => HasExtension(filePath, settings.ImageExtensions);

    private bool IsVideo(string filePath) => HasExtension(filePath, settings.VideoExtensions);

    private static bool HasExtension(string filePath, string[] extensions)
    {
        var extension = Path.GetExtension(filePath);

        return extensions.Any(x => string.Equals(extension, x, StringComparison.OrdinalIgnoreCase));
    }
}
