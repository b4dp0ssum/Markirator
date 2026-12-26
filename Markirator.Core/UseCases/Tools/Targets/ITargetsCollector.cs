using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Tools.Targets;

internal interface ITargetsCollector
{
    Task<IReadOnlySet<Guid>> CollectFileInfoIds(Targets targets);
    Task<FileInfo[]> CollectFileInfos(Targets targets);
}