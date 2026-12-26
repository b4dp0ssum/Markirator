using Markirator.Core.XnView.Entities;

namespace Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;

internal interface IRequiredXnViewTagsFiller
{
    void FillRequiredXnViewTags(IEnumerable<AssignImageTagsInfo> fileInfoArr, XnViewTagsDictionary tagsDict);
}