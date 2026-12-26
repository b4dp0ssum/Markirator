using FFMediaToolkit;
using FFMediaToolkit.Decoding;
using FFMediaToolkit.Graphics;
using Markirator.Core.Llm.Settings;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Markirator.Core.Media;

/// <summary>
/// Extracts video frames in-process using FFMediaToolkit.
/// An ImageSharp port of VideoTools from ImageBrowserAI (Markirator.Core targets net8.0 without System.Drawing).
/// </summary>
internal class VideoFrameExtractor(ILlmSettings settings, ILogger<VideoFrameExtractor> logger)
    : IVideoFrameExtractor
{
    private static readonly object FFmpegLoadLock = new();
    private static bool _ffmpegConfigured;

    public Task<List<Image<Rgb24>>> ExtractFrames(
        string videoPath,
        double percentage,
        int maxWidth,
        int maxHeight,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(videoPath))
            throw new ArgumentNullException(nameof(videoPath));

        if (percentage <= 0 || percentage > 100)
            throw new ArgumentOutOfRangeException(nameof(percentage));

        return Task.Run(
            () => ExtractFramesCore(videoPath, percentage, maxWidth, maxHeight, cancellationToken),
            cancellationToken);
    }

    private List<Image<Rgb24>> ExtractFramesCore(
        string videoPath,
        double percentage,
        int maxWidth,
        int maxHeight,
        CancellationToken cancellationToken)
    {
        EnsureFFmpegConfigured();

        var frames = new List<Image<Rgb24>>();

        // Open only the video stream and decode to BGR24
        var mediaOptions = new MediaOptions
        {
            StreamsToLoad = MediaMode.Video,
            VideoPixelFormat = ImagePixelFormat.Bgr24
        };

        using var media = MediaFile.Open(videoPath, mediaOptions);

        var info = media.Video.Info;
        var duration = info.Duration;

        if (duration <= TimeSpan.Zero)
            throw new InvalidOperationException($"Unable to determine video duration: {videoPath}");

        // Estimate total frames: use the exact count, duration * fps, or a fallback of 30 fps
        var totalFrames = info.NumberOfFrames ?? 0;
        var fps = info.AvgFrameRate;

        if (totalFrames <= 0)
        {
            if (fps <= 1e-6)
                fps = 30.0;

            totalFrames = (int)Math.Max(1, Math.Round(duration.TotalSeconds * fps));
        }

        if (fps <= 1e-6)
            fps = totalFrames / Math.Max(0.001, duration.TotalSeconds);

        // Take every Nth frame
        var everyNth = percentage >= 100.0 ? 1 : Math.Max(1, (int)Math.Round(100.0 / percentage));

        var sourceWidth = info.FrameSize.Width;
        var sourceHeight = info.FrameSize.Height;

        GetTargetSize(sourceWidth, sourceHeight, maxWidth, maxHeight, out var targetWidth, out var targetHeight);

        frames.Capacity = Math.Max(1, totalFrames / everyNth);

        for (var i = 0; i < totalFrames; i += everyNth)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Access the ith frame by timecode to sample the timeline evenly
            var timestamp = TimeSpan.FromSeconds(i / fps);

            if (!media.Video.TryGetFrame(timestamp, out var imageData))
                continue;

            var frame = ToImage(imageData);

            if (targetWidth < sourceWidth || targetHeight < sourceHeight)
                frame.Mutate(x => x.Resize(targetWidth, targetHeight));

            frames.Add(frame);
        }

        logger.LogDebug("Extracted {FrameCount} frame(s) from {VideoPath}", frames.Count, videoPath);

        return frames;
    }

    /// <summary>
    /// FFMediaToolkit returns BGR24 frames with rows aligned according to Stride
    /// </summary>
    private static Image<Rgb24> ToImage(ImageData imageData)
    {
        var width = imageData.ImageSize.Width;
        var height = imageData.ImageSize.Height;
        var stride = imageData.Stride;
        var rowBytes = width * 3;

        // ImageSharp expects tightly packed pixels, so remove row padding
        var packed = new byte[rowBytes * height];

        for (var y = 0; y < height; y++)
        {
            imageData.Data
                .Slice(y * stride, rowBytes)
                .CopyTo(packed.AsSpan(y * rowBytes, rowBytes));
        }

        using var bgr = Image.LoadPixelData<Bgr24>(packed, width, height);

        return bgr.CloneAs<Rgb24>();
    }

    /// <summary>
    /// Target size preserving the aspect ratio. Downscaling only.
    /// </summary>
    private static void GetTargetSize(
        int sourceWidth,
        int sourceHeight,
        int requestedWidth,
        int requestedHeight,
        out int targetWidth,
        out int targetHeight)
    {
        if (requestedWidth <= 0 && requestedHeight <= 0)
        {
            targetWidth = sourceWidth;
            targetHeight = sourceHeight;
            return;
        }

        var scaleW = requestedWidth > 0 ? (double)requestedWidth / sourceWidth : double.PositiveInfinity;
        var scaleH = requestedHeight > 0 ? (double)requestedHeight / sourceHeight : double.PositiveInfinity;

        var scale = Math.Min(scaleW, scaleH);
        if (double.IsInfinity(scale) || scale <= 0)
        {
            targetWidth = sourceWidth;
            targetHeight = sourceHeight;
            return;
        }

        scale = Math.Min(1.0, scale);

        targetWidth = Math.Max(1, (int)Math.Round(sourceWidth * scale));
        targetHeight = Math.Max(1, (int)Math.Round(sourceHeight * scale));
    }

    /// <summary>
    /// Sets the directory containing native FFmpeg libraries for FFMediaToolkit.
    /// Only needs to be done once per process.
    /// </summary>
    private void EnsureFFmpegConfigured()
    {
        if (_ffmpegConfigured)
            return;

        lock (FFmpegLoadLock)
        {
            if (_ffmpegConfigured)
                return;

            var path = settings.FFmpegPath;

            if (string.IsNullOrWhiteSpace(path))
                path = ProbeDefaultFFmpegPath();

            if (!string.IsNullOrWhiteSpace(path))
            {
                FFmpegLoader.FFmpegPath = path;
                logger.LogInformation("FFmpeg path set to {FFmpegPath}", path);
            }

            _ffmpegConfigured = true;
        }
    }

    /// <summary>
    /// Native FFmpeg packages place binaries in runtimes/&lt;rid&gt;/native subdirectories
    /// or directly in the application directory
    /// </summary>
    private static string? ProbeDefaultFFmpegPath()
    {
        var baseDirectory = AppContext.BaseDirectory;

        string[] candidates =
        [
            Path.Combine(baseDirectory, "runtimes", "win-x64", "native"),
            Path.Combine(baseDirectory, "ffmpeg"),
            baseDirectory
        ];

        return candidates.FirstOrDefault(
            candidate =>
                Directory.Exists(candidate) &&
                Directory.EnumerateFiles(candidate, "avcodec*").Any());
    }
}
