using FaceONNX;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Markirator.Core.Inference.Faces;

/// <summary>
/// FaceONNX wrapper. Models are loaded once on first use
/// and reused for all subsequent files.
/// </summary>
internal sealed class FaceRecognizer : IFaceRecognizer
{
    private readonly object _lock = new();

    private FaceDetector? _detector;
    private Face68LandmarksExtractor? _landmarksExtractor;
    private FaceEmbedder? _embedder;
    private bool _isDisposed;

    public List<float[]> GetFaceEmbeddings(string imagePath)
    {
        using var image = Image.Load<Rgb24>(imagePath);
        return GetFaceEmbeddings(image);
    }

    public List<float[]> GetFaceEmbeddings(Image<Rgb24> image)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        var result = new List<float[]>();
        var array = ToFloatArray(image);

        lock (_lock)
        {
            EnsureModelsLoaded();

            foreach (var face in _detector!.Forward(array))
            {
                var box = face.Box;
                if (box.IsEmpty)
                    continue;

                // Align the face by its rotation angle; otherwise, embedding quality is noticeably worse
                var points = _landmarksExtractor!.Forward(array, box);
                var aligned = FaceProcessingExtensions.Align(array, box, points.RotationAngle);

                result.Add(_embedder!.Forward(aligned));
            }
        }

        return result;
    }

    public List<float[]> UpdateFacesWithQuality(
        List<float[]> oldFaces,
        List<float[]> newFaces,
        float similarityThreshold = 0.6f,
        float embeddingQualityThreshold = 0.7f)
    {
        var resultFaces = new List<float[]>(oldFaces);

        foreach (var newFace in newFaces)
        {
            var matchIndex = -1;

            for (int i = 0; i < resultFaces.Count; i++)
            {
                if (CalculateCosineSimilarity(resultFaces[i], newFace) > similarityThreshold)
                {
                    matchIndex = i;
                    break;
                }
            }

            if (matchIndex >= 0)
            {
                // Same face: keep the higher-quality embedding
                if (GetEmbeddingQuality(newFace) > GetEmbeddingQuality(resultFaces[matchIndex]))
                    resultFaces[matchIndex] = newFace;
            }
            else if (GetEmbeddingQuality(newFace) > embeddingQualityThreshold)
            {
                resultFaces.Add(newFace);
            }
        }

        return resultFaces;
    }

    private void EnsureModelsLoaded()
    {
        _detector ??= new FaceDetector();
        _landmarksExtractor ??= new Face68LandmarksExtractor();
        _embedder ??= new FaceEmbedder();
    }

    /// <summary>
    /// FaceONNX expects an image as three channels [B, G, R], normalized to [0; 1]
    /// </summary>
    private static float[][,] ToFloatArray(Image<Rgb24> image)
    {
        var array = new[]
        {
            new float[image.Height, image.Width],
            new float[image.Height, image.Width],
            new float[image.Height, image.Width]
        };

        image.ProcessPixelRows(pixelAccessor =>
        {
            for (var y = 0; y < pixelAccessor.Height; y++)
            {
                var row = pixelAccessor.GetRowSpan(y);
                for (var x = 0; x < pixelAccessor.Width; x++)
                {
                    array[2][y, x] = row[x].R / 255.0F;
                    array[1][y, x] = row[x].G / 255.0F;
                    array[0][y, x] = row[x].B / 255.0F;
                }
            }
        });

        return array;
    }

    /// <summary>
    /// The L2 norm is used as a measure of embedding "quality":
    /// higher-confidence embeddings have a larger norm
    /// </summary>
    private static float GetEmbeddingQuality(float[] embedding)
    {
        float sum = 0;
        for (int i = 0; i < embedding.Length; i++)
            sum += embedding[i] * embedding[i];

        return (float)Math.Sqrt(sum);
    }

    private static float CalculateCosineSimilarity(float[] embedding1, float[] embedding2)
    {
        if (embedding1.Length != embedding2.Length)
            throw new ArgumentException("Embeddings must have the same length");

        float dotProduct = 0;
        float magnitude1 = 0;
        float magnitude2 = 0;

        for (int i = 0; i < embedding1.Length; i++)
        {
            dotProduct += embedding1[i] * embedding2[i];
            magnitude1 += embedding1[i] * embedding1[i];
            magnitude2 += embedding2[i] * embedding2[i];
        }

        magnitude1 = (float)Math.Sqrt(magnitude1);
        magnitude2 = (float)Math.Sqrt(magnitude2);

        if (magnitude1 == 0 || magnitude2 == 0)
            return 0;

        return dotProduct / (magnitude1 * magnitude2);
    }

    public void Dispose()
    {
        if (_isDisposed)
            return;

        lock (_lock)
        {
            _detector?.Dispose();
            _landmarksExtractor?.Dispose();
            _embedder?.Dispose();
            _isDisposed = true;
        }
    }
}
