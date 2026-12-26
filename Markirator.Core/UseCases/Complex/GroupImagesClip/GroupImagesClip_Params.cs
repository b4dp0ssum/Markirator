namespace Markirator.Core.UseCases.Complex.GroupImagesClip;

public sealed record GroupImagesClip_Params(
    Guid? GalleryId,
    Guid? DirectoryId,
    string ModelPath,
    int GroupCount = 10,
    bool Recompute = false,
    IProgress<float>? Progress = null,
    bool Automatic = true,
    int MinimumGroupSize = 5);
