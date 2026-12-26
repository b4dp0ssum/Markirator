namespace Markirator.Core.UseCases.Complex.GroupImagesPerceptualHash;

public sealed record GroupImagesPerceptualHash_Params(
    Guid? GalleryId,
    Guid? DirectoryId,
    int MaxDistance = 6,
    bool Recompute = false,
    IProgress<float>? Progress = null);
