namespace Markirator.Core.UseCases.Complex.SearchByFace;

/// <param name="ImagePath">Photo containing the face (or faces) to find</param>
/// <param name="ScoreThreshold">Minimum result relevance score</param>
/// <param name="IncludeSubdirectories">Include subdirectories; otherwise, only the current folder or gallery root</param>
public record SearchByFace_Params(
    string ImagePath,
    float? ScoreThreshold,
    Guid? GalleryId = null,
    Guid? DirectoryId = null,
    bool IncludeSubdirectories = true);
