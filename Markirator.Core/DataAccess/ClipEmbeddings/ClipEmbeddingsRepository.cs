using LinqToDB;
using LinqToDB.Async;
using LinqToDB.Data;
using Markirator.Core.DataAccess.Abstractions;
using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.DataAccess.ClipEmbeddings;

internal sealed class ClipEmbeddingsRepository(DataConnection db)
    : BaseRepository<ClipEmbedding, string>(db), IClipEmbeddingsRepository
{
    public override Task<Guid[]> Search(string modelKey, CancellationToken cancellationToken = default)
    {
        return Table.Where(x => x.ModelKey == modelKey)
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);
    }

    public async Task<ClipEmbedding[]> GetForFiles(IEnumerable<Guid> fileIds, CancellationToken cancellationToken)
    {
        var result = new List<ClipEmbedding>();

        foreach (var chunk in fileIds.Chunk(500))
        {
            var items = await Table
                .Where(x => chunk.Contains(x.Id))
                .ToArrayAsync(cancellationToken);

            result.AddRange(items);
        }

        return [.. result];
    }

    public async Task Save(ClipEmbedding embedding, CancellationToken cancellationToken) =>
        await Db.InsertOrReplaceAsync(embedding, token: cancellationToken);
}
