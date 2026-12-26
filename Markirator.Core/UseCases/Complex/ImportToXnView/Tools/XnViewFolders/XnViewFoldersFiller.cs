using Markirator.Core.Reports;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;
using Markirator.Core.XnView.DataAccess.Repositories.Interfaces;

namespace Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewFolders;

internal class XnViewFoldersFiller(IXnViewFoldersRepository xnViewFoldersRepository) : IXnViewFoldersFiller
{
    public IReadOnlyList<ReportRecord> FillFolders(IReadOnlyList<AssignImageTagsInfo> fileInfoArr)
    {
        var records = new List<ReportRecord>();

        var xnViewFolderPathList = fileInfoArr.Select(x => x.XnViewFolderPath).ToHashSet();
        var folders = xnViewFoldersRepository.Find(xnViewFolderPathList);
        var foldersDict = folders.ToDictionary(x => x.FolderPath);

        for (int i = 0; i < fileInfoArr.Count; i++)
        {
            var fileInfo = fileInfoArr[i];

            fileInfo.XnViewFolder = foldersDict.TryGetValue(fileInfo.XnViewFolderPath, out var xnViewFolder)
                ? xnViewFolder
                : null;

            if (fileInfo.XnViewFolder is null)
            {
                var record = new ReportRecord(
                    ReportLevel.Warning,
                    $"Folder not found in XnView: \"{fileInfo.XnViewFolderPath}\" [{fileInfo.TaggedImageInfo.FilePath}]");

                records.Add(record);
            }
        }

        return records;
    }
}
