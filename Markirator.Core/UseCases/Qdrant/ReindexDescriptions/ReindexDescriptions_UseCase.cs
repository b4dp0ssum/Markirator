using Markirator.Core.UseCases.Common;
using Markirator.Core.VectorStore;
using Markirator.Core.VectorStore.Model;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Qdrant.ReindexDescriptions;

/// <summary>
/// Recalculates description embeddings using the current schema: changing the embedding model or
/// task prefix makes old vectors incompatible with new ones, producing inaccurate search results.
/// Does not call the vision model: descriptions and faces are already stored in the collection.
/// </summary>
internal class ReindexDescriptions_UseCase(
    IDescriptionVectorStore vectorStore,
    ILogger<ReindexDescriptions_UseCase> logger)
    : BaseUseCase<ReindexDescriptions_Params, ReindexDescriptionsResult>(logger),
      IReindexDescriptions_UseCase
{
    protected override async Task<ReindexDescriptionsResult> ExecuteCore(
        ReindexDescriptions_Params request,
        CancellationToken cancellationToken)
    {
        await vectorStore.EnsureCollection(cancellationToken);

        return await vectorStore.ReindexOutdated(request.Progress, cancellationToken);
    }
}
