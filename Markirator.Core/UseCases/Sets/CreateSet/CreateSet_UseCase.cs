using Markirator.Core.DataAccess.Sets;
using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.UseCases.Sets.CreateSet;

internal sealed class CreateSet_UseCase(ISetsRepository repository) : ICreateSet_UseCase
{
    public Task<ImageSet> Execute(CreateSet_Params request, CancellationToken cancellationToken) =>
        repository.Create(request.GalleryId, request.ParentId, request.Name, cancellationToken);
}
