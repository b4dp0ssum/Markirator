using Markirator.Core.Reports;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;

namespace Markirator.Core.XnView.Tools.TagsAssigning;

/// <summary>
/// Tool for assigning tags to selected images
/// </summary>
internal interface IXnViewImageTagsSetter
{
    Task<ReportRecord> SetTags(IEnumerable<AssignImageTagsInfo> fileInfoArr);
}