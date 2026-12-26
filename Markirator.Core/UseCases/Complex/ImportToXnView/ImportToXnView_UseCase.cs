using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.Reports;
using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewFolders;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewImages;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;
using Markirator.Core.UseCases.Tools.Targets;
using Markirator.Core.XnView.Settings;
using Markirator.Core.XnView.Tools.Backup;
using Markirator.Core.XnView.Tools.RatingsAssigning;
using Markirator.Core.XnView.Tools.TagsActualization;
using Markirator.Core.XnView.Tools.TagsAssigning;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace Markirator.Core.UseCases.Complex.ImportToXnView;

internal class ImportToXnView_UseCase : BaseUseCase<ImportToXnView_Params, ImportToXnView_Result>, IImportToXnView_UseCase
{
    private readonly IXnViewSettings _xnViewSettings;
    private readonly ITargetsCollector _targetsCollector;
    private readonly IFileAttributesRepository _fileAttributesRepository;
    private readonly IXnViewDbBackuper _xnViewDbBackuper;
    private readonly IXnViewTagsActualizer _xnViewTagsActualizer;
    private readonly IXnViewFoldersFiller _xnViewFoldersFiller;
    private readonly IXnViewImagesFiller _xnViewImagesFiller;
    private readonly IRequiredXnViewTagsFiller _requiredXnViewTagsFiller;
    private readonly IXnViewImageTagsSetter _xnViewImageTagsSetter;
    private readonly IXnViewImageRatingsSetter _xnViewImageRatingsSetter;

    // CTOR
    public ImportToXnView_UseCase(
        IXnViewSettings xnViewSettings,
        ITargetsCollector targetsCollector,
        IFileAttributesRepository fileAttributesRepository,
        IXnViewDbBackuper xnViewDbBackuper,
        IXnViewTagsActualizer xnViewTagsActualizer,
        IXnViewFoldersFiller xnViewFoldersFiller,
        IXnViewImagesFiller xnViewImagesFiller,
        IRequiredXnViewTagsFiller requiredXnViewTagsFiller,
        IXnViewImageTagsSetter xnViewImageTagsSetter,
        IXnViewImageRatingsSetter xnViewImageRatingsSetter,
        ILogger<ImportToXnView_UseCase> logger) : base(logger)
    {
        _xnViewSettings = xnViewSettings;
        _targetsCollector = targetsCollector;
        _fileAttributesRepository = fileAttributesRepository;
        _xnViewDbBackuper = xnViewDbBackuper;
        _xnViewTagsActualizer = xnViewTagsActualizer;
        _xnViewFoldersFiller = xnViewFoldersFiller;
        _xnViewImagesFiller = xnViewImagesFiller;
        _requiredXnViewTagsFiller = requiredXnViewTagsFiller;
        _xnViewImageTagsSetter = xnViewImageTagsSetter;
        _xnViewImageRatingsSetter = xnViewImageRatingsSetter;
    }

    protected override async Task<ImportToXnView_Result> ExecuteCore(ImportToXnView_Params input, CancellationToken cancellationToken)
    {
        if (input.DbFolder != null)
            _xnViewSettings.DbFolder = input.DbFolder;

        if (input.ImagesCatalogPath != null)
            _xnViewSettings.ImagesCatalogPath = input.ImagesCatalogPath;

        if (!Directory.Exists(_xnViewSettings.DbFolder))
            throw new DirectoryNotFoundException(
                $"XnView database folder not found: \"{_xnViewSettings.DbFolder}\". " +
                $"Please set the correct path to the folder containing XnView.db.");

        var allReportRecords = new List<ReportRecord>();

        // Import writes to an external database not created by this application. Back it up before
        // the first write so the user can restore it if import damages anything.
        // Do not start import at all if the backup fails
        var backupPath = await _xnViewDbBackuper.CreateBackup(cancellationToken);
        allReportRecords.Add(new ReportRecord(ReportLevel.Info, $"Database backup: \"{backupPath}\""));

        var imageTagsInfoArr = await LoadImageTagsInfo(input, allReportRecords);

        var assignImageTagsInfoArr = imageTagsInfoArr
            .Select(x => AssignImageTagsInfo.GetInstance(x, _xnViewSettings.ImagesCatalogPath))
            .ToArray();

        var tagsDict = _xnViewTagsActualizer.UpdateAndLoadTags(imageTagsInfoArr);

        var folderReportRecords = _xnViewFoldersFiller.FillFolders(assignImageTagsInfoArr);
        allReportRecords.AddRange(folderReportRecords);

        var imageReportRecords = _xnViewImagesFiller.FillImages(assignImageTagsInfoArr);
        allReportRecords.AddRange(imageReportRecords);

        _requiredXnViewTagsFiller.FillRequiredXnViewTags(assignImageTagsInfoArr, tagsDict);

        var tasgsReportRecord = await _xnViewImageTagsSetter.SetTags(assignImageTagsInfoArr);
        allReportRecords.Add(tasgsReportRecord);

        var ratingsReportRecord = await _xnViewImageRatingsSetter.SetRatings(assignImageTagsInfoArr, cancellationToken);
        allReportRecords.Add(ratingsReportRecord);

        var report = new Report(allReportRecords);

        return new ImportToXnView_Result(report);
    }

    private async Task<IReadOnlyList<ImageTagsInfo>> LoadImageTagsInfo(
        ImportToXnView_Params input, List<ReportRecord> reportRecords)
    {
        var results = new List<ImageTagsInfo>();

        var fileInfos = await _targetsCollector.CollectFileInfos(input.Targets);
        var fileInfoMap = fileInfos.ToDictionary(x => x.Id);
        var fileInfoIds = fileInfos.Select(x => x.Id).ToArray();

        var atts = await _fileAttributesRepository.GetAllByFileInfoIds(fileInfoIds);

        foreach (var attsGrp in atts.GroupBy(x => x.FileInfoId))
        {
            var fileInfo = fileInfoMap.TryGetValue(attsGrp.Key, out var fi) ? fi : null;

            if (fileInfo is null)
                continue;

            var imageTags = new ImageTagsInfo(fileInfo.FilePath);

            var ratingAttributes = attsGrp
                .Where(x => string.Equals(x.Name, "UserRate", StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (ratingAttributes.Length > 0)
            {
                var ratingValues = ratingAttributes
                    .Select(x => x.Value)
                    .Distinct()
                    .ToArray();

                if (ratingValues.Length == 1 &&
                    int.TryParse(ratingValues[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var rating) &&
                    rating is >= 0 and <= 5)
                {
                    imageTags.UserRate = rating;
                }
                else
                {
                    reportRecords.Add(new ReportRecord(ReportLevel.Warning,
                        $"Invalid or conflicting UserRate for \"{fileInfo.FilePath}\"; XnView rating was not changed."));
                }
            }

            var tags = attsGrp
                .Where(x => !string.Equals(x.Name, "UserRate", StringComparison.OrdinalIgnoreCase) &&
                            !string.IsNullOrEmpty(x.Value))
                .Select(x => x.Value!)
                .ToHashSet();

            imageTags.Tags.AddRange(tags);

            results.Add(imageTags);
        }

        return (results);
    }
}
