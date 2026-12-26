using Markirator.Core.UseCases.Common;

namespace Markirator.Core.UseCases.Complex.SearchByDescription;

internal interface ISearchByDescription_UseCase
    : IUseCase<SearchByDescription_Params, FileSearchHit[]>
{
}
