using Markirator.Core.VectorStore;
using Markirator.Core.VectorStore.Model;

namespace Markirator.Tests.Fakes;

/// <summary>
/// Replaces Qdrant in integration tests: records paths requested for deletion
/// without accessing the network.
/// </summary>
internal sealed class FakeDescriptionVectorStore : IDescriptionVectorStore
{
    private readonly List<string> _deletedPaths = [];

    public IReadOnlyList<string> DeletedPaths => _deletedPaths;
    public Exception? EnsureCollectionError { get; set; }
    public Exception? SearchByTextError { get; set; }

    public Task EnsureCollection(CancellationToken cancellationToken = default) =>
        EnsureCollectionError is { } error ? Task.FromException(error) : Task.CompletedTask;

    public Task Upsert(DescriptionRecord record, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<DescriptionRecord?> GetByFilePath(string filePath, CancellationToken cancellationToken = default) =>
        Task.FromResult<DescriptionRecord?>(null);

    public Task Delete(IEnumerable<string> filePaths, CancellationToken cancellationToken = default)
    {
        _deletedPaths.AddRange(filePaths);
        return Task.CompletedTask;
    }

    public Task<DescriptionRecord[]> SearchByText(
        string query,
        float? scoreThreshold,
        IReadOnlyList<string>? filePaths,
        CancellationToken cancellationToken = default) =>
        SearchByTextError is { } error
            ? Task.FromException<DescriptionRecord[]>(error)
            : Task.FromResult<DescriptionRecord[]>([]);

    public Task<long> CountOutdated(CancellationToken cancellationToken = default) => Task.FromResult(0L);

    public Task<ReindexDescriptionsResult> ReindexOutdated(
        IProgress<float>? progress,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ReindexDescriptionsResult(0, 0, 0, 0));

    public Task<DescriptionRecord[]> SearchByFaces(
        IReadOnlyList<float[]> faceEmbeddings,
        float? scoreThreshold,
        IReadOnlyList<string>? filePaths,
        CancellationToken cancellationToken = default) => Task.FromResult<DescriptionRecord[]>([]);
}
