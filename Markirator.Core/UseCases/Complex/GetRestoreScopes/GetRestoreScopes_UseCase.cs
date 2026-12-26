using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.Galleries;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Complex.FindRestoreMatches;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Complex.GetRestoreScopes;

internal class GetRestoreScopes_UseCase(
    IDirectoriesRepository directories, IGalleriesRepository galleries,
    ILogger<GetRestoreScopes_UseCase> logger)
    : BaseUseCase<EmptyParams, RestoreScope[]>(logger), IGetRestoreScopes_UseCase
{
    protected override async Task<RestoreScope[]> ExecuteCore(EmptyParams request, CancellationToken cancellationToken)
    {
        var currentGalleries = await galleries.GetAll();
        var currentDirs = await directories.GetAll();
        var galleryNames = currentGalleries.ToDictionary(x => x.Id, GetGalleryDisplayName);
        var result = new List<RestoreScope> { new() };
        foreach (var (id, name) in galleryNames.OrderBy(x => x.Value))
        {
            result.Add(new(id) { Label = $"{name} [{id.ToString()[..8]}]" });
            var paths = currentDirs.Where(x => x.GalleryId == id).Select(x => x.Path)
                .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase);
            result.AddRange(paths.Select(path => new RestoreScope(id, path) { Label = $"{name}: {path}" }));
        }
        return result.ToArray();
    }

    private static string GetGalleryDisplayName(Gallery gallery)
    {
        if (!string.IsNullOrWhiteSpace(gallery.Name))
            return gallery.Name;

        var rootPath = gallery.RootPath.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar);
        var folderName = Path.GetFileName(rootPath);

        return string.IsNullOrWhiteSpace(folderName) ? $"Gallery {gallery.Id}" : folderName;
    }
}
