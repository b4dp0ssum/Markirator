using Markirator.Core.DataAccess.Sets;
using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.UseCases.Sets.DuplicateSet;

internal sealed class DuplicateSet_UseCase(ISetsRepository repository) : IDuplicateSet_UseCase
{
    public Task<ImageSet> Execute(DuplicateSet_Params request, CancellationToken cancellationToken) =>
        repository.Duplicate(request.GalleryId, request.SetId, cancellationToken);
}
