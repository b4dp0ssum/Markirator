using Markirator.Core.Reports;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;

namespace Markirator.Core.XnView.Tools.RatingsAssigning;

internal interface IXnViewImageRatingsSetter
{
    Task<ReportRecord> SetRatings(IEnumerable<AssignImageTagsInfo> fileInfos, CancellationToken cancellationToken);
}
