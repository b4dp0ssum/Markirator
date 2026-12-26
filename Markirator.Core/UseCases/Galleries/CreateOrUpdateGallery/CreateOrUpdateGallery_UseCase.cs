using Markirator.Core.DataAccess.Galleries;
using Markirator.Core.FileSystem;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Complex.ReindexPath;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;

namespace Markirator.Core.UseCases.Galleries.CreateOrUpdateGallery;

internal class CreateOrUpdateGallery_UseCase(
    IGalleriesRepository repo,
    IReindexPath_UseCase reindexPath,
    ILogger<CreateOrUpdateGallery_UseCase> logger)
    : BaseUseCase<CreateOrUpdateGallery_Params, Gallery>(logger), ICreateOrUpdateGallery_UseCase
{
    protected override async Task<Gallery> ExecuteCore(CreateOrUpdateGallery_Params @params, CancellationToken cancellationToken)
    {
        // Validate the path
        if (!Directory.Exists(@params.RootPath))
        {
            throw new DirectoryNotFoundException($"Directory not found: {@params.RootPath}");
        }

        // Validate the regex
        if (@params.Regex != null)
        {
            _ = new Regex(@params.Regex, RegexOptions.Compiled);
        }

        var gallery = await this.CreateOrUpdateGallery(@params);
        await this.ReindexGallery(gallery, @params.Progress, cancellationToken);

        return gallery;
    }

    private async Task<Gallery> CreateOrUpdateGallery(CreateOrUpdateGallery_Params request)
    {
        var gallery = Gallery.Build(
            request.Id,
            request.Name,
            request.Regex,
            DirectoryPath.Normalize(request.RootPath));

        var result = await repo.CreateOrUpdate(gallery);

        return gallery;
    }

    private Task ReindexGallery(Gallery gallery, IProgress<ReindexProgress>? progress, CancellationToken cancellationToken)
    {
        var @params = new ReindexPath_Request(gallery.Id, gallery.RootPath, gallery.Regex, progress);
        return reindexPath.Execute(@params, cancellationToken);
    }
}
