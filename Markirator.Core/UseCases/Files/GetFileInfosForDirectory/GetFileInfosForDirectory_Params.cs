namespace Markirator.Core.UseCases.Files.GetFileInfosForDirectory;

public record GetFileInfosForDirectory_Params(
    Guid? GalleryId,
    Guid? DirectoryId,
    string GalleryRootPath);
