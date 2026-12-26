using Markirator.Core.DataAccess.Sets;
using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.UseCases.Sets.GetSets;

internal sealed class GetSets_UseCase(ISetsRepository repository) : IGetSets_UseCase
{
    public Task<ImageSet[]> Execute(GetSets_Params request, CancellationToken cancellationToken) =>
        repository.GetForGallery(request.GalleryId, cancellationToken);
}
