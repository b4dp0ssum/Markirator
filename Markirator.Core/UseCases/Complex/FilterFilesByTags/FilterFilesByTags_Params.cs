namespace Markirator.Core.UseCases.Complex.FilterFilesByTags;

/// <param name="Tags">Tags that must all be present on a file (AND)</param>
/// <param name="Expression">Logical expression; if specified, used instead of Tags</param>
/// <param name="IncludeSubdirectories">Include subdirectories; otherwise, only the current folder or gallery root</param>
public record FilterFilesByTags_Params(
    string[] Tags,
    string? Expression = null,
    Guid? GalleryId = null,
    Guid? DirectoryId = null,
    bool IncludeSubdirectories = true);
