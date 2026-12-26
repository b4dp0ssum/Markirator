using Markirator.Core.UseCases.Common;
using Markirator.Core.VectorStore;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Qdrant.CountOutdatedDescriptions;

/// <summary>
/// Number of descriptions embedded using the old schema. While any remain,
/// search compares vectors from different spaces, so expose the count in the UI.
/// </summary>
internal class CountOutdatedDescriptions_UseCase(
    IDescriptionVectorStore vectorStore,
    ILogger<CountOutdatedDescriptions_UseCase> logger)
    : BaseUseCase<EmptyParams, long>(logger), ICountOutdatedDescriptions_UseCase
{
    protected override async Task<long> ExecuteCore(
        EmptyParams @params,
        CancellationToken cancellationToken)
    {
        await vectorStore.EnsureCollection(cancellationToken);

        return await vectorStore.CountOutdated(cancellationToken);
    }
}
