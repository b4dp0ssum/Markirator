using Markirator.Core.Reports;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;

namespace Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewFolders;

internal interface IXnViewFoldersFiller
{
    IReadOnlyList<ReportRecord> FillFolders(IReadOnlyList<AssignImageTagsInfo> fileInfoArr);
}
