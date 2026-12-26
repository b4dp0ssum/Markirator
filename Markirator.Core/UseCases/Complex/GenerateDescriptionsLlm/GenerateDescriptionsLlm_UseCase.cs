using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.Reports;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.MediaDescription;
using Markirator.Core.UseCases.Tools.Targets;
using Markirator.Core.VectorStore;
using Markirator.Core.VectorStore.Model;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Complex.GenerateDescriptionsLlm;

/// <summary>
/// Describes files using a vision model. Saves the description both as a file attribute
/// (<see cref="Constants.LlmDescriptionName"/>) and in the vector store, along with
/// embeddings of detected faces, to enable search.
/// </summary>
internal class GenerateDescriptionsLlm_UseCase(
    IFileAttributesRepository fileAttributesRepository,
    ITargetsCollector targetsCollector,
    IMediaDescriptionBuilder descriptionBuilder,
    IDescriptionVectorStore vectorStore,
    ILogger<GenerateDescriptionsLlm_UseCase> logger)
    : BaseUseCase<GenerateDescriptionsLlm_Params, GenerateDescriptionsLlm_Result>(logger),
      IGenerateDescriptionsLlm_UseCase
{
    protected override async Task<GenerateDescriptionsLlm_Result> ExecuteCore(
        GenerateDescriptionsLlm_Params request,
        CancellationToken cancellationToken)
    {
        await vectorStore.EnsureCollection(cancellationToken);

        var files = await targetsCollector.CollectFileInfos(request.Targets);
        var records = new List<ReportRecord>();

        var totalFiles = files.Length;
        var processedFiles = 0;
        var described = 0;
        var skipped = 0;
        var failed = 0;

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                if (!descriptionBuilder.IsSupported(file.FilePath))
                {
                    skipped++;

                    records.Add(new ReportRecord(
                        ReportLevel.Info,
                        $"Skipped (unsupported type): {file.FilePath}"));

                    continue;
                }

                if (!request.Rewrite && await IsAlreadyDescribed(file.Id, cancellationToken))
                {
                    skipped++;
                    continue;
                }

                var description = await descriptionBuilder.Build(file.FilePath, cancellationToken);

                await SaveAttribute(file.Id, description.Description, cancellationToken);
                await SaveToVectorStore(file.FilePath, description, cancellationToken);

                described++;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // A single file failure must not stop the entire batch
                failed++;
                Logger.LogError(ex, "Failed to describe {FilePath}", file.FilePath);
                records.Add(new ReportRecord(ReportLevel.Error, $"{file.FilePath}: {ex.Message}"));
            }
            finally
            {
                processedFiles++;
                request.Progress?.Report((float)processedFiles / Math.Max(1, totalFiles) * 100);
            }
        }

        records.Insert(0, new ReportRecord(
            ReportLevel.Info,
            $"Described: {described}, skipped: {skipped}, failed: {failed}"));

        return new GenerateDescriptionsLlm_Result(described, skipped, failed, new Report(records));
    }

    private async Task<bool> IsAlreadyDescribed(Guid fileInfoId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var existing = await fileAttributesRepository.GetAllByNameForFile(
            fileInfoId,
            Constants.LlmDescriptionName);

        return existing.Length > 0;
    }

    private async Task SaveAttribute(Guid fileInfoId, string description, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // A file has one description: update the existing one instead of adding duplicate attributes
        var existing = await fileAttributesRepository.GetAllByNameForFile(
            fileInfoId,
            Constants.LlmDescriptionName);

        var attribute = FileAttribute.Build(
            existing.FirstOrDefault()?.Id,
            fileInfoId,
            Constants.LlmDescriptionName,
            description);

        await fileAttributesRepository.CreateOrUpdate(attribute);

        if (existing.Length > 1)
            await fileAttributesRepository.DeleteAll(existing.Skip(1).Select(x => x.Id));
    }

    private async Task SaveToVectorStore(
        string filePath,
        MediaDescription description,
        CancellationToken cancellationToken)
    {
        var fileInfo = new System.IO.FileInfo(filePath);

        var record = new DescriptionRecord(
            FilePath: filePath,
            Description: description.Description,
            Size: fileInfo.Length,
            CreationTimeUtc: fileInfo.CreationTimeUtc,
            LastWriteTimeUtc: fileInfo.LastWriteTimeUtc,
            Faces: description.Faces);

        await vectorStore.Upsert(record, cancellationToken);
    }
}
