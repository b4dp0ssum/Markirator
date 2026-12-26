using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.DataAccess.Galleries;
using Markirator.Core.FileSystem;

namespace Markirator.Core.UseCases.Tools.SearchHits;

internal sealed class SearchScopeResolver(
    IDirectoriesRepository directoriesRepository,
    IFilesRepository filesRepository,
    IGalleriesRepository galleriesRepository) : ISearchScopeResolver
{
    public async Task<string[]?> ResolveFilePaths(
        Guid? galleryId,
        Guid? directoryId,
        CancellationToken cancellationToken,
        bool includeSubdirectories = true)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string? root = null;
        if (directoryId is { } id)
        {
            var directories = await directoriesRepository.GetAll([id]);
            var directory = directories.SingleOrDefault();
            if (directory == null || (galleryId != null && galleryId != directory.GalleryId))
                return [];

            galleryId = directory.GalleryId;
            root = DirectoryPath.Normalize(directory.Path);
        }

        // Null preserves the unscoped contract for callers outside the file-search UI.
        // An explicitly requested but empty/missing scope must never become global.
        if (galleryId == null)
            return null;

        if (root == null && !includeSubdirectories)
        {
            var galleries = await galleriesRepository.GetAll([galleryId.Value]);
            var gallery = galleries.SingleOrDefault();
            if (gallery == null)
                return [];

            root = DirectoryPath.Normalize(gallery.RootPath);
        }

        var directoryIds = await directoriesRepository.Search(
            new DirectoriesQueryParams([galleryId.Value]),
            cancellationToken);

        if (root != null)
        {
            var directories = await directoriesRepository.GetAll(directoryIds);
            var prefix = DirectoryPath.ChildPrefix(root);
            directoryIds = directories
                .Where(directory =>
                {
                    var path = DirectoryPath.Normalize(directory.Path);
                    return path.Equals(root, StringComparison.OrdinalIgnoreCase)
                        || (includeSubdirectories && path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
                })
                .Select(directory => directory.Id)
                .ToArray();
        }

        if (directoryIds.Length == 0)
            return [];

        var fileIds = await filesRepository.Search(new FileInfoQueryParams(directoryIds), cancellationToken);
        if (fileIds.Length == 0)
            return [];

        var files = await filesRepository.GetAll(fileIds);
        cancellationToken.ThrowIfCancellationRequested();

        return files
            .Select(file => file.FilePath)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }
}
