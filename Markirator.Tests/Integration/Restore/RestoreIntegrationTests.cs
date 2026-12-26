using LinqToDB;
using LinqToDB.Data;
using Markirator.App.ViewModels;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Galleries;
using Markirator.Core;
using Markirator.Core.DataAccess;
using Markirator.Core.FileSystem;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases;
using Markirator.Core.UseCases.Complex.FindRestoreMatches;
using Markirator.Core.UseCases.Complex.ReindexPath;
using Markirator.Core.UseCases.Tools.Targets;
using Markirator.Core.VectorStore;
using Markirator.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using CoreDirectory = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using CoreFile = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests.Integration.Restore;

[TestFixture]
public class RestoreIntegrationTests
{
    private string _root = null!;
    private string _galleryRoot = null!;
    private ServiceProvider _provider = null!;
    private IMarkiratorService _service = null!;
    private Guid _gallery;
    private Guid _otherGallery;

    [SetUp]
    public void SetUp()
    {
        _root = Path.Combine(Path.GetTempPath(), "markirator_restore_" + Guid.NewGuid().ToString("N"));
        _galleryRoot = Path.Combine(_root, "gallery");
        Directory.CreateDirectory(_galleryRoot);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataAccessWithDbPath(Path.Combine(_root, "test.db"));
        services.AddUseCases();
        services.AddSingleton<IFileSystemManager, FileSystemManager>();
        services.AddSingleton<IDescriptionVectorStore>(new FakeDescriptionVectorStore());
        services.AddSingleton<IMarkiratorService, MarkiratorService>();
        _provider = services.BuildServiceProvider();
        _provider.GetRequiredService<IDbInitializer>().Initialize();
        _service = _provider.GetRequiredService<IMarkiratorService>();
        _gallery = Guid.NewGuid();
        _otherGallery = Guid.NewGuid();
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        db.Insert(Gallery.Build(_gallery, "First", null, _galleryRoot));
        db.Insert(Gallery.Build(_otherGallery, "Second", null, Path.Combine(_root, "other")));
    }

