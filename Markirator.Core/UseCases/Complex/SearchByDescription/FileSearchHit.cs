using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Complex.SearchByDescription;

/// <summary>
/// A file found by search. <see cref="FileInfo"/> is populated if the file belongs
/// to a gallery; it is null for files outside galleries.
/// </summary>
/// <param name="FilePath">Full path to the file</param>
/// <param name="Description">Description used to find the file</param>
/// <param name="Score">Relevance score</param>
/// <param name="FileInfo">File record in the Markirator database</param>
public record FileSearchHit(
    string FilePath,
    string Description,
    float Score,
    FileInfo? FileInfo);
