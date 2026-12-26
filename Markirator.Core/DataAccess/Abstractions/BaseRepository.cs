using LinqToDB;
using LinqToDB.Async;
using LinqToDB.Data;
using Markirator.Core.GalleryManagement.Model;

namespace Markirator.Core.DataAccess.Abstractions;

internal abstract class BaseRepository<T, TQueryParams>(DataConnection db) :
    IRepository<T, TQueryParams>
    where T : class, IIdentifiable
{
    /// <summary>
    /// Maximum rows per INSERT, limited by the number of query parameters
    /// </summary>
    private const int MaxRowsPerStatement = 500;

    /// <summary>
    /// Connection for queries against tables not owned by this repository.
    /// Derived classes use it here instead of capturing their constructor parameter again.
    /// </summary>
    protected DataConnection Db => db;

    protected ITable<T> Table => db.GetTable<T>();

    public abstract Task<Guid[]> Search(TQueryParams queryParams, CancellationToken cancellationToken = default);

    public Task<T[]> GetAll(IEnumerable<Guid>? ids = null)
    {
        IQueryable<T> query = this.Table;

        if (ids is not null)
            query = query.Where(x => ids.Contains(x.Id));

        return query.ToArrayAsync();
    }

    public Task<int> CreateOrUpdate(T item)
    {
        return db.InsertOrReplaceAsync(item);
    }

    public async Task<int> CreateMany(IEnumerable<T> items, CancellationToken cancellationToken = default)
    {
        var batch = items as IReadOnlyCollection<T> ?? items.ToArray();

        if (batch.Count == 0)
            return 0;

        // Write the batch with one INSERT in a single transaction: in SQLite, this is orders
        // of magnitude faster than committing each record separately
        var options = new BulkCopyOptions
        {
            BulkCopyType = BulkCopyType.MultipleRows,
            MaxBatchSize = MaxRowsPerStatement
        };

        var result = await db.BulkCopyAsync(options, batch, cancellationToken);

        return (int)result.RowsCopied;
    }

    public virtual Task<int> DeleteAll(IEnumerable<Guid> ids)
    {
        return this.Table.DeleteAsync(x => ids.Contains(x.Id));
    }
}
