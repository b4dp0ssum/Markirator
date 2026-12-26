using Markirator.Core.DataAccess.Abstractions;
using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.DataAccess.FileAttributes;

internal interface IFileAttributesRepository
    : IRepository<FileAttribute, FileAttributesQueryParams>
{
    Task<int> ImportXnViewAttributes(
        IReadOnlyCollection<XnViewFileAttributes> files,
        bool updateExisting,
        CancellationToken cancellationToken);

    Task<int> AddMissing(Guid[] fileIds, IReadOnlyCollection<FileAttribute> attributes, CancellationToken cancellationToken);

    Task<int> CopyMissing(Guid sourceFileId, Guid targetFileId, CancellationToken cancellationToken);
    /// <summary>
    /// All unique attribute values, sorted alphabetically.
    /// Attributes whose names appear in <paramref name="excludedNames"/> are excluded.
    /// </summary>
    Task<string[]> GetDistinctValues(IEnumerable<string> excludedNames);

    /// <summary>
    /// IDs of files with an attribute matching this value (case-insensitive).
    /// Attributes whose names appear in <paramref name="excludedNames"/> are ignored.
    /// </summary>
    Task<Guid[]> GetFileIdsByValue(string value, IEnumerable<string> excludedNames);

    /// <summary>Files matching the specified attribute name and optional value (case-insensitive).</summary>
    Task<Guid[]> GetFileIdsByName(string name, string? value, CancellationToken cancellationToken);
}
