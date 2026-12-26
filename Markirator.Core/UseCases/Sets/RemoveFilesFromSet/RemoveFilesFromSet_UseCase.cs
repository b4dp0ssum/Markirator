using Markirator.Core.DataAccess.Sets;
using Markirator.Core.UseCases.Common;

namespace Markirator.Core.UseCases.Sets.RemoveFilesFromSet;

internal sealed class RemoveFilesFromSet_UseCase(ISetsRepository repository) : IRemoveFilesFromSet_UseCase
{
    public async Task<EmptyResponse> Execute(RemoveFilesFromSet_Params request, CancellationToken cancellationToken)
    {
        await repository.RemoveFiles(
            request.GalleryId,
            request.SetId,
            request.FileIds,
            cancellationToken);

        return new EmptyResponse();
    }
}
