using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.DataAccess.PerceptualHashes;

internal interface IPerceptualHashesRepository
{
    Task<PerceptualImageHash[]> GetForFiles(IEnumerable<Guid> fileIds, CancellationToken cancellationToken);
    Task Save(PerceptualImageHash hash, CancellationToken cancellationToken);
}
