namespace Markirator.Core.VectorStore.Model;

/// <summary>
/// Record of a described file stored in the vector database
/// </summary>
/// <param name="FilePath">Full file path, also used as the record key</param>
/// <param name="Description">Text description obtained from the vision model</param>
/// <param name="Size">File size in bytes</param>
/// <param name="CreationTimeUtc">File creation time</param>
/// <param name="LastWriteTimeUtc">File last write time</param>
/// <param name="Faces">Embeddings of faces detected in the file</param>
/// <param name="Score">Relevance score (populated only for search results)</param>
public record DescriptionRecord(
    string FilePath,
    string Description,
    long Size,
    DateTime CreationTimeUtc,
    DateTime LastWriteTimeUtc,
    IReadOnlyList<float[]> Faces,
    float Score = 0);
