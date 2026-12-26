using Markirator.Core.Reports;

namespace Markirator.Core.XnView.DataAccess.Repositories.Interfaces;

internal record XnViewImageAttributes(
    string FilePath,
    string[]? Categories,
    int? Rating);

internal record XnViewAttributesSnapshot(
    IReadOnlyList<XnViewImageAttributes> Images,
    IReadOnlyList<ReportRecord> Records);

internal interface IXnViewAttributesReader
{
    Task<XnViewAttributesSnapshot> Read(
        IReadOnlyCollection<string> filePaths,
        CancellationToken cancellationToken);
}
