using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.DescriptionCleanup;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Files.DeleteFilesByIds;

internal class DeleteFilesByIds_UseCase(
    IFilesRepository filesRepository,
    IFileAttributesRepository fileAttributesRepository,
    IDescriptionCleaner descriptionCleaner,
    ILogger<DeleteFilesByIds_UseCase> logger)
    : BaseUseCase<DeleteFilesByIds_Params, EmptyResponse>(logger), IDeleteFilesByIds_UseCase
{
    protected override async Task<EmptyResponse> ExecuteCore(DeleteFilesByIds_Params @params, CancellationToken cancellationToken)
    {
        // Retrieve paths before deletion: vector store points are addressed by file path
        var files = await filesRepository.GetAll(@params.FileIds);

        await fileAttributesRepository.DeleteAllByFileInfoIds(@params.FileIds);
        await filesRepository.DeleteAll(@params.FileIds);

        await descriptionCleaner.Remove(files.Select(x => x.FilePath), cancellationToken);

        return new EmptyResponse();
    }
}
