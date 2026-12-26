namespace Markirator.Core.UseCases.Tools.DescriptionCleanup;

/// <summary>
/// Removes file descriptions from the vector store when the files are removed from the index.
/// Otherwise, Qdrant grows indefinitely and search returns long-deleted files.
/// </summary>
internal interface IDescriptionCleaner
{
    /// <summary>
    /// Removes points corresponding to the supplied paths.
    /// Qdrant being unavailable is not treated as an error: deletion from the main database takes priority.
    /// </summary>
    Task Remove(IEnumerable<string> filePaths, CancellationToken cancellationToken = default);
}
