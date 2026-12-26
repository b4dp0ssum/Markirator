using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Complex.SearchByDescription;

namespace Markirator.Core.UseCases.Complex.SearchByFace;

internal interface ISearchByFace_UseCase : IUseCase<SearchByFace_Params, FileSearchHit[]>
{
}
