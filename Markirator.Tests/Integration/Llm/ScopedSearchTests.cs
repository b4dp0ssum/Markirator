using LinqToDB;
using LinqToDB.Data;
using Markirator.Core;
using Markirator.Core.DataAccess;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.Inference.Faces;
using Markirator.Core.Llm.Settings;
using Markirator.Core.UseCases;
using Markirator.Core.UseCases.Complex.FilterFilesByTags;
using Markirator.Core.UseCases.Complex.SearchByDescription;
using Markirator.Core.UseCases.Complex.SearchByFace;
using Markirator.Core.UseCases.Tools.SearchHits;
using Markirator.Core.VectorStore;
using Markirator.Core.VectorStore.Model;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using CoreDirectory = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using CoreFile = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests.Integration.Llm;

[TestFixture]
public class ScopedSearchTests
{
    private string _dbPath = null!;
    private string _referencePath = null!;
    private ServiceProvider _provider = null!;
    private IMarkiratorService _service = null!;
    private IDescriptionVectorStore _store = null!;
    private Guid _galleryId;
    private Guid _otherGalleryId;
    private Guid _directoryId;
    private string[]? _searchedPaths;
    private DescriptionRecord[] _records = [];

    [SetUp]
    public void SetUp()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"markirator_scoped_search_{Guid.NewGuid():N}.db");
        _referencePath = Path.ChangeExtension(_dbPath, ".png");
        using (var image = new Image<Rgb24>(8, 8))
            image.SaveAsPng(_referencePath);

        _store = Substitute.For<IDescriptionVectorStore>();
        _store.SearchByText(
                Arg.Any<string>(),
                Arg.Any<float?>(),
                Arg.Any<IReadOnlyList<string>?>(),
                Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(Search(call.ArgAt<IReadOnlyList<string>?>(2))));
        _store.SearchByFaces(
                Arg.Any<IReadOnlyList<float[]>>(),
                Arg.Any<float?>(),
                Arg.Any<IReadOnlyList<string>?>(),
                Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(Search(call.ArgAt<IReadOnlyList<string>?>(2))));

        var settings = Substitute.For<ILlmSettings>();
        settings.MaxImageWidth.Returns(32);
        settings.MaxImageHeight.Returns(32);
        var faces = Substitute.For<IFaceRecognizer>();
        faces.GetFaceEmbeddings(Arg.Any<Image<Rgb24>>()).Returns(new List<float[]> { new[] { 1f, 0f } });

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataAccessWithDbPath(_dbPath);
        services.AddUseCases();
        services.AddSingleton(_store);
        services.AddSingleton(settings);
        services.AddSingleton(faces);
        services.AddSingleton<IMarkiratorService, MarkiratorService>();
        _provider = services.BuildServiceProvider();
        _provider.GetRequiredService<IDbInitializer>().Initialize();
        _service = _provider.GetRequiredService<IMarkiratorService>();

        _galleryId = Guid.NewGuid();
        _otherGalleryId = Guid.NewGuid();
        _searchedPaths = null;
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        db.Insert(Gallery.Build(_galleryId, "Photos", null, @"c:\PHOTOS\"));
        db.Insert(Gallery.Build(_otherGalleryId, "Other", null, @"C:\other"));
        InsertFile(db, _galleryId, @"C:\photos", "root.jpg");
        // Case and trailing separator must not affect subtree selection.
        _directoryId = InsertFile(db, _galleryId, @"C:\photos\SUB\", "selected.jpg");
        InsertFile(db, _galleryId, @"C:\photos\sub\child", "child.jpg");
        InsertFile(db, _galleryId, @"C:\photos\sub-other", "sibling.jpg");
        InsertFile(db, _otherGalleryId, @"C:\photos\sub\foreign", "foreign.jpg");
        _records =
        [
            Record(@"C:\photos\sub\foreign\foreign.jpg", 0.99f),
            Record(@"C:\photos\sub-other\sibling.jpg", 0.95f),
            Record(@"C:\photos\sub\child\child.jpg", 0.9f),
            Record(@"C:\photos\SUB\selected.jpg", 0.8f),
            Record(@"C:\photos\root.jpg", 0.7f)
        ];
    }

    [TearDown]
    public void TearDown()
    {
        _provider.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
        File.Delete(_referencePath);
    }

    [Test, Combinatorial]
    public async Task ScopedSearch_RestrictsCandidatesBeforeResultLimit(
        [Values] bool byFace,
        [Values] bool wholeGallery,
        [Values] bool includeSubdirectories)
    {
        // Arrange
        Guid? galleryId = wholeGallery ? _galleryId : null;
        Guid? directoryId = wholeGallery ? null : _directoryId;
        var expectedPaths = wholeGallery
            ? new[]
            {
                @"C:\photos\root.jpg",
                @"C:\photos\SUB\selected.jpg",
                @"C:\photos\sub\child\child.jpg",
                @"C:\photos\sub-other\sibling.jpg"
            }
            : new[] { @"C:\photos\SUB\selected.jpg", @"C:\photos\sub\child\child.jpg" };
        if (!includeSubdirectories)
        {
            expectedPaths = wholeGallery
                ? [@"C:\photos\root.jpg"]
                : [@"C:\photos\SUB\selected.jpg"];
        }

        // Act
        var hits = await Search(byFace, galleryId, directoryId, includeSubdirectories);

        // Assert
        Assert.That(_searchedPaths, Is.EquivalentTo(expectedPaths));
        Assert.That(hits, Has.Length.EqualTo(1));
        var expectedPath = includeSubdirectories
            ? (wholeGallery ? @"C:\photos\sub-other\sibling.jpg" : @"C:\photos\sub\child\child.jpg")
            : (wholeGallery ? @"C:\photos\root.jpg" : @"C:\photos\SUB\selected.jpg");
        Assert.That(hits[0].FilePath, Is.EqualTo(expectedPath));
        Assert.That(hits[0].FileInfo, Is.Not.Null);
        var expectedScore = includeSubdirectories
            ? (wholeGallery ? 0.95f : 0.9f)
            : (wholeGallery ? 0.7f : 0.8f);
        Assert.That(hits[0].Score, Is.EqualTo(expectedScore));
    }

    [Test, Combinatorial]
    public async Task TagFilter_UsesSameGalleryAndDirectoryScope(
        [Values] bool wholeGallery,
        [Values] bool includeSubdirectories,
        [Values("cat", "NOT dog")] string expression)
    {
        // Arrange
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        foreach (var file in db.GetTable<CoreFile>().ToArray())
            db.Insert(FileAttribute.Build(null, file.Id, "Tag", "cat"));
        Guid? galleryId = wholeGallery ? _galleryId : null;
        Guid? directoryId = wholeGallery ? null : _directoryId;
        var resolver = scope.ServiceProvider.GetRequiredService<ISearchScopeResolver>();
        var expectedPaths = await resolver.ResolveFilePaths(
            galleryId,
            directoryId,
            CancellationToken.None,
            includeSubdirectories);

        // Act
        var files = await _service.FilterFilesByTags(new FilterFilesByTags_Params(
            [],
            Expression: expression,
            GalleryId: galleryId,
            DirectoryId: directoryId,
            IncludeSubdirectories: includeSubdirectories));

        // Assert
        Assert.That(files.Select(file => file.FilePath), Is.EquivalentTo(expectedPaths));
        Assert.That(files, Has.Length.EqualTo(includeSubdirectories ? (wholeGallery ? 4 : 2) : 1));
    }

    [Test, Combinatorial]
    public async Task MissingOrEmptyScope_ReturnsNoResultsWithoutQueryingQdrant(
        [Values] bool byFace,
        [Values] bool includeSubdirectories)
    {
        // Arrange
        var missingDirectory = Guid.NewGuid();
        var emptyGallery = Guid.NewGuid();
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        db.Insert(Gallery.Build(emptyGallery, "Empty root", null, @"C:\empty"));
        InsertFile(db, emptyGallery, @"C:\empty\child", "nested.jpg");

        // Act
        var missing = await Search(byFace, galleryId: null, directoryId: missingDirectory, includeSubdirectories);
        var absent = await Search(byFace, galleryId: Guid.NewGuid(), directoryId: null, includeSubdirectories);
        var empty = await Search(byFace, galleryId: emptyGallery, directoryId: null, includeSubdirectories: false);
        var mismatched = await Search(byFace, _otherGalleryId, _directoryId, includeSubdirectories);

        // Assert
        Assert.That(missing, Is.Empty);
        Assert.That(absent, Is.Empty);
        Assert.That(empty, Is.Empty);
        Assert.That(mismatched, Is.Empty);
        Assert.That(_store.ReceivedCalls(), Is.Empty);
    }

    [TestCase("cat")]
    [TestCase("NOT dog")]
    public async Task TagFilterWithoutSubdirectories_MissingOrEmptyRootReturnsNoFiles(string expression)
    {
        // Arrange
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        var emptyGallery = Guid.NewGuid();
        db.Insert(Gallery.Build(emptyGallery, "Empty root", null, @"C:\empty"));
        InsertFile(db, emptyGallery, @"C:\empty\child", "nested.jpg");
        foreach (var file in db.GetTable<CoreFile>().ToArray())
            db.Insert(FileAttribute.Build(null, file.Id, "Tag", "cat"));

        // Act
        var empty = await _service.FilterFilesByTags(new FilterFilesByTags_Params(
            [],
            Expression: expression,
            GalleryId: emptyGallery,
            IncludeSubdirectories: false));
        var missing = await _service.FilterFilesByTags(new FilterFilesByTags_Params(
            [],
            Expression: expression,
            GalleryId: Guid.NewGuid(),
            IncludeSubdirectories: false));

        // Assert
        Assert.That(empty, Is.Empty);
        Assert.That(missing, Is.Empty);
    }

    [Test]
    public void CancelledScopeResolution_PropagatesCancellation()
    {
        // Arrange
        using var scope = _provider.CreateScope();
        var resolver = scope.ServiceProvider.GetRequiredService<ISearchScopeResolver>();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        // Act
        var error = Assert.ThrowsAsync<OperationCanceledException>(() =>
            resolver.ResolveFilePaths(_galleryId, _directoryId, cancellation.Token));

        // Assert
        Assert.That(error!.CancellationToken, Is.EqualTo(cancellation.Token));
    }

    private Task<FileSearchHit[]> Search(
        bool byFace,
        Guid? galleryId,
        Guid? directoryId,
        bool includeSubdirectories = true)
    {
        return byFace
            ? _service.SearchByFace(new SearchByFace_Params(
                _referencePath,
                0.3f,
                galleryId,
                directoryId,
                IncludeSubdirectories: includeSubdirectories))
            : _service.SearchByDescription(new SearchByDescription_Params(
                "cat",
                0.3f,
                galleryId,
                directoryId,
                IncludeSubdirectories: includeSubdirectories));
    }

    private DescriptionRecord[] Search(IReadOnlyList<string>? paths)
    {
        _searchedPaths = paths?.ToArray();

        // Simulate server-side top-K: a higher score outside the scope must not
        // consume the only result slot and hide an in-scope match.
        return _records
            .Where(record => paths == null || paths.Contains(record.FilePath))
            .OrderByDescending(record => record.Score)
            .Take(1)
            .ToArray();
    }

    private static Guid InsertFile(DataConnection db, Guid galleryId, string directoryPath, string name)
    {
        var directory = CoreDirectory.BuildNew(galleryId, directoryPath);
        db.Insert(directory);
        db.Insert(CoreFile.Build(Guid.NewGuid(), directory.Id, Path.Combine(directoryPath, name)));

        return directory.Id;
    }

    private static DescriptionRecord Record(string path, float score)
    {
        return new DescriptionRecord(path, "cat", 1, DateTime.UnixEpoch, DateTime.UnixEpoch, [], score);
    }
}
