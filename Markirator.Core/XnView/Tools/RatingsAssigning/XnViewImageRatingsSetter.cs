using LinqToDB;
using Markirator.Core.Reports;
using Markirator.Core.UseCases.Complex.ImportToXnView.Tools.XnViewTags;
using Markirator.Core.XnView.DataAccess;

namespace Markirator.Core.XnView.Tools.RatingsAssigning;

internal class XnViewImageRatingsSetter(XnViewDbConnectionProvider provider) : IXnViewImageRatingsSetter
{
    public async Task<ReportRecord> SetRatings(
        IEnumerable<AssignImageTagsInfo> fileInfos, CancellationToken cancellationToken)
    {
        var updatedCount = 0;

        foreach (var fileInfo in fileInfos)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (fileInfo.XnViewImage is not { } image ||
                fileInfo.TaggedImageInfo.UserRate is not { } rating ||
                image.Rating == rating)
                continue;

            updatedCount += await provider.Connection.XnViewImages
                .Where(x => x.Id == image.Id)
                .Set(x => x.Rating, rating)
                .UpdateAsync(cancellationToken);
        }

        return new ReportRecord(ReportLevel.Info, $"Updated Ratings Count: {updatedCount}");
    }
}
