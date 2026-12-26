using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.FileSystem;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.DescriptionCleanup;
using Markirator.Core.UseCases.Tools.FileHashing;
using Microsoft.Extensions.Logging;
using DirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Complex.ReindexPath;

internal class ReindexPath_UseCase(
    IFilesRepository filesRepository,
    IDirectoriesRepository directoriesRepository,
    IFileAttributesRepository fileAttributesRepository,
    IFileSystemManager fileSystemManager,
    IDescriptionCleaner descriptionCleaner,
    IFileHashUpdater hashes,
    ILogger<ReindexPath_UseCase> logger)
    : BaseUseCase<ReindexPath_Request, EmptyResponse>(logger), IReindexPath_UseCase
{
    /// <summary>
    /// Number of new files written to the database per batch
    /// </summary>
    private const int InsertBatchSize = 500;

    /// <summary>
    /// Progress reporting interval in files
    /// </summary>
    private const int ProgressReportStep = 50;

    /// <summary>
    /// Directory ID batch size when retrieving files from the database
    /// </summary>
    private const int QueryChunkSize = 500;

    protected override async Task<EmptyResponse> ExecuteCore(ReindexPath_Request request, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.Strategy))
            throw new ArgumentOutOfRangeException(nameof(request.Strategy));
        var hard = request.Strategy == ReindexStrategy.Hard;
        request.Progress?.Report(new ReindexProgress(ReindexStage.Scanning));

        // The root is compared with database directory paths, which have no trailing slash
        var rootPath = DirectoryPath.Normalize(request.RootPath);

        // File system traversal is synchronous and slow: move it off the calling thread
        var filesOnDisk = await Task.Run(
            () => fileSystemManager.Find(rootPath, regex: request.GalleryRegex),
            cancellationToken);

        // All path comparisons use ordinal-ignore-case: on Windows, d:\photos and D:\Photos
        // are the same directory; otherwise, reindexing would treat every file as new
        // Include intermediate folders without files of their own: otherwise, the UI tree
        // cannot reach their descendants, and hard reindexing removes their database records.
        var childPrefix = DirectoryPath.ChildPrefix(rootPath);
        var directoriesOnDisk = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var fileOnDisk in filesOnDisk)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = Path.GetDirectoryName(fileOnDisk);
            while (path is not null
                   && (string.Equals(path, rootPath, StringComparison.OrdinalIgnoreCase)
                       || path.StartsWith(childPrefix, StringComparison.OrdinalIgnoreCase))
                   && directoriesOnDisk.Add(path))
            {
                path = Path.GetDirectoryName(path);
            }
        }

        var allGalleryDirs = await directoriesRepository.GetAllByGalleryId(request.GalleryId);
        var directoriesInDb = allGalleryDirs
            .Where(x => string.Equals(x.Path, rootPath, StringComparison.OrdinalIgnoreCase)
                        || x.Path.StartsWith(childPrefix, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var filesInDb = new List<FileInfo>();
        foreach (var directoryIdsChunk in directoriesInDb.Select(x => x.Id).Chunk(QueryChunkSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var files = await filesRepository.GetAllByDirectoryIds(directoryIdsChunk);
            filesInDb.AddRange(files);
        }
        // Mark directories missing from disk as deleted up front: their files must be removed
        // with them, even if a file path is still visible on disk for some reason
        var directoryIdsToDelete = directoriesInDb
            .Where(x => hard && !directoriesOnDisk.Contains(x.Path))
            .Select(x => x.Id)
            .ToHashSet();

        var filesToDelete = filesInDb
            .Where(x => hard && (!filesOnDisk.Contains(x.FilePath) || directoryIdsToDelete.Contains(x.DirectoryId)))
            .ToArray();

        // Duplicate records for the same file: the gallery root previously did not match
        // its database directory, so each reindex added the root's files again.
        // The Qdrant description is keyed by path and shared by all copies: leave it unchanged
        var duplicatesToDelete = hard ? await FindDuplicates(
            filesInDb.Except(filesToDelete).ToArray(),
            cancellationToken) : [];

        // Build the path set from remaining files: files removed below must be added again
        var fileIdsToDelete = filesToDelete.Select(x => x.Id).ToHashSet();
        var filesInDbPathSet = filesInDb
            .Where(x => !fileIdsToDelete.Contains(x.Id))
            .Select(x => x.FilePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Backfill hashes for existing accessible files. Soft keeps unavailable files and their saved hashes.
        await hashes.Update(filesInDb.Except(filesToDelete).ToArray(), cancellationToken);

        // Cascade as in DeleteFilesByIds: attributes first, then files, then descriptions.
        // Use batches: IDs are passed to SQL as a list, which would make a single query too large for big galleries
        foreach (var filesChunk in filesToDelete.Chunk(QueryChunkSize))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var fileIdsChunk = filesChunk.Select(x => x.Id).ToArray();
            await fileAttributesRepository.DeleteAllByFileInfoIds(fileIdsChunk);
            await filesRepository.DeleteAll(fileIdsChunk);
            await descriptionCleaner.Remove(filesChunk.Select(x => x.FilePath), cancellationToken);
        }

        foreach (var duplicatesChunk in duplicatesToDelete.Chunk(QueryChunkSize))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var fileIdsChunk = duplicatesChunk.Select(x => x.Id).ToArray();
            await fileAttributesRepository.DeleteAllByFileInfoIds(fileIdsChunk);
            await filesRepository.DeleteAll(fileIdsChunk);
        }

        // Cache directories to avoid querying the database for every file
        var directoriesByPath = new Dictionary<string, DirectoryInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var directory in directoriesInDb)
            directoriesByPath.TryAdd(directory.Path, directory);

        // Repair older indexes with missing ancestors even when there are no new files.
        foreach (var path in directoriesOnDisk)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await GetOrCreateDirectoryInfo(directoriesByPath, request.GalleryId, path);
        }

        var total = filesOnDisk.Count;
        var processed = 0;
        var newFiles = new List<FileInfo>(InsertBatchSize);

        request.Progress?.Report(new ReindexProgress(ReindexStage.Indexing, processed, total));

        foreach (var fileOnDisk in filesOnDisk)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!filesInDbPathSet.Contains(fileOnDisk))
            {
                string path = Directory.GetParent(fileOnDisk)!.FullName!;
                var directoryInfo = await GetOrCreateDirectoryInfo(directoriesByPath, request.GalleryId, path);

                // The directory contains a file: do not delete it, or the file record would be orphaned
                directoryIdsToDelete.Remove(directoryInfo.Id);

                newFiles.Add(FileInfo.Build(null, directoryInfo.Id, fileOnDisk));

                if (newFiles.Count >= InsertBatchSize)
                {
                    await filesRepository.CreateMany(newFiles, cancellationToken);
                    await hashes.Update(newFiles, cancellationToken);
                    newFiles.Clear();
                }
            }

            processed++;
            if (processed % ProgressReportStep == 0 || processed == total)
                request.Progress?.Report(new ReindexProgress(ReindexStage.Indexing, processed, total));
        }

        await filesRepository.CreateMany(newFiles, cancellationToken);
        await hashes.Update(newFiles, cancellationToken);

        request.Progress?.Report(new ReindexProgress(ReindexStage.Cleanup, total, total));

        foreach (var directoryIdsChunk in directoryIdsToDelete.Chunk(QueryChunkSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await directoriesRepository.DeleteAll(directoryIdsChunk);
        }

        return new EmptyResponse();
    }

    /// <summary>
    /// All file records except one per path. Keep the record with the most
    /// attributes to preserve annotations
    /// </summary>
    private async Task<FileInfo[]> FindDuplicates(FileInfo[] files, CancellationToken cancellationToken)
    {
        var groups = files
            .GroupBy(x => x.FilePath, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .ToArray();

        if (groups.Length == 0)
            return [];

        var attributeCounts = new Dictionary<Guid, int>();
        foreach (var fileIdsChunk in groups.SelectMany(g => g).Select(x => x.Id).Chunk(QueryChunkSize))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var attributes = await fileAttributesRepository.GetAllByFileInfoIds(fileIdsChunk);
            foreach (var attribute in attributes)
                attributeCounts[attribute.FileInfoId] = attributeCounts.GetValueOrDefault(attribute.FileInfoId) + 1;
        }

        return groups
            .SelectMany(g => g
                .OrderByDescending(x => attributeCounts.GetValueOrDefault(x.Id))
                .Skip(1))
            .ToArray();
    }

    private async Task<DirectoryInfo> GetOrCreateDirectoryInfo(
        Dictionary<string, DirectoryInfo> cache,
        Guid galleryId,
        string path)
    {
        if (cache.TryGetValue(path, out var cached))
            return cached;

        var directoryInfo = await directoriesRepository.GetOrCreateDirectoryInfo(galleryId, path);
        cache[path] = directoryInfo;

        return directoryInfo;
    }
}
