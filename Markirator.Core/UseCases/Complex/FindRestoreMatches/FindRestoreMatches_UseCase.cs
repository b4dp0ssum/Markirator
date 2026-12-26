using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.DataAccess.Galleries;
using Markirator.Core.FileSystem;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.FileHashing;
using Markirator.Core.UseCases.Tools.Targets;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Complex.FindRestoreMatches;

internal class FindRestoreMatches_UseCase(
    ITargetsCollector collector, IFilesRepository files, IDirectoriesRepository directories,
    IFileAttributesRepository attributes, IGalleriesRepository galleries, IFileHashUpdater hashes,
    ILogger<FindRestoreMatches_UseCase> logger)
    : BaseUseCase<FindRestoreMatches_Params, FindRestoreMatches_Result>(logger), IFindRestoreMatches_UseCase
{
    protected override async Task<FindRestoreMatches_Result> ExecuteCore(
        FindRestoreMatches_Params request, CancellationToken cancellationToken)
    {
        var allDirs = await directories.GetAll();

        var selectedDirs = allDirs
            .Where(x => request.Targets.DirectoryInfoIds?.Contains(x.Id) == true)
            .ToArray();

        var expanded = allDirs
            .Where(x => selectedDirs.Any(parent =>
                x.GalleryId == parent.GalleryId &&
                (string.Equals(x.Path, parent.Path, StringComparison.OrdinalIgnoreCase) ||
                x.Path.StartsWith(DirectoryPath.ChildPrefix(parent.Path), StringComparison.OrdinalIgnoreCase))))
            .Select(x => x.Id)
            .ToArray();

        var targets = await collector.CollectFileInfos(request.Targets with { DirectoryInfoIds = expanded });
        var allFiles = await files.GetAll();

        var scopeDirectoryIds = allDirs
            .Where(x => InScope(request.Scope, x.GalleryId, x.Path))
            .Select(x => x.Id)
            .ToHashSet();

        // Use the same entity instances for targets and sources so refreshed hashes are visible to both.
        var targetIds = targets.Select(x => x.Id).ToHashSet();
        var scannedFiles = allFiles.Where(x => scopeDirectoryIds.Contains(x.DirectoryId) || targetIds.Contains(x.Id)).ToArray();
        var captured = await hashes.Update(scannedFiles, cancellationToken);
        var failedIds = scannedFiles.Where(x => !captured.Contains(x.Id)).Select(x => x.Id).ToHashSet();
        var byId = scannedFiles.ToDictionary(x => x.Id);
        var sourceFiles = scannedFiles.Where(x => captured.Contains(x.Id) && scopeDirectoryIds.Contains(x.DirectoryId)).ToArray();
        var sourceAttributes = new List<FileAttribute>();

        foreach (var chunk in sourceFiles.Select(x => x.Id).Chunk(300))
        {
            cancellationToken.ThrowIfCancellationRequested();
            sourceAttributes.AddRange(await attributes.GetAllByFileInfoIds(chunk));
        }

        var attributeLookup = sourceAttributes.ToLookup(x => x.FileInfoId);
        var galleryNames = (await galleries.GetAll()).ToDictionary(x => x.Id, x => x.Name ?? x.Id.ToString());
        var dirsById = allDirs.ToDictionary(x => x.Id);
        var candidates = sourceFiles.Where(x => attributeLookup.Contains(x.Id)).ToLookup(x => x.ContentHash!);
        var matches = new List<RestoreMatch>();

        var unavailable = scannedFiles
            .Where(x => failedIds.Contains(x.Id))
            .Select(x => x.FilePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var target in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!captured.Contains(target.Id) || !System.IO.File.Exists(target.FilePath) ||
                !byId.TryGetValue(target.Id, out var fingerprint))
            {
                unavailable.Add(target.FilePath);
                continue;
            }

            var sources = candidates[fingerprint.ContentHash!].Where(x => x.Id != target.Id)
                .OrderBy(x => x.FilePath, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id)
                .Select(x => new RestoreCandidate(
                    x.Id,
                    x.FilePath,
                    galleryNames.GetValueOrDefault(dirsById[x.DirectoryId].GalleryId, ""),
                    attributeLookup[x.Id].Count(),
                    string.Join(Environment.NewLine, attributeLookup[x.Id].Select(a => $"{a.Name} = {a.Value}"))))
                .ToArray();

            matches.Add(new RestoreMatch(target.Id, target.FilePath, sources));
        }
        return new([.. matches], targets.Length, [.. unavailable]);
    }

    internal static bool InScope(RestoreScope scope, Guid galleryId, string path) =>
        (!scope.GalleryId.HasValue || scope.GalleryId == galleryId) &&
        (scope.DirectoryPath == null ||
            string.Equals(path, scope.DirectoryPath, StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(DirectoryPath.ChildPrefix(scope.DirectoryPath), StringComparison.OrdinalIgnoreCase));
}
