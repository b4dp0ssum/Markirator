using Grpc.Core;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.SearchHits;
using Markirator.Core.VectorStore;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Complex.SearchByDescription;

internal class SearchByDescription_UseCase(
    IDescriptionVectorStore vectorStore,
    ISearchHitsMapper hitsMapper,
    ISearchScopeResolver scopeResolver,
    ILogger<SearchByDescription_UseCase> logger)
    : BaseUseCase<SearchByDescription_Params, FileSearchHit[]>(logger), ISearchByDescription_UseCase
{
    protected override async Task<FileSearchHit[]> ExecuteCore(
        SearchByDescription_Params request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
            return [];

        try
        {
            var filePaths = await scopeResolver.ResolveFilePaths(
                request.GalleryId,
                request.DirectoryId,
                cancellationToken,
                includeSubdirectories: request.IncludeSubdirectories);
            if (filePaths is { Length: 0 })
                return [];

            await vectorStore.EnsureCollection(cancellationToken);

            var records = await vectorStore.SearchByText(
                request.Query,
                request.ScoreThreshold,
                filePaths,
                cancellationToken);

            return await hitsMapper.Map(records);
        }
        catch (RpcException ex) when (
            !cancellationToken.IsCancellationRequested &&
            ex.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded)
        {
            throw new QdrantUnavailableException(ex);
        }
    }
}