    [TearDown]
    public void TearDown()
    {
        _provider.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_root, true);
    }

    private CoreFile AddFile(string relativePath, string content = "same bytes", Guid? gallery = null,
        params (string? Name, string? Value)[] attributes)
    {
        var path = Path.Combine(_galleryRoot, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        var directory = CoreDirectory.BuildNew(gallery ?? _gallery, Path.GetDirectoryName(path)!);
        db.Insert(directory);
        var file = CoreFile.Build(null, directory.Id, path);
        db.Insert(file);
        foreach (var (name, value) in attributes)
            db.Insert(new FileAttribute
            {
                Id = Guid.NewGuid(),
                FileInfoId = file.Id,
                Name = name,
                Value = value,
                Timestamp = new DateTime(2025, 1, 2)
            });
        return file;
    }

    private Task<FindRestoreMatches_Result> Find(CoreFile file, RestoreScope? scope = null) =>
        _service.FindRestoreMatches(new(new Targets(null, null, [file.Id]), scope ?? new()));

    private FileAttribute[] Attributes(Guid fileId)
    {
        using var scope = _provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<DataConnection>()
            .GetTable<FileAttribute>().Where(x => x.FileInfoId == fileId).ToArray();
    }

    [TestCase(null, false, "gallery")]
    [TestCase("", false, "gallery")]
    [TestCase(" \t ", false, "gallery")]
    [TestCase("", true, "gallery")]
    [TestCase("Phone", false, "Phone")]
    public async Task GetRestoreScopes_UsesGalleryDisplayNameForGalleryAndDirectoryLabels(
        string? galleryName,
        bool trailingSeparator,
        string expectedName)
    {
        // Arrange
        var source = AddFile("DCIM/image.jpg");
        var rootPath = trailingSeparator ? _galleryRoot + Path.DirectorySeparatorChar : _galleryRoot;
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        await db.GetTable<Gallery>()
            .Where(gallery => gallery.Id == _gallery)
            .Set(gallery => gallery.Name, galleryName)
            .Set(gallery => gallery.RootPath, rootPath)
            .UpdateAsync();

        // Act
        var scopes = await _service.GetRestoreScopes();
        var galleryScope = scopes.Single(item => item.GalleryId == _gallery && item.DirectoryPath == null);
        var directoryScope = scopes.Single(item => item.GalleryId == _gallery && item.DirectoryPath != null);

        // Assert
        Assert.That(scopes[0].Label, Is.EqualTo("All galleries"));
        Assert.That(galleryScope.Label, Is.EqualTo($"{expectedName} [{_gallery.ToString()[..8]}]"));
        Assert.That(directoryScope.Label, Is.EqualTo($"{expectedName}: {Path.GetDirectoryName(source.FilePath)}"));
        Assert.That(directoryScope.DirectoryPath, Is.EqualTo(Path.GetDirectoryName(source.FilePath)));
    }

    [Test]
    public async Task GetRestoreScopes_UsesGalleryIdentifierWhenRootHasNoFolderName()
    {
        // Arrange
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        await db.GetTable<Gallery>()
            .Where(gallery => gallery.Id == _gallery)
            .Set(gallery => gallery.Name, "")
            .Set(gallery => gallery.RootPath, Path.GetPathRoot(_galleryRoot)!)
            .UpdateAsync();

        // Act
        var scopes = await _service.GetRestoreScopes();
        var galleryScope = scopes.Single(item => item.GalleryId == _gallery && item.DirectoryPath == null);

        // Assert
        Assert.That(galleryScope.Label, Is.EqualTo($"Gallery {_gallery} [{_gallery.ToString()[..8]}]"));
    }

    [Test]
    public async Task FindsMatchingBytes_NotMatchingName_AndDoesNotCopyUntilApplied()
    {
        var source = AddFile("old/name.jpg", attributes: [("Manual", "cat")]);
        var target = AddFile("new/renamed.jpg");
        AddFile("another/renamed.jpg", "different bytes", attributes: [("Manual", "dog")]);
        var result = await Find(target);
        Assert.That(result.Matches.Single().Candidates.Select(x => x.Id), Is.EqualTo(new[] { source.Id }));
        var row = new RestoreMatchViewModel(result.Matches.Single());
        Assert.That(row.SelectedSource?.Id, Is.EqualTo(source.Id));
        Assert.That(row.IsResolved, Is.True);
        Assert.That(Attributes(target.Id), Is.Empty);
        Assert.That(await _service.RestoreAttributes(new(target.Id, source.Id)), Is.EqualTo(1));
        Assert.That(Attributes(target.Id).Single().Value, Is.EqualTo("cat"));
    }

    [Test]
    public async Task MultipleMatches_AreReturnedForExplicitChoice()
    {
        var a = AddFile("a.jpg", attributes: [("Tag", "cat")]);
        var b = AddFile("b.jpg", attributes: [("Tag", "dog")]);
        var target = AddFile("target.jpg");
        var match = (await Find(target)).Matches.Single();
        Assert.That(match.Candidates.Select(x => x.Id), Is.EquivalentTo(new[] { a.Id, b.Id }));
        var row = new RestoreMatchViewModel(match);
        Assert.That(row.SelectedSource, Is.Null);
        Assert.That(row.IsResolved, Is.False);
        row.Skip = true;
        Assert.That(row.IsResolved, Is.True);
        await _service.RestoreAttributes(new(target.Id, b.Id));
        Assert.That(Attributes(target.Id).Select(x => x.Value), Is.EqualTo(new[] { "dog" }));
    }

    [Test]
    public async Task Merge_IsIdempotent_PreservesExistingValues_NullsAndTimestamps()
    {
        var source = AddFile("source.jpg", attributes:
            [("Rate", "1"), ("Rate", "2"), (null, null), ("Empty", ""), ("LLM_Description", "A cat")]);
        var target = AddFile("target.jpg", attributes: [("Rate", "1"), ("Keep", "yes")]);
        await Find(target);
        Assert.That(await _service.RestoreAttributes(new(target.Id, source.Id)), Is.EqualTo(4));
        Assert.That(await _service.RestoreAttributes(new(target.Id, source.Id)), Is.Zero);
        var restored = Attributes(target.Id);
        Assert.That(restored.Length, Is.EqualTo(6));
        Assert.That(restored.Single(x => x.Name == "Empty").Value, Is.EqualTo(""));
        Assert.That(restored.Single(x => x.Name == "LLM_Description").Timestamp,
            Is.EqualTo(new DateTime(2025, 1, 2)));
        Assert.That(Attributes(source.Id).Length, Is.EqualTo(5));
    }

    [Test]
    public async Task SourceScope_LimitsGalleryAndDirectory_WithoutSiblingPrefixLeak()
    {
        var source = AddFile("photos/sub/a.jpg", attributes: [("Tag", "yes")]);
        AddFile("photos-other/b.jpg", attributes: [("Tag", "no")]);
        AddFile("photos/c.jpg", gallery: _otherGallery, attributes: [("Tag", "no")]);
        var target = AddFile("target.jpg");
        var scope = new RestoreScope(_gallery, Path.Combine(_galleryRoot, "photos").ToUpperInvariant());
        var result = await Find(target, scope);
        Assert.That(result.Matches.Single().Candidates.Select(x => x.Id), Is.EqualTo(new[] { source.Id }));
    }

    [Test]
    public async Task DirectoryTargets_IncludeDescendants_NotSiblingDirectories()
    {
        AddFile("sources/source.jpg", attributes: [("Tag", "yes")]);
        var root = AddFile("photos/root.jpg");
        var child = AddFile("photos/sub/child.jpg");
        AddFile("photos-other/sibling.jpg");
        var result = await _service.FindRestoreMatches(new(
            new Targets(null, [root.DirectoryId], null), new()));
        Assert.That(result.Matches.Select(x => x.TargetId), Is.EquivalentTo(new[] { root.Id, child.Id }));
    }

    [Test]
    public async Task GalleryTargets_IncludeEveryDirectory()
    {
        var a = AddFile("a/a.jpg");
        var b = AddFile("b/b.jpg");
        AddFile("other.jpg", gallery: _otherGallery);
        var result = await _service.FindRestoreMatches(new(new Targets([_gallery], null, null), new()));
        Assert.That(result.Matches.Select(x => x.TargetId), Is.EquivalentTo(new[] { a.Id, b.Id }));
    }

    [Test]
    public async Task SoftReindexAfterMove_PreservesOldAttributesAndRestoresToNewRecord()
    {
        var source = AddFile("old/original.jpg", attributes: [("Manual", "cat")]);
        // Backfill the fingerprint while the original still exists.
        await _service.ReindexPath(new(_gallery, _galleryRoot, null));
        var destination = Path.Combine(_galleryRoot, "new", "renamed.jpg");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Move(source.FilePath, destination);
        await _service.ReindexPath(new(_gallery, _galleryRoot, null));
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        Assert.That(db.GetTable<CoreFile>().Single(x => x.Id == source.Id).ContentHash, Is.Not.Null.And.Not.Empty);
        Assert.That(Attributes(source.Id).Single().Value, Is.EqualTo("cat"));
        var target = db.GetTable<CoreFile>().Single(x => x.FilePath == destination);
        var result = await Find(target, new(_gallery, Path.GetDirectoryName(source.FilePath)));
        Assert.That(result.Matches.Single().Candidates.Single().Id, Is.EqualTo(source.Id));
        await _service.RestoreAttributes(new(target.Id, source.Id));
        Assert.That(Attributes(target.Id).Single().Value, Is.EqualTo("cat"));
        var scopes = await _service.GetRestoreScopes();
        Assert.That(scopes.Any(x => x.DirectoryPath == Path.GetDirectoryName(source.FilePath)), Is.True);
    }

    [Test]
    public async Task ChangedTarget_IsRejectedWhenApplyingOldSearchResults()
    {
        var source = AddFile("source.jpg", attributes: [("Tag", "cat")]);
        var target = AddFile("target.jpg");
        await Find(target);
        await File.WriteAllTextAsync(target.FilePath, "now different bytes");
        Assert.ThrowsAsync<InvalidOperationException>(() => _service.RestoreAttributes(new(target.Id, source.Id)));
        Assert.That(Attributes(target.Id), Is.Empty);
    }

    [TestCase(ReindexStrategy.Soft)]
    [TestCase(ReindexStrategy.Hard)]
    public async Task ReindexStrategy_AddsNewFiles_AndControlsStaleRecordCleanup(ReindexStrategy strategy)
    {
        var old = AddFile("old/source.jpg", attributes: [("Tag", "cat")]);
        await _service.ReindexPath(new(_gallery, _galleryRoot, null));
        Directory.Delete(Path.GetDirectoryName(old.FilePath)!, true);
        var newPath = Path.Combine(_galleryRoot, "new.jpg");
        File.WriteAllText(newPath, "same bytes");
        await _service.ReindexPath(new(_gallery, _galleryRoot, null, Strategy: strategy));

        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        var isSoft = strategy == ReindexStrategy.Soft;
        Assert.That(db.GetTable<CoreFile>().Any(x => x.Id == old.Id), Is.EqualTo(isSoft));
        Assert.That(db.GetTable<CoreDirectory>().Any(x => x.Id == old.DirectoryId), Is.EqualTo(isSoft));
        Assert.That(Attributes(old.Id).Length, Is.EqualTo(isSoft ? 1 : 0));
        var target = db.GetTable<CoreFile>().Single(x => x.FilePath == newPath);
        Assert.That(target.ContentHash, Has.Length.EqualTo(64));
        Assert.That((await Find(target)).Matches.Single().Candidates.Length, Is.EqualTo(isSoft ? 1 : 0));
        var store = (FakeDescriptionVectorStore)_provider.GetRequiredService<IDescriptionVectorStore>();
        Assert.That(store.DeletedPaths.Contains(old.FilePath), Is.EqualTo(!isSoft));
    }

    [Test]
    public async Task SoftReindex_DoesNotRemoveDuplicateRecordsOrTheirAttributes()
    {
        var original = AddFile("source.jpg", attributes: [("Tag", "cat")]);
        var duplicate = CoreFile.Build(null, original.DirectoryId, original.FilePath);
        using (var scope = _provider.CreateScope())
            scope.ServiceProvider.GetRequiredService<DataConnection>().Insert(duplicate);
        await _service.ReindexPath(new(_gallery, _galleryRoot, null));
        using var check = _provider.CreateScope();
        Assert.That(check.ServiceProvider.GetRequiredService<DataConnection>().GetTable<CoreFile>().Count(), Is.EqualTo(2));
        Assert.That(Attributes(original.Id).Length, Is.EqualTo(1));
    }

    [Test]
    public async Task HardReindexDirectory_DoesNotRemoveStaleRecordsOutsideSelectedSubtree()
    {
        var inside = AddFile("selected/source.jpg", attributes: [("Tag", "inside")]);
        var outside = AddFile("sibling/source.jpg", attributes: [("Tag", "outside")]);
        await _service.ReindexPath(new(_gallery, _galleryRoot, null));
        File.Delete(inside.FilePath);
        File.Delete(outside.FilePath);
        await _service.ReindexPath(new(_gallery, Path.GetDirectoryName(inside.FilePath)!, null,
            Strategy: ReindexStrategy.Hard));
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        Assert.That(db.GetTable<CoreFile>().Any(x => x.Id == inside.Id), Is.False);
        Assert.That(db.GetTable<CoreFile>().Any(x => x.Id == outside.Id), Is.True);
        Assert.That(Attributes(outside.Id).Length, Is.EqualTo(1));
    }

    [Test]
    public void ReindexDialog_DefaultsToSoft_AndConfirmsChosenStrategy()
    {
        var window = new TestWindow();
        var vm = new ReindexDialogViewModel(window);
        Assert.That(vm.Strategy, Is.EqualTo(ReindexStrategy.Soft));
        Assert.That(vm.IsConfirmed, Is.False);
        vm.Strategy = ReindexStrategy.Hard;
        Assert.That(vm.Description, Does.Contain("delete").And.Contain("Restore"));
        vm.ConfirmCommand.Execute(null);
        Assert.That(vm.IsConfirmed, Is.True);
        Assert.That(window.Closed, Is.True);
    }

    private sealed class TestWindow : ICloseable
    {
        public bool Closed { get; private set; }
        public void Close() => Closed = true;
    }

    [Test]
    public async Task MissingTarget_IsReported_AndCannotBeRestored()
    {
        var source = AddFile("source.jpg", attributes: [("Tag", "cat")]);
        var target = AddFile("target.jpg");
        await Find(target);
        File.Delete(target.FilePath);
        var result = await Find(target);
        Assert.That(result.UnavailableFiles, Is.EqualTo(new[] { target.FilePath }));
        Assert.ThrowsAsync<IOException>(() => _service.RestoreAttributes(new(target.Id, source.Id)));
    }

    [Test]
    public async Task SelfAndSourcesWithoutAttributes_AreNotCandidates()
    {
        var target = AddFile("target.jpg", attributes: [("Tag", "cat")]);
        AddFile("empty.jpg");
        Assert.That((await Find(target)).Matches.Single().Candidates, Is.Empty);
    }

    [Test]
    public void CancelledSearch_DoesNotWriteAttributes()
    {
        var target = AddFile("target.jpg");
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.CatchAsync<OperationCanceledException>(() =>
            _service.FindRestoreMatches(new(new Targets(null, null, [target.Id]), new()), cts.Token));
        Assert.That(Attributes(target.Id), Is.Empty);
    }

    [Test]
    public void Initializer_IsIdempotent_AndAddsHashesToExistingDatabase()
    {
        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Execute("DROP INDEX IX_Files_ContentHash");
            db.Execute("ALTER TABLE Files DROP COLUMN ContentHash");
            db.Execute("ALTER TABLE Files DROP COLUMN HashLength");
            db.Execute("ALTER TABLE Files DROP COLUMN HashLastWriteTicks");
            db.Execute("INSERT INTO Files (Id, DirectoryId, FilePath) VALUES (@id, @dir, 'existing.jpg')",
                new DataParameter("id", Guid.NewGuid()), new DataParameter("dir", Guid.NewGuid()));
        }
        var initializer = _provider.GetRequiredService<IDbInitializer>();
        initializer.Initialize();
        initializer.Initialize();
        using var check = _provider.CreateScope();
        var file = check.ServiceProvider.GetRequiredService<DataConnection>().GetTable<CoreFile>().Single();
        Assert.That(file.FilePath, Is.EqualTo("existing.jpg"));
        Assert.That(file.ContentHash, Is.Null);
    }
}
