using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.Inference.YoloModels;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.Targets;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Complex.GenerateTagsYolo;

internal class GenerateTagsYolo_UseCase(
    IFileAttributesRepository fileAttributesRepository,
    ITargetsCollector targetsCollector,
    IYoloImageTagger taggerService,
    ILogger<GenerateTagsYolo_UseCase> logger)
    : BaseUseCase<GenerateTagsYolo_Params, EmptyResponse>(logger), IGenerateTagsYolo_UseCase
{
    protected override async Task<EmptyResponse> ExecuteCore(GenerateTagsYolo_Params request, CancellationToken cancellationToken)
    {
        if (!taggerService.IsModelLoaded)
            throw new InvalidOperationException("YOLO model not loaded");

        var files = await targetsCollector.CollectFileInfos(request.Targets);
        int totalFiles = files.Length;
        int processedFiles = 0;

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var tags = await taggerService.GenerateTags(file.FilePath, request.Confidence, request.TopK);

                foreach (var tag in tags)
                {
                    var existing = await fileAttributesRepository.TryGetByNameAndValue(
                        file.Id, Constants.YoloTagName, tag.Tag);

                    var attribute = FileAttribute.Build(
                        existing?.Id,
                        file.Id,
                        Constants.YoloTagName,
                        tag.Tag);

                    await fileAttributesRepository.CreateOrUpdate(attribute);
                }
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
