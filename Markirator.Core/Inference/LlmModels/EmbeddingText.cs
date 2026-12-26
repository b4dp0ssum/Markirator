namespace Markirator.Core.Inference.LlmModels;

/// <summary>
/// Text and vector preparation around the embedding model. Extracted from
/// <see cref="OpenAiEmbeddingGenerator"/> because swapped prefixes
/// or missing normalization silently break search: no errors occur, but results become meaningless.
/// </summary>
internal static class EmbeddingText
{
    /// <summary>
    /// Prepends the task prefix. Nomic, e5, and bge models are trained only with this prefix;
    /// without it, embeddings fall into a region outside the model's training.
    /// </summary>
    public static string ApplyPrefix(
        string text,
        EmbeddingPurpose purpose,
        string documentPrefix,
        string queryPrefix)
    {
        var prefix = purpose == EmbeddingPurpose.Query ? queryPrefix : documentPrefix;

        return string.IsNullOrEmpty(prefix) ? text : prefix + text;
    }

    /// <summary>
    /// Normalizes the vector to unit length. The dot product then equals cosine similarity,
    /// so a collection using <c>Distance.Dot</c> no longer ranks by vector length instead of meaning.
    /// Normalize locally: the embedding server does not guarantee this, and behavior depends on its backend.
    /// </summary>
    public static float[] Normalize(float[] vector)
    {
        double sumOfSquares = 0;

        foreach (var value in vector)
            sumOfSquares += (double)value * value;

        // A zero vector cannot be normalized: leave it unchanged
        if (sumOfSquares <= 0)
            return vector;

        var length = Math.Sqrt(sumOfSquares);

        for (var i = 0; i < vector.Length; i++)
            vector[i] = (float)(vector[i] / length);

        return vector;
    }
}
