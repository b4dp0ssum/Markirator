using LinqToDB;
using LinqToDB.Data;
using Markirator.Core;
using Markirator.Core.DataAccess;
using Markirator.Core.DataAccess.Sets;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases;
using Markirator.Core.UseCases.Files.DeleteFilesByIds;
using Markirator.Core.UseCases.Galleries.DeleteGallery;
using Markirator.Core.UseCases.Sets.AddFilesToSet;
using Markirator.Core.UseCases.Sets.CreateSet;
using Markirator.Core.UseCases.Sets.DeleteSet;
using Markirator.Core.UseCases.Sets.DuplicateSet;
using Markirator.Core.UseCases.Sets.GetSetFiles;
using Markirator.Core.UseCases.Sets.GetSets;
using Markirator.Core.UseCases.Sets.MoveSet;
using Markirator.Core.UseCases.Sets.RemoveFilesFromSet;
using Markirator.Core.UseCases.Sets.RenameSet;
using Markirator.Core.UseCases.Tools.DescriptionCleanup;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using DirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests.Integration.Sets;

[TestFixture]
public class SetsIntegrationTests
{
    private string _dbPath = null!;
    private ServiceProvider _provider = null!;
    private IMarkiratorService _service = null!;
    private Guid _galleryId;
    private Guid _otherGalleryId;
    private Guid _fileId;
    private Guid _otherFileId;

