using LinqToDB;
using LinqToDB.Data;
using Markirator.Core.DataAccess;
using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.DataAccess.PerceptualHashes;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.Media.PerceptualHash;
using Markirator.Core.UseCases;
using Markirator.Core.UseCases.Complex.GroupImagesPerceptualHash;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using CoreDirectory = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using CoreFile = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests.Integration.PerceptualHash;

[TestFixture]
public class PerceptualGroupingIntegrationTests
{
    private string _folder = null!;
    private DataConnection _db = null!;
    private DataOptions _options = null!;
    private Guid _galleryId;
    private CoreDirectory _root = null!;
    private IImagePerceptualHasher _hasher = null!;
    private GroupImagesPerceptualHash_UseCase _useCase = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"markirator_phash_db_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(_folder, "test.db"),
            Pooling = false
        }.ToString();
        _options = new DataOptions().UseSQLite().UseConnectionString(connectionString);
        new DbInitializer(_options, NullLogger<DbInitializer>.Instance).Initialize();
        _db = new DataConnection(_options);
        _galleryId = Guid.NewGuid();
        _root = CoreDirectory.BuildNew(_galleryId, Path.Combine(_folder, "images"));
        _db.Insert(_root);
        _hasher = Substitute.For<IImagePerceptualHasher>();
        _hasher.AlgorithmKey.Returns("phash-test-v1");
        _hasher.Compute(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(0UL));
        _useCase = CreateUseCase(_hasher);
    }

    [TearDown]
    public void TearDown()
    {
        _db.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Test]
    public async Task ChangedThreshold_ReusesCacheAndDoesNotForceUnrelatedImagesIntoGroups()
    {
        // Arrange
        var first = AddFile(_root, "a.jpg");
        var second = AddFile(_root, "b.jpg");
        _hasher.Compute(second.FilePath, Arg.Any<CancellationToken>()).Returns(Task.FromResult(1UL));

        // Act
        var relaxed = await _useCase.Execute(Request(), CancellationToken.None);
        var strict = await _useCase.Execute(Request() with { MaxDistance = 0 }, CancellationToken.None);

        // Assert
        Assert.That(relaxed.GroupCount, Is.EqualTo(1));
        Assert.That(relaxed.Groups.Single().Files.Select(f => f.Id), Is.EquivalentTo(new[] { first.Id, second.Id }));
        Assert.That(relaxed.Groups.Single().Description, Does.Contain("1/64"));
        Assert.That(strict.GroupCount, Is.Zero);
        Assert.That(strict.UngroupedCount, Is.EqualTo(2));
        Assert.That(strict.Cached, Is.EqualTo(2));
        Assert.That(strict.Hashed, Is.Zero);
        await _hasher.Received(1).Compute(first.FilePath, Arg.Any<CancellationToken>());
        await _hasher.Received(1).Compute(second.FilePath, Arg.Any<CancellationToken>());
    }

    [TestCase("algorithm")]
    [TestCase("length")]
    [TestCase("mtime")]
    [TestCase("recompute")]
    [TestCase("corrupt")]
    public async Task ChangedCacheInputs_RecomputePersistedHash(string change)
    {
        // Arrange
        var file = AddFile(_root, "sample.jpg");
        await _useCase.Execute(Request(), CancellationToken.None);
        if (change == "algorithm")
            _hasher.AlgorithmKey.Returns("phash-test-v2");
        if (change == "length")
            await File.AppendAllTextAsync(file.FilePath, "modified");
        if (change == "mtime")
            File.SetLastWriteTimeUtc(file.FilePath, File.GetLastWriteTimeUtc(file.FilePath).AddMinutes(1));
        if (change == "corrupt")
            _db.GetTable<PerceptualImageHash>().Set(x => x.HashHex, "broken").Update();

        // Act
        var result = await _useCase.Execute(Request() with { Recompute = change == "recompute" }, CancellationToken.None);

        // Assert
        Assert.That(result.Hashed, Is.EqualTo(1));
        Assert.That(result.Cached, Is.Zero);
        Assert.That(_db.GetTable<PerceptualImageHash>().Count(), Is.EqualTo(1));
        await _hasher.Received(2).Compute(file.FilePath, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task DirectoryScope_IncludesChildrenButExcludesSiblingsAndOtherGalleries()
    {
        // Arrange
        var child = AddDirectory(_galleryId, Path.Combine(_root.Path, "child"));
        var sibling = AddDirectory(_galleryId, _root.Path + "-other");
        var foreign = AddDirectory(Guid.NewGuid(), Path.Combine(_root.Path, "foreign"));
        var first = AddFile(_root, "a.jpg");
        var second = AddFile(child, "b.PNG");
        AddFile(sibling, "sibling.jpg");
        AddFile(foreign, "foreign.jpg");
        AddFile(child, "video.mp4");

        // Act
        var result = await _useCase.Execute(Request() with { GalleryId = null, DirectoryId = _root.Id }, CancellationToken.None);

        // Assert
        Assert.That(result.Groups.SelectMany(g => g.Files).Select(f => f.Id),
            Is.EquivalentTo(new[] { first.Id, second.Id }));
        Assert.That(result.Skipped, Is.EqualTo(1));
        Assert.That(result.Hashed, Is.EqualTo(2));
    }

    [Test]
    public async Task UnreadableAndMissingImages_AreReportedWithoutLosingGoodFiles()
    {
        // Arrange
        var bad = AddFile(_root, "bad.jpg");
        var missing = AddFile(_root, "missing.jpg");
        var good = AddFile(_root, "good.jpg");
        File.Delete(missing.FilePath);
        _hasher.Compute(bad.FilePath, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ulong>(new UnknownImageFormatException("Bad image")));

        // Act
        var result = await _useCase.Execute(Request(), CancellationToken.None);

        // Assert
        Assert.That(result.Errors, Has.Length.EqualTo(2));
        Assert.That(result.Errors.Any(e => e.Contains(bad.FilePath)), Is.True);
        Assert.That(result.Errors.Any(e => e.Contains(missing.FilePath)), Is.True);
        Assert.That(result.Groups.Single().Files.Single().Id, Is.EqualTo(good.Id));
        Assert.That(result.Groups.Single().IsUngrouped, Is.True);
        Assert.That(_db.GetTable<PerceptualImageHash>().Single().Id, Is.EqualTo(good.Id));
    }

    [Test]
    public async Task ImageChangesDuringHashing_DoNotSaveStaleCache()
    {
        // Arrange
        var file = AddFile(_root, "changing.jpg");
        _hasher.Compute(file.FilePath, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            File.AppendAllText(file.FilePath, "changed");
            return Task.FromResult(0UL);
        });

        // Act
        var result = await _useCase.Execute(Request(), CancellationToken.None);

        // Assert
        Assert.That(result.Errors.Single(), Does.Contain("Image changed"));
        Assert.That(result.Groups, Is.Empty);
        Assert.That(_db.GetTable<PerceptualImageHash>().Count(), Is.Zero);
    }

    [Test]
    public async Task StopDuringHashing_KeepsCompletedCacheAndAllowsResume()
    {
        // Arrange
        AddFile(_root, "a.jpg");
        var second = AddFile(_root, "b.jpg");
        using var cts = new CancellationTokenSource();
        _hasher.Compute(second.FilePath, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            cts.Cancel();
            return Task.FromCanceled<ulong>(cts.Token);
        });

        // Act
        AsyncTestDelegate action = () => _useCase.Execute(Request(), cts.Token);
        Assert.CatchAsync<OperationCanceledException>(action);
        var completed = _db.GetTable<PerceptualImageHash>().Count();
        _hasher.Compute(second.FilePath, Arg.Any<CancellationToken>()).Returns(Task.FromResult(0UL));
        var resumed = await _useCase.Execute(Request(), CancellationToken.None);

        // Assert
        Assert.That(completed, Is.EqualTo(1));
        Assert.That(resumed.Cached, Is.EqualTo(1));
        Assert.That(resumed.Hashed, Is.EqualTo(1));
        Assert.That(resumed.GroupCount, Is.EqualTo(1));
    }

    [Test]
    public async Task DeletingFile_RemovesOnlyItsCachedHashAndLeavesPhysicalFiles()
    {
        // Arrange
        var first = AddFile(_root, "first.jpg");
        var second = AddFile(_root, "second.jpg");
        await _useCase.Execute(Request(), CancellationToken.None);

        // Act
        await new FilesRepository(_db).DeleteAll([first.Id]);

        // Assert
        Assert.That(_db.GetTable<PerceptualImageHash>().Single().Id, Is.EqualTo(second.Id));
        Assert.That(File.Exists(first.FilePath), Is.True);
        Assert.That(File.Exists(second.FilePath), Is.True);
    }

    [Test]
    public async Task RepeatedSchemaInitialization_PreservesFilesAndHashes()
    {
        // Arrange
        var file = AddFile(_root, "existing.jpg");
        await _useCase.Execute(Request(), CancellationToken.None);

        // Act
        new DbInitializer(_options, NullLogger<DbInitializer>.Instance).Initialize();

        // Assert
        Assert.That(_db.GetTable<CoreFile>().Single().Id, Is.EqualTo(file.Id));
        Assert.That(_db.GetTable<PerceptualImageHash>().Single().Id, Is.EqualTo(file.Id));
    }

    [Test]
    public async Task RegisteredUseCase_HashesRealImagesWithoutModelDependencies()
    {
        // Arrange
        var first = AddFile(_root, "first.png");
        var second = AddFile(_root, "second.png");
        using (var image = new Image<Rgba32>(64, 64, Color.White))
        {
            for (var y = 8; y < 40; y++)
                for (var x = 20; x < 36; x++)
                    image[x, y] = Color.Black;
            await image.SaveAsPngAsync(first.FilePath);
        }
        File.Copy(first.FilePath, second.FilePath, overwrite: true);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataAccessWithDbPath(Path.Combine(_folder, "test.db"));
        // Keep the DI registrations, but use the fixture's non-pooled connection for cleanup on Windows.
        services.AddScoped(_ => new DataConnection(_options));
        services.AddUseCases();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var useCase = scope.ServiceProvider.GetRequiredService<IGroupImagesPerceptualHash_UseCase>();

        // Act
        var result = await useCase.Execute(Request() with { MaxDistance = 0 }, CancellationToken.None);

        // Assert
        Assert.That(result.GroupCount, Is.EqualTo(1));
        Assert.That(result.Groups.Single().Files.Select(f => f.Id), Is.EquivalentTo(new[] { first.Id, second.Id }));
        Assert.That(result.Errors, Is.Empty);
        Assert.That(result.Hashed, Is.EqualTo(2));
    }

    [TestCase(-1)]
    [TestCase(65)]
    public void InvalidDistance_DoesNotComputeOrPersistHashes(int distance)
    {
        // Arrange
        AddFile(_root, "sample.jpg");

        // Act
        AsyncTestDelegate action = () => _useCase.Execute(Request() with { MaxDistance = distance }, CancellationToken.None);

        // Assert
        Assert.ThrowsAsync<ArgumentOutOfRangeException>(action);
        _hasher.DidNotReceiveWithAnyArgs().Compute(default!, default);
        Assert.That(_db.GetTable<PerceptualImageHash>().Count(), Is.Zero);
    }

    [Test]
    public void CanceledRequest_DoesNotComputeHashes()
    {
        // Arrange
        AddFile(_root, "sample.jpg");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        AsyncTestDelegate action = () => _useCase.Execute(Request(), cts.Token);

        // Assert
        Assert.CatchAsync<OperationCanceledException>(action);
        _hasher.DidNotReceiveWithAnyArgs().Compute(default!, default);
    }

    private GroupImagesPerceptualHash_Params Request() => new(_galleryId, null);

    private GroupImagesPerceptualHash_UseCase CreateUseCase(IImagePerceptualHasher hasher) =>
        new(new DirectoriesRepository(_db), new FilesRepository(_db), new PerceptualHashesRepository(_db),
            hasher, NullLogger<GroupImagesPerceptualHash_UseCase>.Instance);

    private CoreDirectory AddDirectory(Guid galleryId, string path)
    {
        var directory = CoreDirectory.BuildNew(galleryId, path);
        _db.Insert(directory);
        return directory;
    }

    private CoreFile AddFile(CoreDirectory directory, string name)
    {
        Directory.CreateDirectory(directory.Path);
        var path = Path.Combine(directory.Path, name);
        File.WriteAllText(path, "Substituted image hasher.");
        var file = CoreFile.Build(null, directory.Id, path);
        _db.Insert(file);
        return file;
    }
}
