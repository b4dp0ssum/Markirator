using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.FileSystem;
using Markirator.Core.UseCases.Common;
using Microsoft.Extensions.Logging;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Files.GetFileInfosForDirectory;

internal class GetFileInfosForDirectory_UseCase : BaseUseCase<GetFileInfosForDirectory_Params, FileInfo[]>, IGetFileInfosForDirectory_UseCase
{
    private readonly IDirectoriesRepository _directoriesRepository;
    private readonly IFilesRepository _filesRepository;

    public GetFileInfosForDirectory_UseCase(
        IDirectoriesRepository directoriesRepository,
        IFilesRepository filesRepository,
        ILogger<GetFileInfosForDirectory_UseCase> logger) : base(logger)
    {
        _directoriesRepository = directoriesRepository;
        _filesRepository = filesRepository;
    }

    protected override async Task<FileInfo[]> ExecuteCore(GetFileInfosForDirectory_Params @params, CancellationToken cancellationToken)
    {
        Guid? directoryInfoId = @params.DirectoryId;

        if (directoryInfoId is null)
        {
            if (@params.GalleryId is null)
            {
                Logger.LogWarning("GetFileInfosForDirectory called with no DirectoryId and no GalleryId");
                return [];
            }

            // Galleries created before normalization store the root with a trailing slash
            directoryInfoId = await _directoriesRepository.GetDirectoryInfoId(
                @params.GalleryId!.Value,
                DirectoryPath.Normalize(@params.GalleryRootPath));
        }

        if (directoryInfoId is null)
        {
            Logger.LogWarning("Directory not found for GalleryId={GalleryId}, Path={Path}", @params.GalleryId, @params.GalleryRootPath);
            return [];
        }

        return await _filesRepository.GetAllByDirectoryId(directoryInfoId!.Value);
    }
}
