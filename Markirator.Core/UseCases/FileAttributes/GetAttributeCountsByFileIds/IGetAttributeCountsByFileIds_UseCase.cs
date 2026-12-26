using Markirator.Core.UseCases.Common;

namespace Markirator.Core.UseCases.FileAttributes.GetAttributeCountsByFileIds;

internal interface IGetAttributeCountsByFileIds_UseCase
    : IUseCase<GetAttributeCountsByFileIds_Params, Dictionary<Guid, int>>
{
}
