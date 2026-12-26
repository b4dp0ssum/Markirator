using Markirator.Core.DataAccess.Sets;
using Markirator.Core.UseCases.Common;

namespace Markirator.Core.UseCases.Sets.AddFilesToSet;

internal sealed class AddFilesToSet_UseCase(ISetsRepository repository) : IAddFilesToSet_UseCase
{
    public async Task<EmptyResponse> Execute(AddFilesToSet_Params request, CancellationToken cancellationToken)
    {
        await repository.AddFiles(request.GalleryId, request.SetId, request.FileIds, cancellationToken);
        return new EmptyResponse();
    }
}
