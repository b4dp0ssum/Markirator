using LinqToDB;
using LinqToDB.Async;
using LinqToDB.Data;
using Markirator.Core.DataAccess.Abstractions;
using Markirator.Core.GalleryManagement.Model;
using DirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Core.DataAccess.Sets;

internal sealed class SetsRepository(DataConnection db)
    : BaseRepository<ImageSet, SetsQueryParams>(db), ISetsRepository
{
    public override Task<Guid[]> Search(SetsQueryParams queryParams, CancellationToken cancellationToken = default)
    {
        return Table
            .Where(x => x.GalleryId == queryParams.GalleryId)
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);
    }

    public Task<ImageSet[]> GetForGallery(Guid galleryId, CancellationToken cancellationToken)
    {
        return Table
            .Where(x => x.GalleryId == galleryId)
            .OrderBy(x => x.Name)
            .ToArrayAsync(cancellationToken);
    }

    public async Task<ImageSet> Create(Guid galleryId, Guid? parentId, string name, CancellationToken cancellationToken)
    {
        name = ValidateName(name);

        await using var transaction = await Db.BeginTransactionAsync(cancellationToken);

        if (!await Db.GetTable<Gallery>().AnyAsync(x => x.Id == galleryId, cancellationToken))
            throw new InvalidOperationException("The selected gallery no longer exists.");

        if (parentId is { } id)
        {
            await RequireSet(galleryId, id, cancellationToken);

            bool isAnyExisted = await Db.GetTable<ImageSetFile>()
                .AnyAsync(x => x.SetId == id, cancellationToken);

            if (isAnyExisted)
                throw new InvalidOperationException("Remove all files from this set before creating a nested set.");
        }

        var set = new ImageSet
        {
            Id = Guid.NewGuid(),
            GalleryId = galleryId,
            ParentId = parentId,
            Name = name
        };

        await Db.InsertAsync(set, token: cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return set;
    }

    public async Task<ImageSet> Rename(Guid galleryId, Guid setId, string name, CancellationToken cancellationToken)
    {
        name = ValidateName(name);
        var set = await RequireSet(galleryId, setId, cancellationToken);

        await Table
            .Where(x => x.Id == setId && x.GalleryId == galleryId)
            .Set(x => x.Name, name)
            .UpdateAsync(cancellationToken);

        set.Name = name;

        return set;
    }

    public async Task<ImageSet> Move(Guid galleryId, Guid setId, Guid? parentId, CancellationToken cancellationToken)
    {
        await using var transaction = await Db.BeginTransactionAsync(cancellationToken);
        var set = await RequireSet(galleryId, setId, cancellationToken);

        if (parentId is { } id)
        {
            await RequireSet(galleryId, id, cancellationToken);
            var branch = GetBranch(await GetForGallery(galleryId, cancellationToken), setId);

            if (branch.Any(x => x.Id == id))
                throw new InvalidOperationException("A set cannot be moved into itself or one of its nested sets.");

            if (await Db.GetTable<ImageSetFile>().AnyAsync(x => x.SetId == id, cancellationToken))
                throw new InvalidOperationException("Remove all files from the destination set before moving a set into it.");
        }

        await Table
            .Where(x => x.Id == setId && x.GalleryId == galleryId)
            .Set(x => x.ParentId, parentId)
            .UpdateAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        set.ParentId = parentId;

        return set;
    }

    public async Task DeleteBranch(Guid galleryId, Guid setId, CancellationToken cancellationToken)
    {
        await using var transaction = await Db.BeginTransactionAsync(cancellationToken);

        await RequireSet(galleryId, setId, cancellationToken);
        var sets = await GetForGallery(galleryId, cancellationToken);
        var branch = GetBranch(sets, setId);

        foreach (var chunk in branch.Select(x => x.Id).Chunk(500))
        {
            await Db.GetTable<ImageSetFile>()
                .Where(x => chunk.Contains(x.SetId))
                .DeleteAsync(cancellationToken);

            await Table
                .Where(x => chunk.Contains(x.Id))
                .DeleteAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<ImageSet> Duplicate(Guid galleryId, Guid setId, CancellationToken cancellationToken)
    {
        await using var transaction = await Db.BeginTransactionAsync(cancellationToken);

        var original = await RequireSet(galleryId, setId, cancellationToken);
        var branch = GetBranch(await GetForGallery(galleryId, cancellationToken), setId);
        var ids = branch.ToDictionary(x => x.Id, _ => Guid.NewGuid());
        ImageSet? result = null;

        foreach (var source in branch)
        {
            var copy = new ImageSet
            {
                Id = ids[source.Id],
                GalleryId = galleryId,
                ParentId = source.Id == setId ? original.ParentId : ids[source.ParentId!.Value],
                Name = source.Id == setId ? source.Name + " (copy)" : source.Name
            };
            await Db.InsertAsync(copy, token: cancellationToken);
            if (source.Id == setId)
                result = copy;
            var links = await Db.GetTable<ImageSetFile>().Where(x => x.SetId == source.Id)
                .ToArrayAsync(cancellationToken);
            foreach (var link in links)
                await Db.InsertAsync(new ImageSetFile
                {
                    Id = Guid.NewGuid(),
                    SetId = copy.Id,
                    FileInfoId = link.FileInfoId
                }, token: cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return result!;
    }

    public async Task<FileInfo[]> GetFiles(Guid galleryId, Guid setId, CancellationToken cancellationToken)
    {
        await RequireSet(galleryId, setId, cancellationToken);

        // A parent set never aggregates files from descendants.
        if (await Table.AnyAsync(x => x.ParentId == setId, cancellationToken))
            return [];

        return await (from link in Db.GetTable<ImageSetFile>()
                      join file in Db.GetTable<FileInfo>() on link.FileInfoId equals file.Id
                      join directory in Db.GetTable<DirectoryInfo>() on file.DirectoryId equals directory.Id
                      where link.SetId == setId && directory.GalleryId == galleryId
                      orderby file.FilePath
                      select file).ToArrayAsync(cancellationToken);
    }

    public async Task AddFiles(Guid galleryId, Guid setId, Guid[] fileIds, CancellationToken cancellationToken)
    {
        await using var transaction = await Db.BeginTransactionAsync(cancellationToken);

        await RequireSet(galleryId, setId, cancellationToken);

        if (await Table.AnyAsync(x => x.ParentId == setId, cancellationToken))
            throw new InvalidOperationException("Files can only be added to a set without nested sets.");

        foreach (var chunk in fileIds.Distinct().Chunk(500))
        {
            var validIds = await (from file in Db.GetTable<FileInfo>()
                                  join directory in Db.GetTable<DirectoryInfo>() on file.DirectoryId equals directory.Id
                                  where chunk.Contains(file.Id) && directory.GalleryId == galleryId
                                  select file.Id).ToArrayAsync(cancellationToken);

            if (validIds.Length != chunk.Length)
                throw new InvalidOperationException("All selected files must belong to the current gallery.");

            var existing = await Db.GetTable<ImageSetFile>()
                .Where(x => x.SetId == setId && chunk.Contains(x.FileInfoId))
                .Select(x => x.FileInfoId).ToArrayAsync(cancellationToken);

            foreach (var id in validIds.Except(existing))
                await Db.InsertAsync(new ImageSetFile
                {
                    Id = Guid.NewGuid(),
                    SetId = setId,
                    FileInfoId = id
                }, token: cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RemoveFiles(Guid galleryId, Guid setId, Guid[] fileIds, CancellationToken cancellationToken)
    {
        await RequireSet(galleryId, setId, cancellationToken);

        foreach (var chunk in fileIds.Distinct().Chunk(500))
        {
            await Db.GetTable<ImageSetFile>()
                .Where(x => x.SetId == setId && chunk.Contains(x.FileInfoId))
                .DeleteAsync(cancellationToken);
        }
    }

    public async Task DeleteForGallery(Guid galleryId, CancellationToken cancellationToken)
    {
        await using var transaction = await Db.BeginTransactionAsync(cancellationToken);

        await Db.GetTable<ImageSetFile>()
            .Where(x => Table.Any(s => s.GalleryId == galleryId && s.Id == x.SetId))
            .DeleteAsync(cancellationToken);

        await Table
            .Where(x => x.GalleryId == galleryId)
            .DeleteAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<ImageSet> RequireSet(Guid galleryId, Guid setId, CancellationToken cancellationToken)
    {
        return await Table.FirstOrDefaultAsync(x => x.Id == setId && x.GalleryId == galleryId, cancellationToken)
            ?? throw new InvalidOperationException("The selected set does not belong to the current gallery or no longer exists.");
    }

    private static string ValidateName(string name)
    {
        return !string.IsNullOrWhiteSpace(name)
            ? name.Trim()
            : throw new ArgumentException("Set name cannot be empty.", nameof(name));
    }

    private static ImageSet[] GetBranch(ImageSet[] sets, Guid rootId)
    {
        var children = sets
            .Where(x => x.ParentId != null)
            .ToLookup(x => x.ParentId!.Value);

        var result = new List<ImageSet>();
        var pending = new Queue<ImageSet>();

        pending.Enqueue(sets.Single(x => x.Id == rootId));

        while (pending.TryDequeue(out var set))
        {
            result.Add(set);
            foreach (var child in children[set.Id])
                pending.Enqueue(child);
        }

        return [.. result];
    }
}
