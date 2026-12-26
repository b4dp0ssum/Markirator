using Markirator.Core.VectorStore;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Tools.DescriptionCleanup;

internal class DescriptionCleaner(
    IDescriptionVectorStore vectorStore,
    ILogger<DescriptionCleaner> logger) : IDescriptionCleaner
{
    /// <summary>
    /// Number of paths sent to Qdrant per request
    /// </summary>
    private const int ChunkSize = 500;

    /// <summary>
    /// Timeout per request: gallery deletion must not hang
    /// indefinitely because Qdrant is unavailable
    /// </summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    public async Task Remove(IEnumerable<string> filePaths, CancellationToken cancellationToken = default)
    {
        // Points are addressed by a hash of the full path, so deduplicate using exact string matching
        var paths = filePaths
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (paths.Length == 0)
            return;

        try
        {
            foreach (var chunk in paths.Chunk(ChunkSize))
            {
                cancellationToken.ThrowIfCancellationRequested();

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(RequestTimeout);

                await vectorStore.Delete(chunk, timeout.Token);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Qdrant may be down or the collection may not exist yet:
            // files must still be removed from the database
            logger.LogWarning(ex, "Failed to remove {Count} description(s) from the vector store", paths.Length);
        }
    }
}
