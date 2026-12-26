namespace Markirator.Core.UseCases.Complex.SearchByDescription;

/// <param name="Query">Natural language text query</param>
/// <param name="ScoreThreshold">Minimum result relevance score</param>
/// <param name="IncludeSubdirectories">Include subdirectories; otherwise, only the current folder or gallery root</param>
public record SearchByDescription_Params(
    string Query,
    float? ScoreThreshold,
    Guid? GalleryId = null,
    Guid? DirectoryId = null,
    bool IncludeSubdirectories = true);
