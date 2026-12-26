using Markirator.Core.Inference.Faces;
using Markirator.Core.Llm.Settings;
using Markirator.Core.Media;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Complex.SearchByDescription;
using Markirator.Core.UseCases.Tools.SearchHits;
using Markirator.Core.VectorStore;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Complex.SearchByFace;

/// <summary>
/// Finds files containing the face (or faces) from the supplied photo
/// </summary>
internal class SearchByFace_UseCase(
    ILlmSettings settings,
    IFaceRecognizer faceRecognizer,
    IDescriptionVectorStore vectorStore,
    ISearchHitsMapper hitsMapper,
    ISearchScopeResolver scopeResolver,
    ILogger<SearchByFace_UseCase> logger)
    : BaseUseCase<SearchByFace_Params, FileSearchHit[]>(logger), ISearchByFace_UseCase
{
    protected override async Task<FileSearchHit[]> ExecuteCore(
        SearchByFace_Params request,
        CancellationToken cancellationToken)
    {
        var filePaths = await scopeResolver.ResolveFilePaths(
            request.GalleryId,
            request.DirectoryId,
            cancellationToken,
            includeSubdirectories: request.IncludeSubdirectories);
        if (filePaths is { Length: 0 })
            return [];

        if (!File.Exists(request.ImagePath))
            throw new FileNotFoundException($"Image not found: {request.ImagePath}", request.ImagePath);

        // Search using the same image size used during indexing;
        // otherwise, the resulting embeddings are not comparable
        using var image = ImageTools.LoadResized(
            request.ImagePath,
            settings.MaxImageWidth,
            settings.MaxImageHeight);

        var faces = faceRecognizer.GetFaceEmbeddings(image);

        if (faces.Count == 0)
        {
            Logger.LogInformation("No faces found on {ImagePath}", request.ImagePath);
            return [];
        }

        await vectorStore.EnsureCollection(cancellationToken);

        var records = await vectorStore.SearchByFaces(
            faces,
            request.ScoreThreshold,
            filePaths,
            cancellationToken);

        return await hitsMapper.Map(records);
    }
}
