using Markirator.Core.UseCases.Common;

namespace Markirator.Core.UseCases.Qdrant.CountOutdatedDescriptions;

internal interface ICountOutdatedDescriptions_UseCase : IUseCase<EmptyParams, long>
{
}
