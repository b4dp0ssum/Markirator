using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.DataAccess.ClipEmbeddings;

internal interface IClipEmbeddingsRepository
{
    Task<ClipEmbedding[]> GetForFiles(IEnumerable<Guid> fileIds, CancellationToken cancellationToken);
    Task Save(ClipEmbedding embedding, CancellationToken cancellationToken);
}
