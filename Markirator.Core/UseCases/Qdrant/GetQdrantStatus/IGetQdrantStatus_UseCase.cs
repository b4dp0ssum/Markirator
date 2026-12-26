using Markirator.Core.UseCases.Common;
using Markirator.Core.VectorStore.Model;

namespace Markirator.Core.UseCases.Qdrant.GetQdrantStatus;

internal interface IGetQdrantStatus_UseCase : IUseCase<EmptyParams, QdrantServerStatus>
{
}
