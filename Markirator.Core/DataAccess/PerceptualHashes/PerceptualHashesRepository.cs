using LinqToDB;
using LinqToDB.Async;
using LinqToDB.Data;
using Markirator.Core.DataAccess.Abstractions;
using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.DataAccess.PerceptualHashes;

internal sealed class PerceptualHashesRepository(DataConnection db)
    : BaseRepository<PerceptualImageHash, string>(db), IPerceptualHashesRepository
{
    public override Task<Guid[]> Search(string algorithmKey, CancellationToken cancellationToken = default)
    {
        return Table
            .Where(x => x.AlgorithmKey == algorithmKey)
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);
    }

    public async Task<PerceptualImageHash[]> GetForFiles(IEnumerable<Guid> fileIds, CancellationToken cancellationToken)
    {
        var result = new List<PerceptualImageHash>();

        foreach (var chunk in fileIds.Chunk(500))
        {
            var items = await Table
                .Where(x => chunk.Contains(x.Id))
                .ToArrayAsync(cancellationToken);

            result.AddRange(items);
        }

        return [.. result];
    }

    public async Task Save(PerceptualImageHash hash, CancellationToken cancellationToken) =>
        await Db.InsertOrReplaceAsync(hash, token: cancellationToken);
}
