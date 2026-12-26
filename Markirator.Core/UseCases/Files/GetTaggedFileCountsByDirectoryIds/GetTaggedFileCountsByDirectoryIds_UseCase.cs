using Markirator.Core.DataAccess.Files;
using Markirator.Core.UseCases.Common;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Files.GetTaggedFileCountsByDirectoryIds;

internal class GetTaggedFileCountsByDirectoryIds_UseCase(
    IFilesRepository repo,
    ILogger<GetTaggedFileCountsByDirectoryIds_UseCase> logger)
    : BaseUseCase<GetTaggedFileCountsByDirectoryIds_Params, Dictionary<Guid, int>>(logger), IGetTaggedFileCountsByDirectoryIds_UseCase
{
    protected override Task<Dictionary<Guid, int>> ExecuteCore(GetTaggedFileCountsByDirectoryIds_Params @params, CancellationToken cancellationToken)
    {
        return repo.GetTaggedCountsByDirectoryIds(@params.DirectoryIds);
    }
}
