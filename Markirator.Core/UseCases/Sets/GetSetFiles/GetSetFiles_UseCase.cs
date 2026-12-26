using Markirator.Core.DataAccess.Sets;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Sets.GetSetFiles;

internal sealed class GetSetFiles_UseCase(ISetsRepository repository) : IGetSetFiles_UseCase
{
    public Task<FileInfo[]> Execute(GetSetFiles_Params request, CancellationToken cancellationToken) =>
        repository.GetFiles(request.GalleryId, request.SetId, cancellationToken);
}
