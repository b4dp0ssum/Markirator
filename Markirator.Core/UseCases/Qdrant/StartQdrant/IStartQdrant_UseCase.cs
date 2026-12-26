using Markirator.Core.UseCases.Common;
using Markirator.Core.VectorStore.Model;

namespace Markirator.Core.UseCases.Qdrant.StartQdrant;

internal interface IStartQdrant_UseCase : IUseCase<EmptyParams, QdrantStartResult>
{
}
