namespace Markirator.Core.Inference.LlmModels;

/// <summary>
/// Obtains a vector representation of text through an OpenAI-compatible API
/// </summary>
internal interface IEmbeddingGenerator
{
    /// <summary>
    /// Generates an embedding with the task prefix selected by <paramref name="purpose"/>.
    /// The result is L2-normalized, so the dot product equals cosine similarity.
    /// </summary>
    Task<float[]> Generate(
        string text,
        EmbeddingPurpose purpose,
        CancellationToken cancellationToken = default);
}
