using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.DataAccess.Files;

internal static class Extensions
{
    public static async Task<FileInfo[]> GetAllByDirectoryIds(this IFilesRepository repo, IEnumerable<Guid> directoryIds)
    {
        var queryParams = new FileInfoQueryParams(directoryIds);
        var ids = await repo.Search(queryParams);
        return await repo.GetAll(ids);
    }

    public static async Task<FileInfo[]> GetAllByFilePaths(this IFilesRepository repo, IEnumerable<string> filePaths)
    {
        var paths = filePaths.ToArray();

        if (paths.Length == 0)
            return [];

        var queryParams = new FileInfoQueryParams(null, paths);
        var ids = await repo.Search(queryParams);
        return await repo.GetAll(ids);
    }

    public static async Task<FileInfo[]> GetAllByDirectoryId(this IFilesRepository repo, Guid directoryId)
    {
        var queryParams = new FileInfoQueryParams(DirectoryIds: [directoryId]);
        var ids = await repo.Search(queryParams);
        return await repo.GetAll(ids);
    }
}