using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Common;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.FileAttributes.GetFileAttributes;

internal class GetFileAttributes_UseCase(
    IFileAttributesRepository repo,
    ILogger<GetFileAttributes_UseCase> logger)
    : BaseUseCase<GetFileAttributes_Params, FileAttribute[]>(logger), IGetFileAttributes_UseCase
{
    protected override async Task<FileAttribute[]> ExecuteCore(GetFileAttributes_Params @params, CancellationToken cancellationToken)
    {
        return await repo.GetAllByFileInfoId(@params.FileInfoId);
    }
}