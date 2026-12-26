using Markirator.Core.UseCases.Complex.ReindexPath;

namespace Markirator.Core.UseCases.Galleries.CreateOrUpdateGallery;

public record CreateOrUpdateGallery_Params(
    Guid? Id,
    string Name,
    string? Regex,
    string RootPath,
    IProgress<ReindexProgress>? Progress = null);
