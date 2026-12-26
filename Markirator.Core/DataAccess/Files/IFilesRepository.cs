using Markirator.Core.DataAccess.Abstractions;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.DataAccess.Files;

internal interface IFilesRepository : IRepository<FileInfo, FileInfoQueryParams>
{
    Task UpdateHashes(IEnumerable<FileInfo> files, CancellationToken cancellationToken);
    Task<Dictionary<Guid, int>> GetCountsByDirectoryIds(IEnumerable<Guid> directoryIds);
    Task<Dictionary<Guid, int>> GetTaggedCountsByDirectoryIds(IEnumerable<Guid> directoryIds);
}
