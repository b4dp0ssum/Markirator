using Markirator.Core.DataAccess.Directories;
using Markirator.Core.UseCases.Common;
using Microsoft.Extensions.Logging;
using DirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;

namespace Markirator.Core.UseCases.Directories.GetDirectoriesForGallery;

internal class GetDirectoriesForGallery_UseCase(
    IDirectoriesRepository repo,
    ILogger<GetDirectoriesForGallery_UseCase> logger)
    : BaseUseCase<GetDirectoriesForGallery_Params, DirectoryInfo[]>(logger), IGetDirectoriesForGallery_UseCase
{
    protected override async Task<DirectoryInfo[]> ExecuteCore(GetDirectoriesForGallery_Params @params, CancellationToken cancellationToken)
    {
        return await repo.GetAllByGalleryId(@params.GalleryId);
    }
}
