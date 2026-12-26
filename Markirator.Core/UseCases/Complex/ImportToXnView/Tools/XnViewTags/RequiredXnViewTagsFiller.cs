using Markirator.Core.XnView.Entities;

namespace Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;

internal class RequiredXnViewTagsFiller : IRequiredXnViewTagsFiller
{
    public void FillRequiredXnViewTags(IEnumerable<AssignImageTagsInfo> fileInfoArr, XnViewTagsDictionary tagsDict)
    {
        foreach (var fileInfo in fileInfoArr)
        {
            var tags = tagsDict.TryGetAll(fileInfo.TaggedImageInfo.Tags);
            fileInfo.RequiredXnViewTags = tags;
        }
    }
}