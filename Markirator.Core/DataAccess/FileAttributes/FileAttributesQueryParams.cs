namespace Markirator.Core.DataAccess.FileAttributes;

internal record FileAttributesQueryParams(
    Guid[]? FileInfoIds,
    string? Name,
    string? Value = null);
