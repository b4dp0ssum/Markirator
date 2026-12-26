using Markirator.Core.DataAccess.Sets;
using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.UseCases.Sets.MoveSet;

internal sealed class MoveSet_UseCase(ISetsRepository repository) : IMoveSet_UseCase
{
    public Task<ImageSet> Execute(MoveSet_Params request, CancellationToken cancellationToken) =>
        repository.Move(request.GalleryId, request.SetId, request.ParentId, cancellationToken);
}
