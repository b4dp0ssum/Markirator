using Markirator.Core.DataAccess.Files;
using Markirator.Core.UseCases.Common;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Files.GetFileCountsByDirectoryIds;

internal class GetFileCountsByDirectoryIds_UseCase(
    IFilesRepository repo,
    ILogger<GetFileCountsByDirectoryIds_UseCase> logger)
    : BaseUseCase<GetFileCountsByDirectoryIds_Params, Dictionary<Guid, int>>(logger), IGetFileCountsByDirectoryIds_UseCase
{
    protected override Task<Dictionary<Guid, int>> ExecuteCore(GetFileCountsByDirectoryIds_Params @params, CancellationToken cancellationToken)
    {
        return repo.GetCountsByDirectoryIds(@params.DirectoryIds);
    }
}
