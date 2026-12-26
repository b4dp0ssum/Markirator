using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.Inference.WD14Models;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.Targets;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Complex.GenerateTagsWD;

internal class GenerateTagsWD_UseCase : BaseUseCase<GenerateTagsWD_Params, EmptyResponse>, IGenerateTagsWD_UseCase
{
    private readonly IFileAttributesRepository _fileAttributesRepository;
    private readonly ITargetsCollector _targetsCollector;
    private readonly IWD14ImageTagger _taggerService;

    // CTOR
    public GenerateTagsWD_UseCase(
        IFileAttributesRepository fileAttributesRepository,
        ITargetsCollector targetsCollector,
        IWD14ImageTagger taggerService,
        ILogger<GenerateTagsWD_UseCase> logger) : base(logger)
    {
        _fileAttributesRepository = fileAttributesRepository;
        _targetsCollector = targetsCollector;
        _taggerService = taggerService;
    }

    protected override async Task<EmptyResponse> ExecuteCore(GenerateTagsWD_Params request, CancellationToken cancellationToken)
    {
        if (!_taggerService.IsModelLoaded)
            throw new InvalidOperationException("Tagging model is not loaded");

        var files = await _targetsCollector.CollectFileInfos(request.Targets);

        var totalFiles = files.Length;
        var processedFiles = 0;

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var existingTags = await _fileAttributesRepository.GetAllByNameForFile(file.Id, Constants.WdTagName);

                // Regenerate tags for an already tagged file only when explicitly requested
                if (existingTags.Length > 0 && !request.Rewrite)
                    continue;

                // Get tags from the model
                var tags = await _taggerService.GenerateTags(file.FilePath, request.Threshold, request.TopK);

                // Overwrite: remove only the file's WD_Tag attributes (existingTags are selected by this name);
                // otherwise, tags from the previous run that are absent from the new set would remain.
                // Leave attributes with other names unchanged
                if (existingTags.Length > 0)
                    await _fileAttributesRepository.DeleteAll(existingTags.Select(x => x.Id));

                // Save tags as WD_Tag attributes
                var attributes = tags
                    .DistinctBy(x => x.Tag)
                    .Select(x => FileAttribute.Build(null, file.Id, Constants.WdTagName, x.Tag));

                await _fileAttributesRepository.CreateMany(attributes, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // A single file failure (for example, a non-image file) must not stop the entire batch
                Logger.LogError(ex, "Failed to tag {FilePath}", file.FilePath);
            }
            finally
            {
                processedFiles++;
                request.Progress?.Report((float)processedFiles / Math.Max(1, totalFiles) * 100);
            }
        }

        return new EmptyResponse();
    }
}
