namespace Markirator.Core.DataAccess.Directories;

internal record DirectoriesQueryParams(
    IEnumerable<Guid>? GalleryIds = null,
    string? Path = null,
    int? MaxCount = null);