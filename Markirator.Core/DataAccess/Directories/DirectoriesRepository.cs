using LinqToDB;
using LinqToDB.Async;
using LinqToDB.Data;
using Markirator.Core.DataAccess.Abstractions;
using DirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;

namespace Markirator.Core.DataAccess.Directories;

internal class DirectoriesRepository(DataConnection db) :
    BaseRepository<DirectoryInfo, DirectoriesQueryParams>(db),
    IDirectoriesRepository
{
    public override Task<Guid[]> Search(DirectoriesQueryParams queryParams, CancellationToken cancellationToken = default)
    {
        IQueryable<DirectoryInfo> query = this.Table;

        if (queryParams.GalleryIds is not null)
            query = query.Where(x => queryParams.GalleryIds.Contains(x.GalleryId));

        if (queryParams.Path is not null)
            query = query.Where(x => x.Path == queryParams.Path);

        if (queryParams.MaxCount is not null)
        {
            query = query.Take(queryParams.MaxCount.Value);
        }

        return query
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);
    }
}
