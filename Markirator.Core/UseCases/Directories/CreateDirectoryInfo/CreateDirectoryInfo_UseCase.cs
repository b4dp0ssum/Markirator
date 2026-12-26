using Markirator.Core.DataAccess.Directories;
using Markirator.Core.UseCases.Common;
using Microsoft.Extensions.Logging;
using DirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;

namespace Markirator.Core.UseCases.Directories.CreateDirectoryInfo;

internal class CreateDirectoryInfo_UseCase(
    IDirectoriesRepository repo,
    ILogger<CreateDirectoryInfo_UseCase> logger)
    : BaseUseCase<CreateDirectoryInfo_Params, DirectoryInfo>(logger), ICreateDirectoryInfo_UseCase
{
    protected override async Task<DirectoryInfo> ExecuteCore(CreateDirectoryInfo_Params request, CancellationToken cancellationToken)
    {
        var entity = DirectoryInfo.BuildNew(request.GalleryId, request.DirectoryPath);
        await repo.CreateOrUpdate(entity);

        return entity;
    }
}