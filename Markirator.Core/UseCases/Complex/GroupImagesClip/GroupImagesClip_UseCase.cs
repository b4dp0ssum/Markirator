using Markirator.Core.DataAccess.ClipEmbeddings;
using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.Inference.Clip;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.Clip;
using Markirator.Core.UseCases.Tools.ImageGrouping;
using Microsoft.Extensions.Logging;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Complex.GroupImagesClip;

internal sealed class GroupImagesClip_UseCase(
    IDirectoriesRepository directories,
    IFilesRepository files,
    IClipEmbeddingsRepository cache,
    IClipImageEncoder encoder,
    ILogger<GroupImagesClip_UseCase> logger)
    : BaseUseCase<GroupImagesClip_Params, GroupImagesClip_Result>(logger), IGroupImagesClip_UseCase
{
    protected override async Task<GroupImagesClip_Result> ExecuteCore(
        GroupImagesClip_Params request, CancellationToken cancellationToken)
    {
        if ((request.GalleryId is null) == (request.DirectoryId is null))
            throw new ArgumentException("Select exactly one gallery or directory.");
        if (!request.Automatic && request.GroupCount is < 1 or > 200)
            throw new ArgumentOutOfRangeException(nameof(request.GroupCount), "Choose between 1 and 200 groups.");
        if (request.Automatic && request.MinimumGroupSize is < 2 or > 10000)
            throw new ArgumentOutOfRangeException(nameof(request.MinimumGroupSize), "Choose a minimum group size between 2 and 10000.");
        cancellationToken.ThrowIfCancellationRequested();
        request.Progress?.Report(0);
        var targets = await ImageGroupingScope.CollectFiles(
            request.GalleryId, request.DirectoryId, directories, files, cancellationToken);
        var images = targets.Where(x => ImageGroupingScope.IsImage(x.FilePath))
            .OrderBy(x => x.FilePath, StringComparer.OrdinalIgnoreCase).ToArray();
        var skipped = targets.Length - images.Length;
        if (images.Length == 0)
        {
            request.Progress?.Report(100);
            return new([], 0, 0, skipped, []);
        }

        await encoder.Load(AppPaths.ResolveAppRelative(request.ModelPath), cancellationToken);
        var existing = (await cache.GetForFiles(images.Select(x => x.Id), cancellationToken))
            .ToDictionary(x => x.Id);
        var included = new List<FileInfo>();
        var vectors = new List<float[]>();
        var errors = new List<string>();
        var encoded = 0;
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
                var vector = !request.Recompute && existing.TryGetValue(file.Id, out var saved)
                    ? saved.TryRead(encoder.ModelKey, length, ticks) : null;
                if (vector is null)
                {
                    vector = ClipVectors.Normalize(await encoder.Encode(file.FilePath, cancellationToken));
                    info.Refresh();
                    if (!info.Exists || info.Length != length || info.LastWriteTimeUtc.Ticks != ticks)
                        throw new IOException("Image changed during CLIP inference. Run grouping again.");
                    await cache.Save(ClipEmbedding.Build(file.Id, encoder.ModelKey, length, ticks, vector), cancellationToken);
                    encoded++;
                }
                else
                {
                    cached++;
                }
                included.Add(file);
                vectors.Add(vector);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or SixLabors.ImageSharp.UnknownImageFormatException
                                       or SixLabors.ImageSharp.InvalidImageContentException)
            {
                Logger.LogWarning(ex, "CLIP could not process {FilePath}", file.FilePath);
                errors.Add($"{file.FilePath}: {ex.Message}");
            }
            request.Progress?.Report((i + 1) * 90f / images.Length);
        }

        var clusters = await Task.Run(
            () => request.Automatic
                ? HdbscanGrouping.Group(vectors, request.MinimumGroupSize, cancellationToken)
                : new ClipClustering(SphericalKMeans.Group(vectors, request.GroupCount, cancellationToken), []),
            cancellationToken);
        var groups = clusters.Groups.Select((indices, index) =>
            new ClipImageGroup($"Group {index + 1}", [.. indices.Select(i => included[i])])).ToList();
        if (clusters.Ungrouped.Length > 0)
            groups.Add(new ClipImageGroup("Ungrouped", [.. clusters.Ungrouped.Select(i => included[i])])
            {
                IsUngrouped = true
            });
        cancellationToken.ThrowIfCancellationRequested();
        request.Progress?.Report(100);
        return new([.. groups], encoded, cached, skipped, [.. errors]);
    }

}
