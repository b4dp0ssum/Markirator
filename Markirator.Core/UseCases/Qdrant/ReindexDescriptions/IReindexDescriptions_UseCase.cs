using Markirator.Core.UseCases.Common;
using Markirator.Core.VectorStore.Model;

namespace Markirator.Core.UseCases.Qdrant.ReindexDescriptions;

internal interface IReindexDescriptions_UseCase
    : IUseCase<ReindexDescriptions_Params, ReindexDescriptionsResult>
{
}
