using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Markirator.Core.Media;

/// <summary>
/// Extracts frames from a video file
/// </summary>
internal interface IVideoFrameExtractor
{
    /// <summary>
    /// Extracts a percentage of frames: 100% means all video frames, 10% means roughly every 10th frame.
    /// The caller is responsible for disposing the returned images.
    /// </summary>
    /// <param name="videoPath">Path to the video file</param>
    /// <param name="percentage">Percentage of the total frame count (0; 100]</param>
    /// <param name="maxWidth">Maximum frame width (downscaling only)</param>
    /// <param name="maxHeight">Maximum frame height (downscaling only)</param>
    /// <param name="cancellationToken">Cancellation token</param>
    Task<List<Image<Rgb24>>> ExtractFrames(
        string videoPath,
        double percentage,
        int maxWidth,
        int maxHeight,
        CancellationToken cancellationToken = default);
}
