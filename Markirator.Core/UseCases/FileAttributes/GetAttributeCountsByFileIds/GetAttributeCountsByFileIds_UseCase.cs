using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.UseCases.Common;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.FileAttributes.GetAttributeCountsByFileIds;

internal class GetAttributeCountsByFileIds_UseCase(
    IFileAttributesRepository repo,
    ILogger<GetAttributeCountsByFileIds_UseCase> logger)
    : BaseUseCase<GetAttributeCountsByFileIds_Params, Dictionary<Guid, int>>(logger), IGetAttributeCountsByFileIds_UseCase
{
    protected override async Task<Dictionary<Guid, int>> ExecuteCore(GetAttributeCountsByFileIds_Params @params, CancellationToken cancellationToken)
    {
        var attributes = await repo.GetAllByFileInfoIds(@params.FileIds);
        return attributes
            .GroupBy(a => a.FileInfoId)
            .ToDictionary(g => g.Key, g => g.Count());
    }
}
