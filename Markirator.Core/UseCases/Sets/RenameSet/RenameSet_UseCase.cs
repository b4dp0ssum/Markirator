using Markirator.Core.DataAccess.Sets;
using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.UseCases.Sets.RenameSet;

internal sealed class RenameSet_UseCase(ISetsRepository repository) : IRenameSet_UseCase
{
    public Task<ImageSet> Execute(RenameSet_Params request, CancellationToken cancellationToken) =>
        repository.Rename(request.GalleryId, request.SetId, request.Name, cancellationToken);
}
