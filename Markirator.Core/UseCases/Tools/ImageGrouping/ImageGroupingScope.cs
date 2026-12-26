using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.FileSystem;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Tools.ImageGrouping;

internal static class ImageGroupingScope
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp"
    };

    public static bool IsImage(string filePath) => ImageExtensions.Contains(Path.GetExtension(filePath));

    public static async Task<FileInfo[]> CollectFiles(
        Guid? galleryId, Guid? directoryId, IDirectoriesRepository directories, IFilesRepository files,
        CancellationToken cancellationToken)
    {
        if ((galleryId is null) == (directoryId is null))
            throw new ArgumentException("Select exactly one gallery or directory.");
        cancellationToken.ThrowIfCancellationRequested();
        string? root = null;
        if (directoryId is { } id)
        {
            var directory = (await directories.GetAll([id])).SingleOrDefault()
                ?? throw new InvalidOperationException("The selected directory no longer exists.");
            galleryId = directory.GalleryId;
            root = DirectoryPath.Normalize(directory.Path);
        }
        var ids = await directories.Search(new DirectoriesQueryParams([galleryId!.Value]));
        if (root is not null)
        {
            var prefix = DirectoryPath.ChildPrefix(root);
            var entries = await directories.GetAll(ids);
            ids = entries.Where(x =>
            {
                var path = DirectoryPath.Normalize(x.Path);
                return path.Equals(root, StringComparison.OrdinalIgnoreCase)
                    || path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
            }).Select(x => x.Id).ToArray();
        }
        cancellationToken.ThrowIfCancellationRequested();
        return await files.GetAllByDirectoryIds(ids);
    }
}
