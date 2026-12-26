namespace Markirator.Core.DataAccess.FileAttributes;

internal record XnViewFileAttributes(
    Guid FileId,
    string[]? Categories,
    int? Rating);
