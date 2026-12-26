namespace Markirator.Core.UseCases.Tools.SearchHits;

internal interface ISearchScopeResolver
{
    Task<string[]?> ResolveFilePaths(
        Guid? galleryId,
        Guid? directoryId,
        CancellationToken cancellationToken,
        bool includeSubdirectories = true);
}
