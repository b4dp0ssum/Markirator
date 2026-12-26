using LinqToDB;
using LinqToDB.Data;
using Markirator.Core.DataAccess;
using Markirator.Core.DataAccess.ClipEmbeddings;
using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.Inference.Clip;
using Markirator.Core.UseCases.Complex.GroupImagesClip;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using CoreDirectory = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using CoreFile = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests.Integration.Clip;

[TestFixture]
public class ClipGroupingIntegrationTests
{
    private string _folder = null!;
    private DataConnection _db = null!;
    private Guid _galleryId;
    private CoreDirectory _root = null!;
    private IClipImageEncoder _encoder = null!;
    private GroupImagesClip_UseCase _useCase = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"markirator_clip_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(_folder, "test.db"),
            Pooling = false
        }.ToString();
        var options = new DataOptions().UseSQLite().UseConnectionString(connectionString);
        new DbInitializer(options, NullLogger<DbInitializer>.Instance).Initialize();
        _db = new DataConnection(options);
        _galleryId = Guid.NewGuid();
        _root = CoreDirectory.BuildNew(_galleryId, Path.Combine(_folder, "images"));
        _db.Insert(_root);
        _encoder = Substitute.For<IClipImageEncoder>();
        _encoder.ModelKey.Returns("model-v1");
        var vector = new float[512];
        vector[0] = 1;
        _encoder.Encode(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(vector));
        _useCase = new GroupImagesClip_UseCase(new DirectoriesRepository(_db), new FilesRepository(_db),
            new ClipEmbeddingsRepository(_db), _encoder, NullLogger<GroupImagesClip_UseCase>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        _db.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Test]
    public async Task RepeatedGrouping_ReusesPersistedEmbedding()
    {
        // Arrange
        var file = AddFile(_root, "sample.jpg");
        var request = Request();

        // Act
        var first = await _useCase.Execute(request, CancellationToken.None);
        var second = await _useCase.Execute(request with { GroupCount = 2 }, CancellationToken.None);

        // Assert
        Assert.That(first.Encoded, Is.EqualTo(1));
        Assert.That(second.Cached, Is.EqualTo(1));
        Assert.That(second.Encoded, Is.Zero);
        Assert.That(second.Groups.Single().Files.Single().Id, Is.EqualTo(file.Id));
        await _encoder.Received(1).Encode(file.FilePath, Arg.Any<CancellationToken>());
        Assert.That(_db.GetTable<ClipEmbedding>().Count(), Is.EqualTo(1));
    }

    [TestCase("model")]
    [TestCase("metadata")]
    [TestCase("rewrite")]
    public async Task ChangedCacheInputs_RecomputeEmbedding(string change)
    {
        // Arrange
        var file = AddFile(_root, "sample.jpg");
        await _useCase.Execute(Request(), CancellationToken.None);
        if (change == "model")
            _encoder.ModelKey.Returns("model-v2");
        if (change == "metadata")
            File.SetLastWriteTimeUtc(file.FilePath, File.GetLastWriteTimeUtc(file.FilePath).AddMinutes(1));

        // Act
        var result = await _useCase.Execute(Request() with { Recompute = change == "rewrite" }, CancellationToken.None);

        // Assert
        Assert.That(result.Encoded, Is.EqualTo(1));
        Assert.That(result.Cached, Is.Zero);
        Assert.That(_db.GetTable<ClipEmbedding>().Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task DirectoryScope_IncludesChildrenButNotSiblingsOrOtherGalleries()
    {
        // Arrange
        var child = CoreDirectory.BuildNew(_galleryId, Path.Combine(_root.Path, "child"));
        var sibling = CoreDirectory.BuildNew(_galleryId, _root.Path + "-other");
        var foreign = CoreDirectory.BuildNew(Guid.NewGuid(), Path.Combine(_root.Path, "foreign"));
        _db.Insert(child);
        _db.Insert(sibling);
        _db.Insert(foreign);
        var rootFile = AddFile(_root, "root.jpg");
        var childFile = AddFile(child, "child.PNG");
        AddFile(sibling, "sibling.jpg");
        AddFile(foreign, "foreign.jpg");
        AddFile(child, "movie.mp4");

        // Act
        var result = await _useCase.Execute(Request() with { GalleryId = null, DirectoryId = _root.Id }, CancellationToken.None);

        // Assert
        Assert.That(result.Groups.SelectMany(x => x.Files).Select(x => x.Id),
            Is.EquivalentTo(new[] { rootFile.Id, childFile.Id }));
        Assert.That(result.Skipped, Is.EqualTo(1));
        Assert.That(result.Errors, Is.Empty);
    }

    [Test]
    public async Task UnreadableImage_IsReportedWithoutLosingOtherImages()
    {
        // Arrange
        var bad = AddFile(_root, "bad.jpg");
        var good = AddFile(_root, "good.jpg");
        _encoder.Encode(bad.FilePath, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<float[]>(new IOException("Unreadable image")));

        // Act
        var result = await _useCase.Execute(Request(), CancellationToken.None);

        // Assert
        Assert.That(result.Errors.Single(), Does.Contain(bad.FilePath));
        Assert.That(result.Groups.Single().Files.Single().Id, Is.EqualTo(good.Id));
        Assert.That(_db.GetTable<ClipEmbedding>().Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task DeletingIndexedFile_RemovesOnlyItsEmbedding()
    {
        // Arrange
        var first = AddFile(_root, "first.jpg");
        var second = AddFile(_root, "second.jpg");
        await _useCase.Execute(Request(), CancellationToken.None);

        // Act
        await new FilesRepository(_db).DeleteAll([first.Id]);

        // Assert
        Assert.That(_db.GetTable<ClipEmbedding>().Single().Id, Is.EqualTo(second.Id));
        Assert.That(_db.GetTable<CoreFile>().Single().Id, Is.EqualTo(second.Id));
    }

    [Test]
    public async Task StopDuringEncoding_KeepsCompletedCacheAndDoesNotPublishPartialGroups()
    {
        // Arrange
        AddFile(_root, "a.jpg");
        var second = AddFile(_root, "b.jpg");
        using var cts = new CancellationTokenSource();
        _encoder.Encode(second.FilePath, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            cts.Cancel();
            return Task.FromCanceled<float[]>(cts.Token);
        });

        // Act
        AsyncTestDelegate action = () => _useCase.Execute(Request(), cts.Token);
        Assert.CatchAsync<OperationCanceledException>(action);
        var completed = _db.GetTable<ClipEmbedding>().Count();
        var vector = new float[512];
        vector[0] = 1;
        _encoder.Encode(second.FilePath, Arg.Any<CancellationToken>()).Returns(Task.FromResult(vector));
        var resumed = await _useCase.Execute(Request(), CancellationToken.None);

        // Assert
        Assert.That(completed, Is.EqualTo(1));
        Assert.That(resumed.Cached, Is.EqualTo(1));
        Assert.That(resumed.Encoded, Is.EqualTo(1));
        Assert.That(resumed.Groups.SelectMany(x => x.Files).Count(), Is.EqualTo(2));
    }

    [Test]
    public void CanceledRequest_DoesNotLoadModelOrWriteCache()
    {
        // Arrange
        AddFile(_root, "sample.jpg");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        AsyncTestDelegate action = () => _useCase.Execute(Request(), cts.Token);

        // Assert
        Assert.ThrowsAsync<OperationCanceledException>(action);
        Assert.That(_db.GetTable<ClipEmbedding>().Count(), Is.Zero);
        _encoder.DidNotReceiveWithAnyArgs().Load(default!, default);
    }

    [Test]
    public async Task AutomaticMode_PublishesClustersAndUngroupedWithoutRepeatingInference()
    {
        // Arrange
        var first = Enumerable.Range(0, 5).Select(i => AddFile(_root, $"a-{i}.jpg")).ToArray();
        var second = Enumerable.Range(0, 5).Select(i => AddFile(_root, $"b-{i}.jpg")).ToArray();
        var outlier = AddFile(_root, "outlier.jpg");
        foreach (var file in first)
            SetVector(file, 1, 0);
        foreach (var file in second)
            SetVector(file, 0, 1);
        SetVector(outlier, -1, -1);
        var request = Request() with { Automatic = true, MinimumGroupSize = 5, GroupCount = 0 };

        // Act
        var automatic = await _useCase.Execute(request, CancellationToken.None);
        var fixedCount = await _useCase.Execute(request with { Automatic = false, GroupCount = 2 }, CancellationToken.None);

        // Assert
        Assert.That(automatic.GroupCount, Is.EqualTo(2));
        Assert.That(automatic.UngroupedCount, Is.EqualTo(1));
        Assert.That(automatic.Groups.Single(g => g.IsUngrouped).Files.Single().Id, Is.EqualTo(outlier.Id));
        Assert.That(automatic.Groups.Last().IsUngrouped, Is.True);
        Assert.That(automatic.Groups.Any(g => g.Files.Select(f => f.Id).ToHashSet().SetEquals(first.Select(f => f.Id))), Is.True);
        Assert.That(automatic.Groups.Any(g => g.Files.Select(f => f.Id).ToHashSet().SetEquals(second.Select(f => f.Id))), Is.True);
        Assert.That(automatic.Groups.SelectMany(g => g.Files).Select(f => f.Id).Distinct().Count(), Is.EqualTo(11));
        Assert.That(automatic.Errors, Is.Empty);
        Assert.That(fixedCount.Cached, Is.EqualTo(11));
        Assert.That(fixedCount.Encoded, Is.Zero);
        Assert.That(fixedCount.UngroupedCount, Is.Zero);
    }

    [Test]
    public async Task DefaultRequest_WithTooFewImages_ReturnsUngroupedInsteadOfArtificialGroups()
    {
        // Arrange
        var file = AddFile(_root, "single.jpg");
        var request = new GroupImagesClip_Params(_galleryId, null, "unused.onnx");

        // Act
        var result = await _useCase.Execute(request, CancellationToken.None);

        // Assert
        Assert.That(result.GroupCount, Is.Zero);
        Assert.That(result.UngroupedCount, Is.EqualTo(1));
        Assert.That(result.Groups.Single().Files.Single().Id, Is.EqualTo(file.Id));
        Assert.That(result.Errors, Is.Empty);
    }

    [TestCase(1)]
    [TestCase(10001)]
    public void InvalidAutomaticMinimum_RejectsRequestBeforeInference(int minimum)
    {
        // Arrange
        var request = Request() with { Automatic = true, MinimumGroupSize = minimum };

        // Act
        AsyncTestDelegate action = () => _useCase.Execute(request, CancellationToken.None);

        // Assert
        Assert.ThrowsAsync<ArgumentOutOfRangeException>(action);
        _encoder.DidNotReceiveWithAnyArgs().Load(default!, default);
    }

    private void SetVector(CoreFile file, float x, float y)
    {
        var vector = new float[512];
        vector[0] = x;
        vector[1] = y;
        _encoder.Encode(file.FilePath, Arg.Any<CancellationToken>()).Returns(Task.FromResult(vector));
    }

    private GroupImagesClip_Params Request() => new(_galleryId, null, "unused.onnx", 2, Automatic: false);

    private CoreFile AddFile(CoreDirectory directory, string name)
    {
        Directory.CreateDirectory(directory.Path);
        var path = Path.Combine(directory.Path, name);
        File.WriteAllText(path, "The encoder is substituted; no real model or image is required.");
        var file = CoreFile.Build(null, directory.Id, path);
        _db.Insert(file);
        return file;
    }
}
