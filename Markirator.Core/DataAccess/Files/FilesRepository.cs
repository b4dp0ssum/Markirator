using LinqToDB;
using LinqToDB.Async;
using LinqToDB.Data;
using Markirator.Core.DataAccess.Abstractions;
using Markirator.Core.GalleryManagement.Model;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.DataAccess.Files;

internal class FilesRepository(DataConnection db) :
    BaseRepository<FileInfo, FileInfoQueryParams>(db),
    IFilesRepository
{
    public override async Task<int> DeleteAll(IEnumerable<Guid> ids)
    {
        var deleted = 0;
        await using var transaction = await Db.BeginTransactionAsync();

        foreach (var chunk in ids.Distinct().Chunk(500))
        {
            await Db.GetTable<ImageSetFile>().Where(x => chunk.Contains(x.FileInfoId)).DeleteAsync();
            await Db.GetTable<ClipEmbedding>().Where(x => chunk.Contains(x.Id)).DeleteAsync();
            await Db.GetTable<PerceptualImageHash>().Where(x => chunk.Contains(x.Id)).DeleteAsync();
            deleted += await base.DeleteAll(chunk);
        }

        await transaction.CommitAsync();

        return deleted;
    }

    public async Task UpdateHashes(IEnumerable<FileInfo> files, CancellationToken cancellationToken)
    {
        foreach (var chunk in files.Chunk(300))
        {
            await using var transaction = await this.Db.BeginTransactionAsync(cancellationToken);

            foreach (var file in chunk)
            {
                await this.Table.Where(x => x.Id == file.Id)
                    .Set(x => x.ContentHash, file.ContentHash)
                    .Set(x => x.HashLength, file.HashLength)
                    .Set(x => x.HashLastWriteTicks, file.HashLastWriteTicks)
                    .UpdateAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
    }

    public override Task<Guid[]> Search(FileInfoQueryParams queryParams, CancellationToken cancellationToken = default)
    {
        IQueryable<FileInfo> query = this.Table;

        if (queryParams.DirectoryIds is not null)
            query = query.Where(x => queryParams.DirectoryIds.Contains(x.DirectoryId));

        if (queryParams.FilePaths is not null)
            query = query.Where(x => queryParams.FilePaths.Contains(x.FilePath));

        return query
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);
    }

    public async Task<Dictionary<Guid, int>> GetCountsByDirectoryIds(IEnumerable<Guid> directoryIds)
    {
        var ids = directoryIds.ToArray();

        var rows = await this.Table
            .Where(x => ids.Contains(x.DirectoryId))
            .GroupBy(x => x.DirectoryId)
            .Select(g => new { DirectoryId = g.Key, Count = g.Count() })
            .ToArrayAsync();

        return rows.ToDictionary(x => x.DirectoryId, x => x.Count);
    }

    public async Task<Dictionary<Guid, int>> GetTaggedCountsByDirectoryIds(IEnumerable<Guid> directoryIds)
    {
        var ids = directoryIds.ToArray();
        if (ids.Length == 0)
            return [];

        var files = await this.Table
            .Where(f => ids.Contains(f.DirectoryId))
            .Select(f => new { f.Id, f.DirectoryId })
            .ToArrayAsync();

        if (files.Length == 0)
            return [];

        var fileIds = files.Select(f => f.Id).ToArray();

        var taggedFileIds = await this.Db.GetTable<FileAttribute>()
            .Where(a => fileIds.Contains(a.FileInfoId))
            .Select(a => a.FileInfoId)
            .Distinct()
            .ToArrayAsync();

        var taggedSet = taggedFileIds.ToHashSet();

        return files
            .Where(f => taggedSet.Contains(f.Id))
            .GroupBy(f => f.DirectoryId)
            .ToDictionary(g => g.Key, g => g.Count());
    }
}
