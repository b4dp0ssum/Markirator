using Markirator.Core.DataAccess.Abstractions;
using Markirator.Core.GalleryManagement.Model;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.DataAccess.Sets;

internal sealed record SetsQueryParams(Guid GalleryId);

internal interface ISetsRepository : IRepository<ImageSet, SetsQueryParams>
{
    Task<ImageSet[]> GetForGallery(Guid galleryId, CancellationToken cancellationToken);
    Task<ImageSet> Create(Guid galleryId, Guid? parentId, string name, CancellationToken cancellationToken);
    Task<ImageSet> Rename(Guid galleryId, Guid setId, string name, CancellationToken cancellationToken);
    Task<ImageSet> Move(Guid galleryId, Guid setId, Guid? parentId, CancellationToken cancellationToken);
    Task DeleteBranch(Guid galleryId, Guid setId, CancellationToken cancellationToken);
    Task<ImageSet> Duplicate(Guid galleryId, Guid setId, CancellationToken cancellationToken);
    Task<FileInfo[]> GetFiles(Guid galleryId, Guid setId, CancellationToken cancellationToken);
    Task AddFiles(Guid galleryId, Guid setId, Guid[] fileIds, CancellationToken cancellationToken);
    Task RemoveFiles(Guid galleryId, Guid setId, Guid[] fileIds, CancellationToken cancellationToken);
    Task DeleteForGallery(Guid galleryId, CancellationToken cancellationToken);
}
