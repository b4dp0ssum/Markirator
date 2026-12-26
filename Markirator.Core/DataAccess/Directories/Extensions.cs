using DirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;

namespace Markirator.Core.DataAccess.Directories;

internal static class Extensions
{
    public static async Task<DirectoryInfo[]> GetAllByGalleryId(this IDirectoriesRepository repo, Guid galleryId)
    {
        var queryParams = new DirectoriesQueryParams(GalleryIds: [galleryId]);
        var ids = await repo.Search(queryParams);
        return await repo.GetAll(ids);
    }

    public static async Task<DirectoryInfo> GetOrCreateDirectoryInfo(
        this IDirectoriesRepository repo,
        Guid galleryId,
        string path)
    {
        var directoryInfo = await repo.GetDirectoryInfo(galleryId, path);

        if (directoryInfo is null)
        {
            directoryInfo = DirectoryInfo.BuildNew(galleryId, path);
            await repo.CreateOrUpdate(directoryInfo);
        }

        return directoryInfo;
    }

    public static async Task<DirectoryInfo?> GetDirectoryInfo(
        this IDirectoriesRepository repo,
        Guid galleryId,
        string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;

        var id = await repo.GetDirectoryInfoId(galleryId, path);

        if (id is null)
            return null;

        var results = await repo.GetAll([id!.Value]);

        return results.FirstOrDefault();
    }

    public static async Task<Guid?> GetDirectoryInfoId(
        this IDirectoriesRepository repo,
        Guid galleryId,
        string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;

        var queryParams = new DirectoriesQueryParams([galleryId], path, 1);
        var ids = await repo.Search(queryParams);

        return ids.Length == 0 ? null : ids.First();
    }
}
