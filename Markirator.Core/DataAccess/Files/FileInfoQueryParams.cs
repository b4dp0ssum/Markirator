namespace Markirator.Core.DataAccess.Files;

internal record FileInfoQueryParams(
    IEnumerable<Guid>? DirectoryIds,
    IEnumerable<string>? FilePaths = null);
