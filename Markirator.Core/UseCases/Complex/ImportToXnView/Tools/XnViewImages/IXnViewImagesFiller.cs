using Markirator.Core.Reports;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;

namespace Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewImages;

internal interface IXnViewImagesFiller
{
    IReadOnlyList<ReportRecord> FillImages(IEnumerable<AssignImageTagsInfo> fileInfoArr);
}
