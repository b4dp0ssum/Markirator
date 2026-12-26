using LinqToDB;
using LinqToDB.Async;
using LinqToDB.Data;
using Markirator.Core.DataAccess.Abstractions;
using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.DataAccess.Galleries;

internal class GalleriesRepository(DataConnection db) :
    BaseRepository<Gallery, EmptyQueryParams>(db),
    IGalleriesRepository
{
    public override Task<Guid[]> Search(EmptyQueryParams queryParams, CancellationToken cancellationToken = default)
    {
        // There are no gallery filter criteria: <see cref="EmptyQueryParams"/> is empty,
        // so the search returns IDs of all galleries.

        return this.Table
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);
    }
}
