using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.UseCases.Common;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.FileAttributes.DeleteFileAttributesByIds;

internal class DeleteFileAttributesByIds_UseCase(
    IFileAttributesRepository repo,
    ILogger<DeleteFileAttributesByIds_UseCase> logger)
    : BaseUseCase<DeleteFileAttributesByIds_Params, EmptyResponse>(logger), IDeleteFileAttributesByIds_UseCase
{
    protected override async Task<EmptyResponse> ExecuteCore(DeleteFileAttributesByIds_Params @params, CancellationToken cancellationToken)
    {
        await repo.DeleteAll(@params.FileAttributeIds);
        return new EmptyResponse();
    }
}