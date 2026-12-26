using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.DataAccess.FileAttributes;

internal static class Extensions
{
    public static async Task<FileAttribute?> TryGetByNameAndValue(this IFileAttributesRepository repo, Guid fileInfoId, string name, string value)
    {
        var queryParams = new FileAttributesQueryParams([fileInfoId], name, value);
        var ids = await repo.Search(queryParams);
        var results = await repo.GetAll(ids);
        return results?.FirstOrDefault();
    }

    public static async Task<FileAttribute[]> GetAllByNameForFile(this IFileAttributesRepository repo, Guid fileInfoId, string name)
    {
        var queryParams = new FileAttributesQueryParams([fileInfoId], name);
        var ids = await repo.Search(queryParams);
        return await repo.GetAll(ids);
    }

    public static async Task<FileAttribute[]> GetAllByFileInfoId(this IFileAttributesRepository repo, Guid fileInfoId)
    {
        var queryParams = new FileAttributesQueryParams([fileInfoId], null);
        var ids = await repo.Search(queryParams);
        return await repo.GetAll(ids);
    }

    public static async Task<FileAttribute[]> GetAllByFileInfoIds(this IFileAttributesRepository repo, Guid[] fileInfoIds)
    {
        var queryParams = new FileAttributesQueryParams(fileInfoIds, null);
        var ids = await repo.Search(queryParams);
        return await repo.GetAll(ids);
    }

    public static Task<int> DeleteAllByFileInfoId(this IFileAttributesRepository repo, Guid fileInfoId)
    {
        return repo.DeleteAllByFileInfoIds([fileInfoId]);
    }

    public static async Task<int> DeleteAllByFileInfoIds(this IFileAttributesRepository repo, Guid[] fileInfoIds)
    {
        var queryParams = new FileAttributesQueryParams(fileInfoIds, null);
        var ids = await repo.Search(queryParams);
        return await repo.DeleteAll(ids);
    }
}