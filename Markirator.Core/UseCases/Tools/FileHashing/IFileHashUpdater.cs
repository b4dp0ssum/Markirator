using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.UseCases.Tools.FileHashing;

internal interface IFileHashUpdater
{
    Task<IReadOnlySet<Guid>> Update(IEnumerable<FileInfo> files, CancellationToken cancellationToken);
}
