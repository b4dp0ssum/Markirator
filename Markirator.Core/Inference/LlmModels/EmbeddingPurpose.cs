namespace Markirator.Core.Inference.LlmModels;

/// <summary>
/// The role of text in search. Nomic models (as well as e5 and bge) are trained with a required
/// task prefix; without it, embeddings fall into a region outside the model's training:
/// similarity degrades to superficial word matching.
/// </summary>
internal enum EmbeddingPurpose
{
    /// <summary>
    /// Indexed text: a file description
    /// </summary>
    Document,

    /// <summary>
    /// User search query
    /// </summary>
    Query
}
