using Markirator.Core.DataAccess.Sets;
using Markirator.Core.UseCases.Common;

namespace Markirator.Core.UseCases.Sets.DeleteSet;

internal sealed class DeleteSet_UseCase(ISetsRepository repository) : IDeleteSet_UseCase
{
    public async Task<EmptyResponse> Execute(DeleteSet_Params request, CancellationToken cancellationToken)
    {
        await repository.DeleteBranch(request.GalleryId, request.SetId, cancellationToken);
        return new EmptyResponse();
    }
}
