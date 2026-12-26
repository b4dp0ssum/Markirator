using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.DataAccess.Abstractions;

internal interface IRepository<T, TQueryParams> where T : class, IIdentifiable
{
    Task<Guid[]> Search(TQueryParams queryParams, CancellationToken cancellationToken = default);
    Task<int> CreateOrUpdate(T item);
    Task<int> CreateMany(IEnumerable<T> items, CancellationToken cancellationToken = default);
    Task<int> DeleteAll(IEnumerable<Guid> ids);
    Task<T[]> GetAll(IEnumerable<Guid>? ids = null);
}
