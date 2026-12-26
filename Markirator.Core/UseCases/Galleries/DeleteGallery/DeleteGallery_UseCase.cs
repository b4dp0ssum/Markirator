using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.DataAccess.Galleries;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.DescriptionCleanup;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Galleries.DeleteGallery;

internal class DeleteGallery_UseCase(
    IGalleriesRepository galleriesRepo,
    IDirectoriesRepository directoriesRepository,
    IFilesRepository filesRepository,
    IFileAttributesRepository fileAttributesRepository,
    DataAccess.Sets.ISetsRepository setsRepository,
    IDescriptionCleaner descriptionCleaner,
    ILogger<DeleteGallery_UseCase> logger)
    : BaseUseCase<DeleteGallery_CaseRequest, EmptyResponse>(logger), IDeleteGallery_UseCase
{
    /// <summary>
    /// ID batch size per database query
    /// </summary>
    private const int ChunkSize = 500;

    protected override async Task<EmptyResponse> ExecuteCore(DeleteGallery_CaseRequest @params, CancellationToken cancellationToken)
    {
        // Find all directories belonging to the selected gallery
        var queryParams = new DirectoriesQueryParams([@params.GalleryId]);
        var directoriesIds = await directoriesRepository.Search(queryParams);

        // Delete files and attributes in batches: IDs are passed to SQL as a list,
        // and a single query would become too large for a big gallery
        foreach (var directoryIdsChunk in directoriesIds.Chunk(ChunkSize))
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Find all FileInfo records belonging to this batch of directories.
            // Full paths are required to clean up descriptions in the vector store
            var fileInfos = await filesRepository.GetAllByDirectoryIds(directoryIdsChunk);

            foreach (var fileInfosChunk in fileInfos.Chunk(ChunkSize))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var fileInfoIdsChunk = fileInfosChunk.Select(x => x.Id).ToArray();

                await fileAttributesRepository.DeleteAllByFileInfoIds(fileInfoIdsChunk);
                await filesRepository.DeleteAll(fileInfoIdsChunk);
                await descriptionCleaner.Remove(fileInfosChunk.Select(x => x.FilePath), cancellationToken);
            }
        }

        foreach (var directoryIdsChunk in directoriesIds.Chunk(ChunkSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await directoriesRepository.DeleteAll(directoryIdsChunk);
        }

        await setsRepository.DeleteForGallery(@params.GalleryId, cancellationToken);
        await galleriesRepo.Delete(@params.GalleryId);

        return new EmptyResponse();
    }
}
