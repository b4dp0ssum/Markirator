namespace Markirator.Core.VectorStore.Model;

/// <summary>
/// Result of reindexing description embeddings
/// </summary>
/// <param name="Total">Number of points in the collection</param>
/// <param name="Reindexed">Number of description embeddings recalculated</param>
/// <param name="UpToDate">Number of points already using the current schema version</param>
/// <param name="Failed">Number of points that could not be recalculated</param>
public record ReindexDescriptionsResult(long Total, int Reindexed, int UpToDate, int Failed);
