using Markirator.Core.Reports;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;
using Markirator.Core.XnView.DataAccess.Repositories.Interfaces;

namespace Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewImages;

internal class XnViewImagesFiller(IXnViewImagesRepository xnViewImagesRepository) : IXnViewImagesFiller
{
    public IReadOnlyList<ReportRecord> FillImages(IEnumerable<AssignImageTagsInfo> fileInfoArr)
    {
        var records = new List<ReportRecord>();

        var fileInfoList = fileInfoArr.ToList();

        var xnViewFolderIds = fileInfoList
            .Where(x => x.XnViewFolder is not null)
            .Select(x => x.XnViewFolder!.Id)
            .ToHashSet();

        var images = xnViewImagesRepository.Find(xnViewFolderIds);

        var groupedXnViewImages = images
            .GroupBy(x => x.FolderId)
            .ToDictionary(x => x.Key, y => y.ToDictionary(image => image.FileName));

        foreach (var fileInfo in fileInfoList)
        {
            if (fileInfo.XnViewFolder is null)
            {
                // The directory is most likely not indexed; move on
                continue;
            }

            int xnViewFolderId = fileInfo.XnViewFolder.Id;
            string xnViewImagePath = fileInfo.TaggedImageInfo.GetImagePath();

            if (groupedXnViewImages.TryGetValue(xnViewFolderId, out var folderImages) &&
                folderImages.TryGetValue(xnViewImagePath, out var image))
            {
                fileInfo.XnViewImage = image;
                continue;
            }

            records.Add(new ReportRecord(ReportLevel.Warning,
                $"Image not found in XnView: \"{fileInfo.TaggedImageInfo.FilePath}\""));
        }

        return records.ToArray();
    }
}
