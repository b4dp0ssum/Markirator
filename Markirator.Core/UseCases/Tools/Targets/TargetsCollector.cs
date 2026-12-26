using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.Files;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Tools.Targets;

internal class TargetsCollector : ITargetsCollector
{
    private readonly IDirectoriesRepository _directoriesRepository;
    private readonly IFilesRepository _filesRepository;

    // CTOR
    public TargetsCollector(IDirectoriesRepository directoriesRepository, IFilesRepository filesRepository)
    {
        _directoriesRepository = directoriesRepository;
        _filesRepository = filesRepository;
    }

    public async Task<FileInfo[]> CollectFileInfos(Targets targets)
    {
        var fileInfoIds = await this.CollectFileInfoIds(targets);

        return await _filesRepository.GetAll(fileInfoIds);
    }

    public async Task<IReadOnlySet<Guid>> CollectFileInfoIds(Targets targets)
    {
        var galleryIds = (targets.GalleryIds ?? []).ToHashSet();
        var directoryInfoIds = (targets.DirectoryInfoIds ?? []).ToHashSet();
        var fileInfoIds = (targets.FileInfoIds ?? []).ToHashSet();

        var directoryInfoIdsToAdd = await this.CollectDirectoryInfoIds(galleryIds);
        foreach (var directoryId in directoryInfoIdsToAdd)
        {
            directoryInfoIds.Add(directoryId);
        }

        var fileInfoIdsToAdd = await this.CollectFileInfoIds(directoryInfoIds);
        foreach (var fileInfoId in fileInfoIdsToAdd)
        {
            fileInfoIds.Add(fileInfoId);
        }

        return fileInfoIds;
    }

    private async Task<Guid[]> CollectDirectoryInfoIds(IEnumerable<Guid> galleryIds)
    {
        var queryParams = new DirectoriesQueryParams(galleryIds);
        var directoryInfoIds = await _directoriesRepository.Search(queryParams);

        return directoryInfoIds;
    }

    private async Task<Guid[]> CollectFileInfoIds(IEnumerable<Guid> directoryIds)
    {
        var fileInfos = await _filesRepository.GetAllByDirectoryIds(directoryIds);
        var fileInfosIds = fileInfos.Select(x => x.Id).ToArray();
        return fileInfosIds;
    }
}
