using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Markirator.Core.Inference.Faces;

/// <summary>
/// Detects faces in an image and obtains their embeddings
/// </summary>
internal interface IFaceRecognizer : IDisposable
{
    /// <summary>
    /// Returns embeddings for all faces detected in the image
    /// </summary>
    List<float[]> GetFaceEmbeddings(Image<Rgb24> image);

    /// <summary>
    /// Returns embeddings for all faces detected in the image file
    /// </summary>
    List<float[]> GetFaceEmbeddings(string imagePath);

    /// <summary>
    /// Merges two embedding sets, keeping the highest-quality embedding for each face.
    /// Used when processing video frames.
    /// </summary>
    /// <param name="oldFaces">Previously accumulated faces</param>
    /// <param name="newFaces">Faces from the next frame</param>
    /// <param name="similarityThreshold">Cosine similarity threshold above which faces are considered identical</param>
    /// <param name="embeddingQualityThreshold">Minimum quality required to add a new face to the set</param>
    List<float[]> UpdateFacesWithQuality(
        List<float[]> oldFaces,
        List<float[]> newFaces,
        float similarityThreshold = 0.6f,
        float embeddingQualityThreshold = 0.7f);
}
