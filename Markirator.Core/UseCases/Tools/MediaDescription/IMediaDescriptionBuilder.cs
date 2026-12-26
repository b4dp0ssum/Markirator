namespace Markirator.Core.UseCases.Tools.MediaDescription;

/// <summary>
/// Prepares a media file for description (image downscaling / video frame extraction),
/// obtains a description from the vision model and embeddings of detected faces
/// </summary>
internal interface IMediaDescriptionBuilder
{
    /// <summary>
    /// Whether the file is supported as an image or video, based on its extension
    /// </summary>
    bool IsSupported(string filePath);

    Task<MediaDescription> Build(string filePath, CancellationToken cancellationToken = default);
}