    [SetUp]
    public void SetUp()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"markirator_sets_{Guid.NewGuid():N}.db");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataAccessWithDbPath(_dbPath);
        services.AddUseCases();
        services.AddSingleton(Substitute.For<IDescriptionCleaner>());
        services.AddSingleton<IMarkiratorService, MarkiratorService>();
        _provider = services.BuildServiceProvider();
        _provider.GetRequiredService<IDbInitializer>().Initialize();
        _service = _provider.GetRequiredService<IMarkiratorService>();
        _galleryId = Guid.NewGuid();
        _otherGalleryId = Guid.NewGuid();
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        db.Insert(Gallery.Build(_galleryId, "Gallery", null, @"C:\images"));
        db.Insert(Gallery.Build(_otherGalleryId, "Other", null, @"C:\other"));
        _fileId = InsertFile(db, _galleryId, @"C:\images\photo.jpg");
        _otherFileId = InsertFile(db, _otherGalleryId, @"C:\other\photo.jpg");
    }

    [TearDown]
    public void TearDown()
    {
        _provider.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }

    [Test]
    public async Task SearchWithoutToken_ReturnsOnlySetsFromRequestedGallery()
    {
        // Arrange
        var root = await Create("Root");
        var child = await Create("Child", root.Id);
        await _service.CreateSet(new CreateSet_Params(_otherGalleryId, null, "Other"));
        using var scope = _provider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<ISetsRepository>();

        // Act
        var ids = await repository.Search(new SetsQueryParams(_galleryId));

        // Assert
        Assert.That(ids, Is.EquivalentTo(new[] { root.Id, child.Id }));
    }

    [Test]
    public async Task SearchWithCancelledToken_ThrowsOperationCanceledException()
    {
        // Arrange
        await Create("Set");
        using var scope = _provider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<ISetsRepository>();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        // Act
        var error = Assert.CatchAsync<OperationCanceledException>(
            async () => await repository.Search(new SetsQueryParams(_galleryId), cancellation.Token));

        // Assert
        Assert.That(error!.CancellationToken, Is.EqualTo(cancellation.Token));
    }

    [Test]
    public async Task CreateAndRenameHierarchy_PersistsOnlyInItsGallery()
    {
        // Arrange
        var root = await Create("Root");
        var child = await Create("Child", root.Id);

        // Act
        await _service.RenameSet(new RenameSet_Params(_galleryId, child.Id, " Renamed "));
        var sets = await _service.GetSets(new GetSets_Params(_galleryId));
        var otherSets = await _service.GetSets(new GetSets_Params(_otherGalleryId));

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(sets, Has.Length.EqualTo(2));
            Assert.That(sets.Single(x => x.Id == child.Id).Name, Is.EqualTo("Renamed"));
            Assert.That(sets.Single(x => x.Id == child.Id).ParentId, Is.EqualTo(root.Id));
            Assert.That(otherSets, Is.Empty);
        });
    }

    [Test]
    public async Task AddingFilesTwice_DoesNotDuplicateMembership()
    {
        // Arrange
        var set = await Create("Set");

        // Act
        await Add(set.Id, [_fileId, _fileId]);
        await Add(set.Id, [_fileId]);
        var files = await Files(set.Id);

        // Assert
        Assert.That(files.Select(x => x.Id), Is.EqualTo(new[] { _fileId }));
    }

    [Test]
    public async Task CreatingChildInPopulatedSet_IsRejectedWithoutChangingHierarchy()
    {
        // Arrange
        var set = await Create("Set");
        await Add(set.Id, [_fileId]);

        // Act
        var error = Assert.ThrowsAsync<InvalidOperationException>(async () => await Create("Child", set.Id));

        // Assert
        Assert.That(error!.Message, Does.Contain("Remove all files"));
        Assert.That(await _service.GetSets(new GetSets_Params(_galleryId)), Has.Length.EqualTo(1));
        Assert.That(await Files(set.Id), Has.Length.EqualTo(1));
    }

    [Test]
    public async Task AddingFilesToParent_IsRejectedAndParentShowsNoFiles()
    {
        // Arrange
        var parent = await Create("Parent");
        var leaf = await Create("Leaf", parent.Id);
        await Add(leaf.Id, [_fileId]);

        // Act
        Assert.ThrowsAsync<InvalidOperationException>(async () => await Add(parent.Id, [_fileId]));
        var parentFiles = await Files(parent.Id);

        // Assert
        Assert.That(parentFiles, Is.Empty);
        Assert.That(await Files(leaf.Id), Has.Length.EqualTo(1));
    }

    [Test]
    public async Task AddingFilesFromAnotherGallery_RollsBackEntireBatch()
    {
        // Arrange
        var set = await Create("Set");

        // Act
        Assert.ThrowsAsync<InvalidOperationException>(async () => await Add(set.Id, [_fileId, _otherFileId]));

        // Assert
        Assert.That(await Files(set.Id), Is.Empty);
    }

    [Test]
    public async Task InvalidFileAfterFirstChunk_RollsBackPreviouslyInsertedMemberships()
    {
        // Arrange
        var set = await Create("Set");
        var files = new List<Guid>();
        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
            var directoryId = db.GetTable<FileInfo>().Single(x => x.Id == _fileId).DirectoryId;
            using var transaction = db.BeginTransaction();
            for (var i = 0; i < 501; i++)
            {
                var file = FileInfo.Build(null, directoryId, $@"C:\images\photo-{i}.jpg");
                db.Insert(file);
                files.Add(file.Id);
            }
            transaction.Commit();
        }
        files.Add(_otherFileId);

        // Act
        Assert.ThrowsAsync<InvalidOperationException>(async () => await Add(set.Id, files.ToArray()));

        // Assert
        Assert.That(await Files(set.Id), Is.Empty);
    }

    [Test]
    public async Task AccessingSetThroughAnotherGallery_IsRejected()
    {
        // Arrange
        var set = await Create("Set");

        // Act
        Assert.ThrowsAsync<InvalidOperationException>(async () => await _service.CreateSet(
            new CreateSet_Params(_otherGalleryId, set.Id, "Child")));
        Assert.ThrowsAsync<InvalidOperationException>(async () => await _service.RenameSet(
            new RenameSet_Params(_otherGalleryId, set.Id, "Wrong")));
        Assert.ThrowsAsync<InvalidOperationException>(async () => await _service.DeleteSet(
            new DeleteSet_Params(_otherGalleryId, set.Id)));
        Assert.ThrowsAsync<InvalidOperationException>(async () => await _service.DuplicateSet(
            new DuplicateSet_Params(_otherGalleryId, set.Id)));
        Assert.ThrowsAsync<InvalidOperationException>(async () => await _service.GetSetFiles(
            new GetSetFiles_Params(_otherGalleryId, set.Id)));
        Assert.ThrowsAsync<InvalidOperationException>(async () => await _service.RemoveFilesFromSet(
            new RemoveFilesFromSet_Params(_otherGalleryId, set.Id, [_fileId])));

        // Assert
        Assert.That((await _service.GetSets(new GetSets_Params(_galleryId))).Single().Name, Is.EqualTo("Set"));
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task EmptyName_IsRejected(string name)
    {
        // Arrange
        var set = await Create("Set");

        // Act
        Assert.ThrowsAsync<ArgumentException>(async () => await Create(name));
        Assert.ThrowsAsync<ArgumentException>(async () => await _service.RenameSet(
            new RenameSet_Params(_galleryId, set.Id, name)));

        // Assert
        Assert.That(await _service.GetSets(new GetSets_Params(_galleryId)), Has.Length.EqualTo(1));
    }

    [Test]
    public async Task RemoveFromOneSet_PreservesFileAttributesAndOtherMemberships()
    {
        // Arrange
        var first = await Create("First");
        var second = await Create("Second");
        await Add(first.Id, [_fileId]);
        await Add(second.Id, [_fileId]);
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        db.Insert(new FileAttribute { Id = Guid.NewGuid(), FileInfoId = _fileId, Name = "Tag", Value = "cat" });

        // Act
        await _service.RemoveFilesFromSet(new RemoveFilesFromSet_Params(_galleryId, first.Id, [_fileId]));

        // Assert
        Assert.That(await Files(first.Id), Is.Empty);
        Assert.That(await Files(second.Id), Has.Length.EqualTo(1));
        Assert.That(db.GetTable<FileInfo>().Count(x => x.Id == _fileId), Is.EqualTo(1));
        Assert.That(db.GetTable<FileAttribute>().Count(x => x.FileInfoId == _fileId), Is.EqualTo(1));
    }

    [Test]
    public async Task DuplicatingBranch_CopiesHierarchyAndIndependentMemberships()
    {
        // Arrange
        var root = await Create("Root");
        var middle = await Create("Middle", root.Id);
        var leaf = await Create("Leaf", middle.Id);
        await Create("Empty", root.Id);
        await Add(leaf.Id, [_fileId]);

        // Act
        var copy = await _service.DuplicateSet(new DuplicateSet_Params(_galleryId, root.Id));
        var sets = await _service.GetSets(new GetSets_Params(_galleryId));
        var copiedMiddle = sets.Single(x => x.ParentId == copy.Id && x.Name == "Middle");
        var copiedLeaf = sets.Single(x => x.ParentId == copiedMiddle.Id);
        await _service.RemoveFilesFromSet(new RemoveFilesFromSet_Params(_galleryId, copiedLeaf.Id, [_fileId]));

        // Assert
        Assert.That(copy.ParentId, Is.Null);
        Assert.That(sets, Has.Length.EqualTo(8));
        Assert.That(sets.Count(x => x.ParentId == copy.Id), Is.EqualTo(2));
        Assert.That(await Files(leaf.Id), Has.Length.EqualTo(1));
        Assert.That(await Files(copiedLeaf.Id), Is.Empty);
    }

    [Test]
    public async Task DuplicatingLeaf_CreatesSiblingWithSameFiles()
    {
        // Arrange
        var root = await Create("Root");
        var leaf = await Create("Leaf", root.Id);
        await Add(leaf.Id, [_fileId]);

        // Act
        var copy = await _service.DuplicateSet(new DuplicateSet_Params(_galleryId, leaf.Id));

        // Assert
        Assert.That(copy.Id, Is.Not.EqualTo(leaf.Id));
        Assert.That(copy.ParentId, Is.EqualTo(root.Id));
        Assert.That((await Files(copy.Id)).Single().Id, Is.EqualTo(_fileId));
    }

    [Test]
    public async Task DeletingBranch_RemovesDescendantsAndLinksButNotFilesOrSibling()
    {
        // Arrange
        var root = await Create("Root");
        var child = await Create("Child", root.Id);
        var leaf = await Create("Leaf", child.Id);
        var sibling = await Create("Sibling", root.Id);
        await Add(leaf.Id, [_fileId]);
        await Add(sibling.Id, [_fileId]);

        // Act
        await _service.DeleteSet(new DeleteSet_Params(_galleryId, child.Id));

        // Assert
        var sets = await _service.GetSets(new GetSets_Params(_galleryId));
        Assert.That(sets.Select(x => x.Id), Is.EquivalentTo(new[] { root.Id, sibling.Id }));
        Assert.That(await Files(sibling.Id), Has.Length.EqualTo(1));
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        Assert.That(db.GetTable<ImageSetFile>().Count(), Is.EqualTo(1));
        Assert.That(db.GetTable<FileInfo>().Any(x => x.Id == _fileId), Is.True);
    }

    [Test]
    public async Task DeletingIndexedFile_RemovesMembershipsAndAllowsNestedSet()
    {
        // Arrange
        var set = await Create("Set");
        await Add(set.Id, [_fileId]);

        // Act
        await _service.DeleteFilesByIds(new DeleteFilesByIds_Params([_fileId]));
        var child = await Create("Child", set.Id);

        // Assert
        Assert.That(child.ParentId, Is.EqualTo(set.Id));
        using var scope = _provider.CreateScope();
        Assert.That(scope.ServiceProvider.GetRequiredService<DataConnection>().GetTable<ImageSetFile>().Count(), Is.Zero);
    }

    [Test]
    public async Task DeletingGallery_RemovesOnlyItsSetsAndLinks()
    {
        // Arrange
        var root = await Create("Root");
        var leaf = await Create("Leaf", root.Id);
        await Add(leaf.Id, [_fileId]);
        var other = await _service.CreateSet(new CreateSet_Params(_otherGalleryId, null, "Other"));
        await _service.AddFilesToSet(new AddFilesToSet_Params(_otherGalleryId, other.Id, [_otherFileId]));

        // Act
        await _service.DeleteGallery(new DeleteGallery_CaseRequest(_galleryId));

        // Assert
        Assert.That(await _service.GetSets(new GetSets_Params(_galleryId)), Is.Empty);
        Assert.That(await _service.GetSetFiles(new GetSetFiles_Params(_otherGalleryId, other.Id)), Has.Length.EqualTo(1));
        using var scope = _provider.CreateScope();
        Assert.That(scope.ServiceProvider.GetRequiredService<DataConnection>().GetTable<ImageSetFile>().Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task CanceledCreation_DoesNotPersistSet()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        Assert.That(async () => await _service.CreateSet(
            new CreateSet_Params(_galleryId, null, "Canceled"), cts.Token), Throws.InstanceOf<OperationCanceledException>());

        // Assert
        Assert.That(await _service.GetSets(new GetSets_Params(_galleryId)), Is.Empty);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task MovingSet_PreservesBranchIdsFilesAndAttributes(bool hasChildren)
    {
        // Arrange
        var oldParent = await Create("Old");
        var moved = await Create("Moved", oldParent.Id);
        var leaf = hasChildren ? await Create("Leaf", moved.Id) : moved;
        var destination = await Create("Destination");
        await Create("Existing child", destination.Id);
        await Add(leaf.Id, [_fileId]);
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        var linkId = db.GetTable<ImageSetFile>().Single().Id;
        db.Insert(new FileAttribute { Id = Guid.NewGuid(), FileInfoId = _fileId, Name = "Tag", Value = "cat" });
        var before = await _service.GetSets(new GetSets_Params(_galleryId));

        // Act
        var result = await _service.MoveSet(new MoveSet_Params(_galleryId, moved.Id, destination.Id));
        var after = await _service.GetSets(new GetSets_Params(_galleryId));
        await Add(oldParent.Id, [_fileId]);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.Id, Is.EqualTo(moved.Id));
            Assert.That(result.ParentId, Is.EqualTo(destination.Id));
            Assert.That(after.Select(x => x.Id), Is.EquivalentTo(before.Select(x => x.Id)));
            Assert.That(after.Single(x => x.Id == moved.Id).ParentId, Is.EqualTo(destination.Id));
            Assert.That(after.Single(x => x.Id == leaf.Id).ParentId, Is.EqualTo(hasChildren ? moved.Id : destination.Id));
            Assert.That(db.GetTable<ImageSetFile>().Single(x => x.SetId == leaf.Id).Id, Is.EqualTo(linkId));
            Assert.That(db.GetTable<FileAttribute>().Count(x => x.FileInfoId == _fileId), Is.EqualTo(1));
        });
        Assert.That((await Files(leaf.Id)).Single().Id, Is.EqualTo(_fileId));
        Assert.That(await Files(destination.Id), Is.Empty);
        Assert.That(await Files(oldParent.Id), Has.Length.EqualTo(1), "The old parent becomes a leaf again.");
    }

    [Test]
    public async Task MovingBranchToRoot_PersistsNewRootAndKeepsDescendants()
    {
        // Arrange
        var root = await Create("Root");
        var child = await Create("Child", root.Id);
        var leaf = await Create("Leaf", child.Id);
        await Add(leaf.Id, [_fileId]);

        // Act
        await _service.MoveSet(new MoveSet_Params(_galleryId, child.Id, null));
        var sets = await _service.GetSets(new GetSets_Params(_galleryId));

        // Assert
        Assert.That(sets.Single(x => x.Id == child.Id).ParentId, Is.Null);
        Assert.That(sets.Single(x => x.Id == leaf.Id).ParentId, Is.EqualTo(child.Id));
        Assert.That(await Files(leaf.Id), Has.Length.EqualTo(1));
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public async Task MovingIntoOwnBranch_IsRejectedWithoutChangingHierarchy(int depth)
    {
        // Arrange
        var root = await Create("Root");
        var child = await Create("Child", root.Id);
        var leaf = await Create("Leaf", child.Id);
        var target = new[] { root, child, leaf }[depth];

        // Act
        Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await _service.MoveSet(new MoveSet_Params(_galleryId, root.Id, target.Id)));
        var sets = await _service.GetSets(new GetSets_Params(_galleryId));

        // Assert
        Assert.That(sets.Single(x => x.Id == root.Id).ParentId, Is.Null);
        Assert.That(sets.Single(x => x.Id == child.Id).ParentId, Is.EqualTo(root.Id));
        Assert.That(sets.Single(x => x.Id == leaf.Id).ParentId, Is.EqualTo(child.Id));
    }

    [Test]
    public async Task MovingIntoPopulatedSet_IsRejectedWithoutChangingHierarchyOrFiles()
    {
        // Arrange
        var root = await Create("Root");
        var moved = await Create("Moved", root.Id);
        var destination = await Create("Populated");
        await Add(destination.Id, [_fileId]);

        // Act
        var error = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await _service.MoveSet(new MoveSet_Params(_galleryId, moved.Id, destination.Id)));

        // Assert
        Assert.That(error!.Message, Does.Contain("Remove all files"));
        Assert.That((await _service.GetSets(new GetSets_Params(_galleryId))).Single(x => x.Id == moved.Id).ParentId,
            Is.EqualTo(root.Id));
        Assert.That(await Files(destination.Id), Has.Length.EqualTo(1));
    }

    [Test]
    public async Task MovingAcrossGalleriesOrUsingMissingIds_IsRejected()
    {
        // Arrange
        var set = await Create("Set");
        var other = await _service.CreateSet(new CreateSet_Params(_otherGalleryId, null, "Other"));

        // Act
        Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await _service.MoveSet(new MoveSet_Params(_galleryId, set.Id, other.Id)));
        Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await _service.MoveSet(new MoveSet_Params(_otherGalleryId, set.Id, null)));
        Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await _service.MoveSet(new MoveSet_Params(_galleryId, set.Id, Guid.NewGuid())));
        Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await _service.MoveSet(new MoveSet_Params(_galleryId, Guid.NewGuid(), null)));

        // Assert
        Assert.That((await _service.GetSets(new GetSets_Params(_galleryId))).Single().ParentId, Is.Null);
        Assert.That((await _service.GetSets(new GetSets_Params(_otherGalleryId))).Single().ParentId, Is.Null);
    }

    [Test]
    public async Task MovingToSameParent_IsIdempotent()
    {
        // Arrange
        var root = await Create("Root");
        var leaf = await Create("Leaf", root.Id);
        await Add(leaf.Id, [_fileId]);

        // Act
        await _service.MoveSet(new MoveSet_Params(_galleryId, root.Id, null));
        await _service.MoveSet(new MoveSet_Params(_galleryId, leaf.Id, root.Id));

        // Assert
        Assert.That(await _service.GetSets(new GetSets_Params(_galleryId)), Has.Length.EqualTo(2));
        Assert.That(await Files(leaf.Id), Has.Length.EqualTo(1));
    }

    [Test]
    public async Task CanceledMove_PreservesOriginalParent()
    {
        // Arrange
        var root = await Create("Root");
        var child = await Create("Child", root.Id);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        Assert.That(async () => await _service.MoveSet(new MoveSet_Params(_galleryId, child.Id, null), cts.Token),
            Throws.InstanceOf<OperationCanceledException>());

        // Assert
        Assert.That((await _service.GetSets(new GetSets_Params(_galleryId))).Single(x => x.Id == child.Id).ParentId,
            Is.EqualTo(root.Id));
    }

    private Task<ImageSet> Create(string name, Guid? parentId = null) =>
        _service.CreateSet(new CreateSet_Params(_galleryId, parentId, name));

    private Task Add(Guid setId, Guid[] ids) =>
        _service.AddFilesToSet(new AddFilesToSet_Params(_galleryId, setId, ids));

    private Task<FileInfo[]> Files(Guid setId) =>
        _service.GetSetFiles(new GetSetFiles_Params(_galleryId, setId));

    private static Guid InsertFile(DataConnection db, Guid galleryId, string path)
    {
        var directory = DirectoryInfo.BuildNew(galleryId, Path.GetDirectoryName(path)!);
        db.Insert(directory);
        var file = FileInfo.Build(null, directory.Id, path);
        db.Insert(file);
        return file.Id;
    }
}
