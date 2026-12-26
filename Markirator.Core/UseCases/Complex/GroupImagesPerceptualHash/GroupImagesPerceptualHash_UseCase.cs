using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.DataAccess.PerceptualHashes;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.Media.PerceptualHash;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.ImageGrouping;
using Microsoft.Extensions.Logging;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Complex.GroupImagesPerceptualHash;

internal sealed class GroupImagesPerceptualHash_UseCase(
    IDirectoriesRepository directories,
    IFilesRepository files,
    IPerceptualHashesRepository cache,
    IImagePerceptualHasher hasher,
    ILogger<GroupImagesPerceptualHash_UseCase> logger)
    : BaseUseCase<GroupImagesPerceptualHash_Params, GroupImagesPerceptualHash_Result>(logger),
        IGroupImagesPerceptualHash_UseCase
{
    protected override async Task<GroupImagesPerceptualHash_Result> ExecuteCore(
        GroupImagesPerceptualHash_Params request, CancellationToken cancellationToken)
    {
        if (request.MaxDistance is < 0 or > 64)
            throw new ArgumentOutOfRangeException(nameof(request.MaxDistance), "Choose a distance between 0 and 64.");
        cancellationToken.ThrowIfCancellationRequested();
        request.Progress?.Report(0);
        var targets = await ImageGroupingScope.CollectFiles(
            request.GalleryId, request.DirectoryId, directories, files, cancellationToken);
        var images = targets.Where(x => ImageGroupingScope.IsImage(x.FilePath))
            .OrderBy(x => x.FilePath, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id).ToArray();
        var skipped = targets.Length - images.Length;
        var saved = (await cache.GetForFiles(images.Select(x => x.Id), cancellationToken)).ToDictionary(x => x.Id);
        var included = new List<FileInfo>();
        var hashes = new List<ulong>();
        var errors = new List<string>();
        var hashed = 0;
        var cached = 0;
        for (var i = 0; i < images.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var file = images[i];
            try
            {
                var info = new System.IO.FileInfo(file.FilePath);
                var length = info.Length;
                var ticks = info.LastWriteTimeUtc.Ticks;
                var hash = !request.Recompute && saved.TryGetValue(file.Id, out var entry)
                    ? entry.TryRead(hasher.AlgorithmKey, length, ticks) : null;
                if (hash is null)
                {
                    hash = await hasher.Compute(file.FilePath, cancellationToken);
                    info.Refresh();
                    if (!info.Exists || info.Length != length || info.LastWriteTimeUtc.Ticks != ticks)
                        throw new IOException("Image changed while hashing. Run grouping again.");
                    await cache.Save(PerceptualImageHash.Build(file.Id, hasher.AlgorithmKey, length, ticks, hash.Value),
                        cancellationToken);
                    hashed++;
                }
                else
                    cached++;
                included.Add(file);
                hashes.Add(hash.Value);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or SixLabors.ImageSharp.UnknownImageFormatException
                                       or SixLabors.ImageSharp.InvalidImageContentException)
            {
                Logger.LogWarning(ex, "pHash could not process {FilePath}", file.FilePath);
                errors.Add($"{file.FilePath}: {ex.Message}");
            }
            request.Progress?.Report((i + 1) * 90f / images.Length);
        }

        var clusters = await Task.Run(
            () => PerceptualHashGrouping.Group(hashes, request.MaxDistance, cancellationToken), cancellationToken);
        var groups = clusters.Where(g => g.Indices.Length >= 2).Select((g, index) =>
            new ImageGroup($"Copies {index + 1}", [.. g.Indices.Select(i => included[i])])
            {
                Description = $"64-bit pHash candidates. Maximum pairwise Hamming distance: {g.MaximumDistance}/64 " +
                    $"(limit: {request.MaxDistance}). Similar hashes do not prove identical file content."
            }).ToList();
        var unmatched = clusters.Where(g => g.Indices.Length == 1).SelectMany(g => g.Indices).Order().ToArray();
        if (unmatched.Length > 0)
            groups.Add(new ImageGroup("No match", [.. unmatched.Select(i => included[i])])
            {
                IsUngrouped = true,
                Description = "Images not assigned to a copy group at the selected threshold."
            });
        cancellationToken.ThrowIfCancellationRequested();
        request.Progress?.Report(100);
        return new([.. groups], hashed, cached, skipped, [.. errors]);
    }
}
