namespace Markirator.Core.Inference.LlmModels;

/// <summary>
/// Obtains a text description of a media file from a vision model
/// through an OpenAI-compatible API (LM Studio, Ollama, etc.)
/// </summary>
internal interface ILlmDescriber
{
    /// <summary>
    /// Describes a single image
    /// </summary>
    /// <param name="imageJpeg">Image in JPEG format</param>
    Task<string> DescribeImage(byte[] imageJpeg, CancellationToken cancellationToken = default);

    /// <summary>
    /// Describes a video from a sequence of frames.
    /// Frames are sent to the model in a single message in chronological order.
    /// </summary>
    /// <param name="framesJpeg">Frames in JPEG format</param>
    Task<string> DescribeVideo(IReadOnlyList<byte[]> framesJpeg, CancellationToken cancellationToken = default);
}
