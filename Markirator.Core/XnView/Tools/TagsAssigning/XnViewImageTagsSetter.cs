using LinqToDB;
using LinqToDB.Data;
using Markirator.Core.Reports;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;
using Markirator.Core.XnView.DataAccess;
using Markirator.Core.XnView.Entities;

namespace Markirator.Core.XnView.Tools.TagsAssigning;

internal class XnViewImageTagsSetter : IXnViewImageTagsSetter
{
    private readonly XnViewDbConnectionProvider _provider;

    private SQLiteConnection Db => _provider.Connection;

    // CTOR
    public XnViewImageTagsSetter(XnViewDbConnectionProvider provider)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    }

    public async Task<ReportRecord> SetTags(IEnumerable<AssignImageTagsInfo> fileInfoArr)
    {
        int unprocessedImagesCounter = 0;

        var allTagLinksToCreate = new List<XnViewImageTag>();
        var existedTagsDict = BuildExistedTagsDictionary(fileInfoArr);

        foreach (var fileInfo in fileInfoArr)
        {
            if (fileInfo.XnViewImage is null)
            {
                unprocessedImagesCounter++;
                continue;
            }

            int imageId = fileInfo.XnViewImage!.Id;
            HashSet<int> existedTags;
            if (existedTagsDict.ContainsKey(imageId))
            {
                existedTags = existedTagsDict[imageId];
            }
            else
            {
                existedTags = new HashSet<int>();
                existedTagsDict.Add(imageId, existedTags);
            }

            var tagLinksToCreate = fileInfo
                .RequiredXnViewTags!
                .Where(x => !existedTags.Contains(x.Id))
                .Select(x => BuildImageTagLink(fileInfo, x))
                .ToArray();

            allTagLinksToCreate.AddRange(tagLinksToCreate);
            AddToExistedTags(existedTags, tagLinksToCreate);
        }

        await Db.BulkCopyAsync(allTagLinksToCreate);

        return new ReportRecord(ReportLevel.Info, $"Inserted Tags Count: {allTagLinksToCreate.Count}");
    }

    private Dictionary<int, HashSet<int>> BuildExistedTagsDictionary(IEnumerable<AssignImageTagsInfo> fileInfoArr)
    {
        var xnViewimageIds = fileInfoArr
            .Where(x => x.XnViewImage is not null)
            .Select(x => x.XnViewImage!.Id)
            .ToHashSet();

        var xnViewImageTagLinks = Db.XnViewImageTags
            .Where(x => xnViewimageIds.Contains(x.ImageId))
            .ToArray();

        return xnViewImageTagLinks
            .GroupBy(x => x.ImageId)
            .ToDictionary(x => x.Key, y => y.Select(link => link.TagId).ToHashSet());
    }

    private static void AddToExistedTags(
        HashSet<int> existedTags,
        XnViewImageTag[] xnViewImageTags)
    {
        var tagIds = xnViewImageTags.Select(x => x.TagId).ToArray();
        foreach (var tagId in tagIds)
        {
            existedTags.Add(tagId);
        }
    }

    private static XnViewImageTag BuildImageTagLink(AssignImageTagsInfo fileInfo, XnViewTag tag)
    {
        return new XnViewImageTag()
        {
            ImageId = fileInfo.XnViewImage!.Id,
            TagId = tag.Id,
        };
    }
}