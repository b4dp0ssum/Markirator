namespace Markirator.Core.UseCases.Complex.ReindexPath;

public record ReindexPath_Request(
    Guid GalleryId,
    string RootPath,
    string? GalleryRegex,
    IProgress<ReindexProgress>? Progress = null,
    ReindexStrategy Strategy = ReindexStrategy.Soft);
