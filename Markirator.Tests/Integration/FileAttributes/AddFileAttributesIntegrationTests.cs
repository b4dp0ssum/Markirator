using LinqToDB;
using LinqToDB.Data;
using Markirator.Core;
using Markirator.Core.DataAccess;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases;
using Markirator.Core.UseCases.FileAttributes.AddFileAttributes;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using CoreFile = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests.Integration.FileAttributes;

[TestFixture]
public class AddFileAttributesIntegrationTests
{
    private string _dbPath = null!;
    private ServiceProvider _provider = null!;
    private IMarkiratorService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _dbPath = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"attributes-{Guid.NewGuid():N}.db");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataAccessWithDbPath(_dbPath);
        services.AddUseCases();
        services.AddSingleton<IMarkiratorService, MarkiratorService>();
        _provider = services.BuildServiceProvider();
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        db.CreateTable<CoreFile>();
        db.CreateTable<FileAttribute>();
        _service = _provider.GetRequiredService<IMarkiratorService>();
    }

    [TearDown]
    public void TearDown()
    {
        _provider.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }

    [Test]
    public async Task MultipleFiles_AddsAllPairsOnlyToSelectedFilesAndPreservesExistingAttributes()
    {
        // Arrange
        var files = AddFiles(3);
        var original = FileAttribute.Build(null, files[0], "Manual", "cat");
        original.Timestamp = new DateTime(2020, 1, 2);
        using (var scope = _provider.CreateScope())
            scope.ServiceProvider.GetRequiredService<DataConnection>().Insert(original);
        var request = new AddFileAttributes_Params([files[0], files[1], files[0]],
            [new(" Manual ", "cat"), new("Manual", "dog"), new("Rating", "5"), new("Rating", "5")]);

        // Act
        var added = await _service.AddFileAttributes(request);
        var repeated = await _service.AddFileAttributes(request);
        var attributes = ReadAttributes();

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(added, Is.EqualTo(5));
            Assert.That(repeated, Is.Zero);
            Assert.That(attributes, Has.Length.EqualTo(6));
            Assert.That(attributes.Select(x => x.Id).Distinct().Count(), Is.EqualTo(6));
            Assert.That(attributes.Count(x => x.FileInfoId == files[0]), Is.EqualTo(3));
            Assert.That(attributes.Count(x => x.FileInfoId == files[1]), Is.EqualTo(3));
            Assert.That(attributes.Any(x => x.FileInfoId == files[2]), Is.False);
            Assert.That(attributes.Single(x => x.Id == original.Id).Timestamp, Is.EqualTo(original.Timestamp));
        });
    }

    [Test]
    public async Task MoreThanSqliteParameterLimit_ProcessesEntireSelection()
    {
        // Arrange
        var files = AddFiles(1005);

        // Act
        var added = await _service.AddFileAttributes(new(files, [new("Tag", "cat")]));

        // Assert
        Assert.That(added, Is.EqualTo(files.Length));
        Assert.That(ReadAttributes().Select(x => x.FileInfoId), Is.EquivalentTo(files));
    }

    [Test]
    public void MissingFileInLaterBatch_RollsBackPreviouslyInsertedAttributes()
    {
        // Arrange
        var files = AddFiles(200).Append(Guid.NewGuid()).ToArray();

        // Act
        var error = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await _service.AddFileAttributes(new(files, [new("Tag", "cat")])));

        // Assert
        Assert.That(error!.Message, Does.Contain("no longer indexed"));
        Assert.That(ReadAttributes(), Is.Empty);
    }

    [TestCase("")]
    [TestCase("  ")]
    public void InvalidName_RejectsEntireRequest(string name)
    {
        // Arrange
        var files = AddFiles(1);

        // Act
        Assert.ThrowsAsync<ArgumentException>(async () =>
            await _service.AddFileAttributes(new(files, [new("Valid", "cat"), new(name, "dog")])));

        // Assert
        Assert.That(ReadAttributes(), Is.Empty);
    }

    [Test]
    public void EmptyAttributesOrSelection_RejectsRequest()
    {
        // Arrange
        var files = AddFiles(1);

        // Act
        Assert.ThrowsAsync<ArgumentException>(async () => await _service.AddFileAttributes(new(files, [])));
        Assert.ThrowsAsync<ArgumentException>(async () => await _service.AddFileAttributes(new([], [new("Tag", "cat")])));
        Assert.ThrowsAsync<ArgumentException>(async () => await _service.AddFileAttributes(new([Guid.Empty], [new("Tag", "cat")])));

        // Assert
        Assert.That(ReadAttributes(), Is.Empty);
    }

    [Test]
    public void CancelledRequest_DoesNotSaveChanges()
    {
        // Arrange
        var files = AddFiles(1);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        Assert.CatchAsync<OperationCanceledException>(async () =>
            await _service.AddFileAttributes(new(files, [new("Tag", "cat")]), cts.Token));

        // Assert
        Assert.That(ReadAttributes(), Is.Empty);
    }

    [Test]
    public async Task EmptyValue_PersistsAsEmptyString()
    {
        // Arrange
        var files = AddFiles(1);

        // Act
        await _service.AddFileAttributes(new(files, [new("Empty", "")]));

        // Assert
        Assert.That(ReadAttributes().Single().Value, Is.EqualTo(""));
    }

    private Guid[] AddFiles(int count)
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        using var transaction = db.BeginTransaction();
        var files = Enumerable.Range(0, count)
            .Select(i => CoreFile.Build(null, Guid.NewGuid(), $@"C:\images\{i}.jpg")).ToArray();
        foreach (var file in files)
            db.Insert(file);
        transaction.Commit();
        return files.Select(x => x.Id).ToArray();
    }

    private FileAttribute[] ReadAttributes()
    {
        using var scope = _provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<DataConnection>().GetTable<FileAttribute>().ToArray();
    }
}
