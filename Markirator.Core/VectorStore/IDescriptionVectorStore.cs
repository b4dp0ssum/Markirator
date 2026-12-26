using Markirator.Core.VectorStore.Model;

namespace Markirator.Core.VectorStore;

/// <summary>
/// Store for file descriptions and face embeddings (Qdrant).
/// Supports file search by text query meaning and by faces.
/// The connection is owned by <see cref="IQdrantClientProvider"/>; there is nothing to dispose here.
/// </summary>
internal interface IDescriptionVectorStore
{
    /// <summary>
    /// Creates the collection and indexes if they do not exist
    /// </summary>
    Task EnsureCollection(CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves (or overwrites) a file description along with face embeddings
    /// </summary>
    Task Upsert(DescriptionRecord record, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the saved file description, or null if the file has not been described yet
    /// </summary>
    Task<DescriptionRecord?> GetByFilePath(string filePath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes descriptions of the specified files
    /// </summary>
    Task Delete(IEnumerable<string> filePaths, CancellationToken cancellationToken = default);

    /// <summary>
    /// Semantic search by text description
    /// </summary>
    Task<DescriptionRecord[]> SearchByText(
        string query,
        float? scoreThreshold,
        IReadOnlyList<string>? filePaths,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Number of points embedded using an outdated schema that require reindexing
    /// </summary>
    Task<long> CountOutdated(CancellationToken cancellationToken = default);

    /// <summary>
    /// Recalculates embeddings for descriptions stored using the old schema.
    /// Descriptions and face embeddings are read from the collection itself, so the vision model
    /// is not called again: only the embedding model is used.
    /// </summary>
    Task<ReindexDescriptionsResult> ReindexOutdated(
        IProgress<float>? progress,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Searches for files containing at least one of the supplied faces
    /// </summary>
    Task<DescriptionRecord[]> SearchByFaces(
        IReadOnlyList<float[]> faceEmbeddings,
        float? scoreThreshold,
        IReadOnlyList<string>? filePaths,
        CancellationToken cancellationToken = default);
}
