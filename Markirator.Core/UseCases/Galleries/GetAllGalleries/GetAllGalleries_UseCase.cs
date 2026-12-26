using Markirator.Core.DataAccess.Galleries;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Common;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Galleries.GetAllGalleries;

internal class GetAllGalleries_UseCase(
    IGalleriesRepository galleriesRepo,
    ILogger<GetAllGalleries_UseCase> logger)
    : BaseUseCase<EmptyParams, Gallery[]>(logger), IGetAllGalleries_UseCase
{
    protected override async Task<Gallery[]> ExecuteCore(EmptyParams @params, CancellationToken cancellationToken)
    {
        return await galleriesRepo.GetAll();
    }
}
