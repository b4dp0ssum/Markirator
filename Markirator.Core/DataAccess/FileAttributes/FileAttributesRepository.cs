using LinqToDB;
using LinqToDB.Async;
using LinqToDB.Data;
using Markirator.Core.DataAccess.Abstractions;
using Markirator.Core.GalleryManagement.Model;
using System.Globalization;

namespace Markirator.Core.DataAccess.FileAttributes;

internal class FileAttributesRepository(DataConnection db) :
    BaseRepository<FileAttribute, FileAttributesQueryParams>(db),
    IFileAttributesRepository
{
    public async Task<int> ImportXnViewAttributes(
        IReadOnlyCollection<XnViewFileAttributes> files,
        bool updateExisting,
        CancellationToken cancellationToken)
    {
        await using var transaction = await this.Db.BeginTransactionAsync(cancellationToken);
        var changes = 0;

        foreach (var batch in files.Chunk(200))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var ids = batch.Select(x => x.FileId).ToArray();
            var found = await this.Db
                .GetTable<GalleryManagement.Model.FileInfo>()
                .CountAsync(x => ids.Contains(x.Id), cancellationToken);

            if (found != ids.Length)
                throw new InvalidOperationException("Some selected files are no longer indexed. Refresh the file list.");

            var existing = await this.Table
                .Where(x => ids.Contains(x.FileInfoId))
                .ToArrayAsync(cancellationToken);
            var byFile = existing.ToLookup(x => x.FileInfoId);

            foreach (var file in batch)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var desired = new HashSet<(string Name, string Value)>();
                if (file.Categories is not null)
                {
                    foreach (var category in file.Categories)
                        desired.Add(("XnView_Tag", category));
                }

                var hasRating = byFile[file.FileId].Any(x =>
                    string.Equals(x.Name, "UserRate", StringComparison.OrdinalIgnoreCase));

                if (file.Rating is not null && (updateExisting || !hasRating))
                    desired.Add(("UserRate", file.Rating.Value.ToString(CultureInfo.InvariantCulture)));

                foreach (var attribute in byFile[file.FileId])
                {
                    string? name = null;
                    if (string.Equals(attribute.Name, "XnView_Tag", StringComparison.OrdinalIgnoreCase))
                        name = "XnView_Tag";
                    else if (string.Equals(attribute.Name, "UserRate", StringComparison.OrdinalIgnoreCase))
                        name = "UserRate";

                    if (name is null)
                        continue;

                    var managed = (name == "XnView_Tag" && file.Categories is not null) ||
                                  (name == "UserRate" && file.Rating is not null);

                    if (!managed)
                        continue;

                    if (attribute.Value is not null && desired.Remove((name, attribute.Value)))
                        continue;

                    if (updateExisting)
                        changes += await this.Table
                            .Where(x => x.Id == attribute.Id)
                            .DeleteAsync(cancellationToken);
                }

                foreach (var (name, value) in desired)
                {
                    var attribute = FileAttribute.Build(id: null, fileInfoId: file.FileId, name: name, value: value);
                    changes += await this.Db.InsertAsync(attribute, token: cancellationToken);
                }
            }
        }

        await transaction.CommitAsync(cancellationToken);

        return changes;
    }

    public async Task<int> AddMissing(
        Guid[] fileIds,
        IReadOnlyCollection<FileAttribute> attributes,
        CancellationToken cancellationToken)
    {
        await using var transaction = await this.Db.BeginTransactionAsync(cancellationToken);
        var count = 0;

        // Keep IN queries below SQLite's parameter limit, even for large selections.
        foreach (var batch in fileIds.Distinct().Chunk(200))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var found = await this.Db
                .GetTable<GalleryManagement.Model.FileInfo>()
                .CountAsync(x => batch.Contains(x.Id), cancellationToken);

            if (found != batch.Length)
                throw new InvalidOperationException("Some selected files are no longer indexed. Refresh the file list.");

            var existing = await this.Table
                .Where(x => batch.Contains(x.FileInfoId))
                .ToArrayAsync(cancellationToken);

            var keys = existing
                .Select(x => (x.FileInfoId, x.Name, x.Value))
                .ToHashSet();

            foreach (var fileId in batch)
            {
                foreach (var attribute in attributes)
                {
                    if (!keys.Add((fileId, attribute.Name, attribute.Value)))
                        continue;

                    var fileAttribute = FileAttribute.Build(
                        id: null,
                        fileInfoId: fileId,
                        name: attribute.Name!,
                        value: attribute.Value!);

                    await this.Db.InsertAsync(fileAttribute, token: cancellationToken);

                    count++;
                }
            }
        }
        await transaction.CommitAsync(cancellationToken);
        return count;
    }

    public async Task<int> CopyMissing(Guid sourceFileId, Guid targetFileId, CancellationToken cancellationToken)
    {
        await using var transaction = await this.Db.BeginTransactionAsync(cancellationToken);

        var source = await this.Table
            .Where(x => x.FileInfoId == sourceFileId)
            .ToArrayAsync(cancellationToken);

        var existing = await this.Table
            .Where(x => x.FileInfoId == targetFileId)
            .ToArrayAsync(cancellationToken);

        var keys = existing
            .Select(x => (x.Name, x.Value))
            .ToHashSet();

        var count = 0;

        foreach (var attribute in source)
        {
            if (!keys.Add((attribute.Name, attribute.Value)))
                continue;

            await this.Db.InsertAsync(new FileAttribute
            {
                Id = Guid.NewGuid(),
                FileInfoId = targetFileId,
                Name = attribute.Name,
                Value = attribute.Value,
                Timestamp = attribute.Timestamp
            }, token: cancellationToken);
            count++;
        }

        await transaction.CommitAsync(cancellationToken);

        return count;
    }

    public override Task<Guid[]> Search(FileAttributesQueryParams queryParams, CancellationToken cancellationToken = default)
    {
        IQueryable<FileAttribute> query = this.Table;

        if (queryParams.FileInfoIds is not null)
            query = query.Where(x => queryParams.FileInfoIds.Contains(x.FileInfoId));

        if (queryParams.Name is not null)
            query = query.Where(x => x.Name == queryParams.Name);

        if (queryParams.Value is not null)
            query = query.Where(x => x.Value == queryParams.Value);

        return query
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);
    }

    public async Task<string[]> GetDistinctValues(IEnumerable<string> excludedNames)
    {
        var values = await ExcludeNames(this.Table, excludedNames)
            .Where(x => x.Value != null && x.Value != "")
            .Select(x => x.Value!)
            .Distinct()
            .ToArrayAsync();

        // Sort in memory: SQLite ORDER BY compares bytes, placing "Zebra" before "apple"
        Array.Sort(values, StringComparer.OrdinalIgnoreCase);

        return values;
    }

    public Task<Guid[]> GetFileIdsByValue(string value, IEnumerable<string> excludedNames)
    {
        // A user-entered tag need not match the casing of the tag saved by the model
        var normalized = value.ToLowerInvariant();

        return ExcludeNames(this.Table, excludedNames)
            .Where(x => x.Value != null && x.Value.ToLower() == normalized)
            .Select(x => x.FileInfoId)
            .Distinct()
            .ToArrayAsync();
    }

    public Task<Guid[]> GetFileIdsByName(string name, string? value, CancellationToken cancellationToken)
    {
        var normalizedName = name.ToLowerInvariant();

        var query = this.Table
            .Where(x =>
                x.Name != null &&
                x.Name.ToLower() == normalizedName);

        if (value is not null)
        {
            var normalizedValue = value.ToLowerInvariant();

            query = query
                .Where(x =>
                    x.Value != null &&
                    x.Value.ToLower() == normalizedValue);
        }

        return query
            .Select(x => x.FileInfoId)
            .Distinct()
            .ToArrayAsync(cancellationToken);
    }

    private static IQueryable<FileAttribute> ExcludeNames(IQueryable<FileAttribute> query, IEnumerable<string> excludedNames)
    {
        var excluded = excludedNames as string[] ?? [.. excludedNames];

        return excluded.Length == 0
            ? query
            : query.Where(x => x.Name == null || !excluded.Contains(x.Name));
    }
}
