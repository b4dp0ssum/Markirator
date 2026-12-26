using Markirator.Core.UseCases.Common;

namespace Markirator.Core.UseCases.Files.GetTaggedFileCountsByDirectoryIds;

internal interface IGetTaggedFileCountsByDirectoryIds_UseCase
    : IUseCase<GetTaggedFileCountsByDirectoryIds_Params, Dictionary<Guid, int>>
{
}
