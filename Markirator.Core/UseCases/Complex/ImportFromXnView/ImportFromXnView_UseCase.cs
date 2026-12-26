using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.Reports;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Tools.Targets;
using Markirator.Core.XnView.DataAccess.Repositories.Interfaces;
using Markirator.Core.XnView.Settings;
using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Complex.ImportFromXnView;

internal sealed class ImportFromXnView_UseCase(
    IXnViewSettings settings,
    ITargetsCollector targetsCollector,
    IXnViewAttributesReader reader,
    IFileAttributesRepository attributesRepository,
    ILogger<ImportFromXnView_UseCase> logger)
    : BaseUseCase<ImportFromXnView_Params, ImportFromXnView_Result>(logger), IImportFromXnView_UseCase
{
    protected override async Task<ImportFromXnView_Result> ExecuteCore(
        ImportFromXnView_Params input,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(input.Strategy))
            throw new ArgumentOutOfRangeException(nameof(input.Strategy));

        cancellationToken.ThrowIfCancellationRequested();

        if (input.DbFolder is not null)
            settings.DbFolder = input.DbFolder;
        if (input.ImagesCatalogPath is not null)
            settings.ImagesCatalogPath = input.ImagesCatalogPath;

        var files = await targetsCollector.CollectFileInfos(input.Targets);
        cancellationToken.ThrowIfCancellationRequested();

        var paths = files.Select(x => x.FilePath).ToArray();
        var snapshot = await reader.Read(paths, cancellationToken);
        var records = snapshot.Records.ToList();
        var byPath = snapshot.Images.ToLookup(x => x.FilePath, StringComparer.OrdinalIgnoreCase);
        var imports = new List<XnViewFileAttributes>();

        foreach (var file in files.DistinctBy(x => x.Id))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var matches = byPath[Path.GetFullPath(file.FilePath)].ToArray();
            if (matches.Length != 1)
            {
                var reason = matches.Length == 0 ? "Image not found in XnView" : "Ambiguous XnView image path";
                records.Add(new ReportRecord(ReportLevel.Warning, $"{reason}: \"{file.FilePath}\"; skipped."));
                continue;
            }

            var image = matches[0];
            imports.Add(new XnViewFileAttributes(file.Id, image.Categories, image.Rating));
        }

        var changes = await attributesRepository.ImportXnViewAttributes(
            imports,
            updateExisting: input.Strategy == XnViewImportStrategy.AddAndUpdate,
            cancellationToken);
        records.Add(new ReportRecord(ReportLevel.Info,
            $"Matched {imports.Count} of {files.Length} file(s). Attribute changes: {changes}. Strategy: {input.Strategy}."));

        return new ImportFromXnView_Result(new Report(records));
    }
}
