using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Common;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.FileAttributes.CreateOrUpdateFileAttribute;

internal class CreateOrUpdateFileAttribute_UseCase(
    IFileAttributesRepository repo,
    ILogger<CreateOrUpdateFileAttribute_UseCase> logger)
    : BaseUseCase<CreateOrUpdateFileAttribute_Params, FileAttribute>(logger), ICreateOrUpdateFileAttribute_UseCase
{
    protected override async Task<FileAttribute> ExecuteCore(CreateOrUpdateFileAttribute_Params request, CancellationToken cancellationToken)
    {
        var fileAttribute = FileAttribute.Build(
            request.Id,
            request.FileInfoId,
            request.Name,
            request.Value);

        await repo.CreateOrUpdate(fileAttribute);

        return fileAttribute;
    }
}