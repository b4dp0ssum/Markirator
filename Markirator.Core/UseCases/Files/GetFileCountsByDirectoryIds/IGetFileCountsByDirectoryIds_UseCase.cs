using Markirator.Core.UseCases.Common;

namespace Markirator.Core.UseCases.Files.GetFileCountsByDirectoryIds;

internal interface IGetFileCountsByDirectoryIds_UseCase
    : IUseCase<GetFileCountsByDirectoryIds_Params, Dictionary<Guid, int>>
{
}
