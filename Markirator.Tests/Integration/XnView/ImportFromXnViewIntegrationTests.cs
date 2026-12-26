using LinqToDB;
using LinqToDB.Data;
using Markirator.Core;
using Markirator.Core.DataAccess;
using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.Reports;
using Markirator.Core.UseCases;
using Markirator.Core.UseCases.Complex.ImportFromXnView;
using Markirator.Core.UseCases.Tools.Targets;
using Markirator.Core.XnView;
using Markirator.Core.XnView.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using CoreAttribute = Markirator.Core.GalleryManagement.Model.FileAttribute;
using CoreDirectory = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using CoreFile = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests.Integration.XnView;

[TestFixture]
public class ImportFromXnViewIntegrationTests
{
    private string _directory = null!;
    private TestSettings _settings = null!;
    private ServiceProvider _provider = null!;
    private IMarkiratorService _service = null!;
    private Guid _fileId;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"xnview-read-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        _settings = new TestSettings { DbFolder = _directory, ImagesCatalogPath = _directory };
        ExecuteExternal("""
            CREATE TABLE Folders (FolderID INTEGER PRIMARY KEY, Pathname TEXT);
            CREATE TABLE Images (ImageID INTEGER PRIMARY KEY, FolderID INTEGER, Filename TEXT, Rating INTEGER);
            CREATE TABLE Tags (TagID INTEGER PRIMARY KEY, Label TEXT, ParentID INTEGER);
            CREATE TABLE TagsTree (ImageID INTEGER, TagID INTEGER);
            INSERT INTO Folders VALUES (1, '@/');
            INSERT INTO Images VALUES (1, 1, 'image.jpg', 4), (2, 1, 'other.jpg', 1);
            INSERT INTO Tags VALUES (1, 'Animals', -1), (2, 'Cats', 1), (3, 'Places', -1), (4, 'Cats', 3);
            INSERT INTO TagsTree VALUES (1, 2), (1, 4), (2, 1);
            """);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataAccessWithDbPath(Path.Combine(_directory, "markirator.db"));
        services.AddUseCases();
        services.AddXnView();
        services.AddSingleton<IXnViewSettings>(_settings);
        services.AddSingleton<IMarkiratorService, MarkiratorService>();
        _provider = services.BuildServiceProvider();
        _provider.GetRequiredService<IDbInitializer>().Initialize();
        _service = _provider.GetRequiredService<IMarkiratorService>();
        _fileId = AddFile(Path.Combine(_directory, "image.jpg"));
    }

    [TearDown]
    public void TearDown()
    {
        _provider?.Dispose();
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    [Test]
    public async Task NestedCategories_ImportsFullPathsAndRatingWithoutChangingExternalDatabase()
    {
        // Arrange
        var otherId = AddFile(Path.Combine(_directory, "other.jpg"));
        var originalDatabase = File.ReadAllBytes(_settings.DbPath);

        // Act
        var result = await Import();
        var attributes = ReadAttributes();

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(attributes.Where(x => x.Name == "XnView_Tag").Select(x => x.Value),
                Is.EquivalentTo(new[] { "Animals/Cats", "Places/Cats" }));
            Assert.That(attributes.Single(x => x.Name == "UserRate").Value, Is.EqualTo("4"));
            Assert.That(attributes.All(x => x.FileInfoId == _fileId), Is.True);
            Assert.That(attributes.Any(x => x.FileInfoId == otherId), Is.False);
            Assert.That(result.Report.Records.Any(x => x.Level == ReportLevel.Warning), Is.False);
            Assert.That(File.ReadAllBytes(_settings.DbPath), Is.EqualTo(originalDatabase));
            Assert.That(Directory.Exists(_settings.BackupsFolder), Is.False);
        });
    }

    [Test]
    public async Task AddOnly_PreservesExistingAttributesAndRatingAndSkipsDuplicates()
    {
        // Arrange
        var manual = AddAttribute("Manual", "keep");
        var category = AddAttribute("XnView_Tag", "Animals/Cats");
        var stale = AddAttribute("XnView_Tag", "Old");
        var rating = AddAttribute("userrate", "2");

        // Act
        await Import();
        await Import();
        var attributes = ReadAttributes();

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(attributes, Has.Length.EqualTo(5));
            Assert.That(attributes.Single(x => x.Id == manual.Id).Timestamp, Is.EqualTo(manual.Timestamp));
            Assert.That(attributes.Single(x => x.Id == category.Id).Timestamp, Is.EqualTo(category.Timestamp));
            Assert.That(attributes.Any(x => x.Id == stale.Id), Is.True);
            Assert.That(attributes.Single(x => x.Id == rating.Id).Value, Is.EqualTo("2"));
            Assert.That(attributes.Count(x => x.Name == "XnView_Tag" && x.Value == "Animals/Cats"), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task AddAndUpdate_SynchronizesImportedAttributesAndPreservesOtherSources()
    {
        // Arrange
        var manual = AddAttribute("Manual", "keep");
        var wd = AddAttribute("WD_Tag", "Animals/Cats");
        var description = AddAttribute("LLM_Description", "Existing description");
        var unchanged = AddAttribute("XnView_Tag", "Animals/Cats");
        AddAttribute("xnview_tag", "Old");
        AddAttribute("XnView_Tag", "Animals/Cats");
        AddAttribute("UserRate", "2");
        AddAttribute("userrate", "5");

        // Act
        await Import(XnViewImportStrategy.AddAndUpdate);
        var first = ReadAttributes();
        await Import(XnViewImportStrategy.AddAndUpdate);
        var repeated = ReadAttributes();

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(first, Has.Length.EqualTo(6));
            Assert.That(first.Where(x => x.Name == "XnView_Tag").Select(x => x.Value),
                Is.EquivalentTo(new[] { "Animals/Cats", "Places/Cats" }));
            Assert.That(first.Single(x => x.Name == "UserRate").Value, Is.EqualTo("4"));
            Assert.That(first.Single(x => x.Id == unchanged.Id).Timestamp, Is.EqualTo(unchanged.Timestamp));
            Assert.That(first.Single(x => x.Id == manual.Id).Timestamp, Is.EqualTo(manual.Timestamp));
            Assert.That(first.Any(x => x.Id == wd.Id), Is.True);
            Assert.That(first.Any(x => x.Id == description.Id), Is.True);
            Assert.That(repeated.Select(x => (x.Id, x.Timestamp)), Is.EquivalentTo(first.Select(x => (x.Id, x.Timestamp))));
        });
    }

    [Test]
    public async Task CategoriesRemovedInXnView_UpdateClearsOnlyImportedCategories()
    {
        // Arrange
        AddAttribute("XnView_Tag", "Old");
        AddAttribute("Manual", "keep");
        ExecuteExternal("DELETE FROM TagsTree WHERE ImageID = 1; UPDATE Images SET Rating = 0 WHERE ImageID = 1;");

        // Act
        await Import(XnViewImportStrategy.AddAndUpdate);

        // Assert
        var attributes = ReadAttributes();
        Assert.That(attributes.Any(x => x.Name == "XnView_Tag"), Is.False);
        Assert.That(attributes.Single(x => x.Name == "UserRate").Value, Is.EqualTo("0"));
        Assert.That(attributes.Single(x => x.Name == "Manual").Value, Is.EqualTo("keep"));
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    public async Task ValidRating_ImportsAsUserRate(int rating)
    {
        // Arrange
        ExecuteExternal($"UPDATE Images SET Rating = {rating} WHERE ImageID = 1");

        // Act
        await Import();

        // Assert
        Assert.That(ReadAttributes().Single(x => x.Name == "UserRate").Value, Is.EqualTo(rating.ToString()));
    }

    [TestCase("-1")]
    [TestCase("6")]
    [TestCase("NULL")]
    [TestCase("'invalid'")]
    [TestCase("3.5")]
    [TestCase("9999999999999")]
    public async Task InvalidRating_ReportsWarningAndPreservesExistingUserRate(string ratingSql)
    {
        // Arrange
        AddAttribute("UserRate", "3");
        ExecuteExternal($"UPDATE Images SET Rating = {ratingSql} WHERE ImageID = 1");

        // Act
        var result = await Import(XnViewImportStrategy.AddAndUpdate);

        // Assert
        Assert.That(ReadAttributes().Single(x => x.Name == "UserRate").Value, Is.EqualTo("3"));
        Assert.That(result.Report.Records.Any(x => x.Level == ReportLevel.Warning && x.Message.Contains("rating")), Is.True);
    }

    [TestCase("@sub/")]
    [TestCase("@/sub/")]
    [TestCase("absolute")]
    public async Task SupportedFolderFormats_MatchFullPathIgnoringCase(string folder)
    {
        // Arrange
        var subfolder = Path.Combine(_directory, "sub");
        var id = AddFile(Path.Combine(subfolder, "IMAGE.JPG"));
        ExecuteExternal(
            "UPDATE Folders SET Pathname = $path WHERE FolderID = 1",
            folder == "absolute" ? subfolder.Replace('\\', '/') + "/" : folder);

        // Act
        await Import(fileIds: [id]);

        // Assert
        Assert.That(ReadAttributes().Count(x => x.FileInfoId == id), Is.EqualTo(3));
    }

    [Test]
    public async Task SameFilenameInDifferentFolders_DoesNotMatchByFilenameAlone()
    {
        // Arrange
        var id = AddFile(Path.Combine(_directory, "different", "image.jpg"));
        AddAttribute("XnView_Tag", "keep", id);

        // Act
        var result = await Import(XnViewImportStrategy.AddAndUpdate, [id]);

        // Assert
        Assert.That(ReadAttributes().Single().Value, Is.EqualTo("keep"));
        Assert.That(result.Report.Records.Any(x => x.Message.Contains("Image not found")), Is.True);
    }

    [Test]
    public async Task DuplicateExternalPaths_ReportsAmbiguityAndPreservesAttributes()
    {
        // Arrange
        AddAttribute("XnView_Tag", "keep");
        ExecuteExternal("INSERT INTO Images VALUES (3, 1, 'IMAGE.JPG', 5)");

        // Act
        var result = await Import(XnViewImportStrategy.AddAndUpdate);

        // Assert
        Assert.That(ReadAttributes().Single().Value, Is.EqualTo("keep"));
        Assert.That(result.Report.Records.Any(x => x.Message.Contains("Ambiguous")), Is.True);
    }

    [TestCase("UPDATE Tags SET ParentID = 2 WHERE TagID = 1")]
    [TestCase("UPDATE Tags SET ParentID = 999 WHERE TagID = 2")]
    [TestCase("DELETE FROM Tags WHERE TagID = 2")]
    public async Task BrokenHierarchy_ReportsWarningAndPreservesImportedCategories(string sql)
    {
        // Arrange
        AddAttribute("XnView_Tag", "keep");
        ExecuteExternal(sql);

        // Act
        var result = await Import(XnViewImportStrategy.AddAndUpdate);

        // Assert
        Assert.That(ReadAttributes().Single(x => x.Name == "XnView_Tag").Value, Is.EqualTo("keep"));
        Assert.That(ReadAttributes().Single(x => x.Name == "UserRate").Value, Is.EqualTo("4"));
        Assert.That(result.Report.Records.Any(x => x.Message.Contains("hierarchy")), Is.True);
    }

    [Test]
    public async Task CategoryWithLiteralSeparator_EscapesNameWithoutCollidingWithHierarchy()
    {
        // Arrange
        ExecuteExternal("INSERT INTO Tags VALUES (5, 'Animals/Cats', -1); INSERT INTO TagsTree VALUES (1, 5);");

        // Act
        await Import();

        // Assert
        Assert.That(ReadAttributes().Where(x => x.Name == "XnView_Tag").Select(x => x.Value),
            Is.EquivalentTo(new[] { "Animals/Cats", "Places/Cats", @"Animals\/Cats" }));
    }

    [Test]
    public void MissingExternalDatabase_FailsWithoutCreatingDatabaseOrChangingAttributes()
    {
        // Arrange
        AddAttribute("Manual", "keep");
        File.Delete(_settings.DbPath);

        // Act
        Assert.ThrowsAsync<FileNotFoundException>(async () => await Import());

        // Assert
        Assert.That(File.Exists(_settings.DbPath), Is.False);
        Assert.That(ReadAttributes().Single().Value, Is.EqualTo("keep"));
    }

    [Test]
    public void CancelledRequest_DoesNotChangeAttributes()
    {
        // Arrange
        AddAttribute("Manual", "keep");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        Assert.CatchAsync<OperationCanceledException>(async () =>
            await _service.ImportFromXnView(new(new Targets(null, null, [_fileId])), cts.Token));

        // Assert
        Assert.That(ReadAttributes().Single().Value, Is.EqualTo("keep"));
    }

    [Test]
    public void DatabaseFailure_RollsBackDeletionsAndInserts()
    {
        // Arrange
        var original = AddAttribute("XnView_Tag", "Old");
        using (var scope = _provider.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<DataConnection>().Execute("""
                CREATE TRIGGER reject_import BEFORE INSERT ON FileAttributes
                WHEN NEW.Name = 'UserRate'
                BEGIN SELECT RAISE(ABORT, 'Import rejected'); END
                """);
        }

        // Act
        Assert.CatchAsync<Exception>(async () => await Import(XnViewImportStrategy.AddAndUpdate));

        // Assert
        var remaining = ReadAttributes().Single();
        Assert.That(remaining.Id, Is.EqualTo(original.Id));
        Assert.That(remaining.Value, Is.EqualTo("Old"));
    }

    [Test]
    public void MissingFileInLaterBatch_RollsBackEarlierBatch()
    {
        // Arrange
        var files = Enumerable.Range(0, 200)
            .Select(i => new XnViewFileAttributes(AddFile(Path.Combine(_directory, $"{i}.jpg")), ["Cat"], 1))
            .Append(new XnViewFileAttributes(Guid.NewGuid(), ["Cat"], 1))
            .ToArray();
        using var scope = _provider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IFileAttributesRepository>();

        // Act
        Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await repository.ImportXnViewAttributes(files, updateExisting: true, CancellationToken.None));

        // Assert
        Assert.That(ReadAttributes(), Is.Empty);
    }

    [Test]
    public async Task LargeSelection_ProcessesAllBatches()
    {
        // Arrange
        Guid[] ids;
        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
            using var transaction = db.BeginTransaction();
            var files = Enumerable.Range(0, 1005)
                .Select(i => CoreFile.Build(null, Guid.NewGuid(), Path.Combine(_directory, $"{i}.jpg")))
                .ToArray();
            foreach (var file in files)
                db.Insert(file);
            transaction.Commit();
            ids = files.Select(x => x.Id).ToArray();
        }
        using (var connection = new SqliteConnection(_settings.ConnectionString))
        {
            connection.Open();
            using var transaction = connection.BeginTransaction();
            for (var i = 0; i < ids.Length; i++)
            {
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = """
                    INSERT INTO Images VALUES ($id, 1, $name, 2);
                    INSERT INTO TagsTree VALUES ($id, 2);
                    """;
                command.Parameters.AddWithValue("$id", i + 10);
                command.Parameters.AddWithValue("$name", $"{i}.jpg");
                command.ExecuteNonQuery();
            }
            transaction.Commit();
        }

        // Act
        await Import(fileIds: ids);

        // Assert
        Assert.That(ReadAttributes(), Has.Length.EqualTo(ids.Length * 2));
        Assert.That(ReadAttributes().Select(x => x.FileInfoId).Distinct(), Is.EquivalentTo(ids));
    }

    [Test]
    public async Task GalleryAndDirectoryTargets_OnlyImportFilesWithinScope()
    {
        // Arrange
        var galleryId = Guid.NewGuid();
        var directoryId = Guid.NewGuid();
        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Insert(new CoreDirectory { Id = directoryId, GalleryId = galleryId, Path = _directory });
            db.GetTable<CoreFile>()
                .Where(x => x.Id == _fileId)
                .Set(x => x.DirectoryId, directoryId)
                .Update();
        }
        AddFile(Path.Combine(_directory, "other.jpg"));

        // Act
        await _service.ImportFromXnView(new(new Targets([galleryId], null, null)));
        await _service.ImportFromXnView(new(new Targets(null, [directoryId], null)));

        // Assert
        Assert.That(ReadAttributes(), Has.Length.EqualTo(3));
        Assert.That(ReadAttributes().All(x => x.FileInfoId == _fileId), Is.True);
    }

    [Test]
    public async Task ActiveWalDatabase_ReadsCommittedChangesWithoutWritingToXnView()
    {
        // Arrange
        using var connection = new SqliteConnection(_settings.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode=WAL; UPDATE Images SET Rating = 5 WHERE ImageID = 1;";
        command.ExecuteNonQuery();
        var walPath = _settings.DbPath + "-wal";
        var walBytes = ReadSharedFile(walPath);

        // Act
        await Import();

        // Assert
        Assert.That(ReadAttributes().Single(x => x.Name == "UserRate").Value, Is.EqualTo("5"));
        Assert.That(ReadSharedFile(walPath), Is.EqualTo(walBytes));
    }

    [Test]
    public void CancellationAfterFirstBatch_RollsBackAlreadyAppliedChanges()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var imports = Enumerable.Range(0, 201)
            .Select(i => new XnViewFileAttributes(AddFile(Path.Combine(_directory, $"{i}.jpg")), ["Cat"], 1))
            .ToArray();
        var collection = new CancellingCollection(imports, cts);
        using var scope = _provider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IFileAttributesRepository>();

        // Act
        Assert.CatchAsync<OperationCanceledException>(async () =>
            await repository.ImportXnViewAttributes(collection, updateExisting: true, cts.Token));

        // Assert
        Assert.That(collection.CancelledAfterFirstBatch, Is.True);
        Assert.That(ReadAttributes(), Is.Empty);
    }

    private Task<ImportFromXnView_Result> Import(
        XnViewImportStrategy strategy = XnViewImportStrategy.AddOnly,
        Guid[]? fileIds = null)
    {
        return _service.ImportFromXnView(new(
            new Targets(null, null, fileIds ?? [_fileId]),
            Strategy: strategy));
    }

    private Guid AddFile(string path)
    {
        using var scope = _provider.CreateScope();
        var file = CoreFile.Build(null, Guid.NewGuid(), path);
        scope.ServiceProvider.GetRequiredService<DataConnection>().Insert(file);
        return file.Id;
    }

    private CoreAttribute AddAttribute(string name, string value, Guid? fileId = null)
    {
        using var scope = _provider.CreateScope();
        var attribute = CoreAttribute.Build(null, fileId ?? _fileId, name, value);
        attribute.Timestamp = new DateTime(2020, 1, 2);
        scope.ServiceProvider.GetRequiredService<DataConnection>().Insert(attribute);
        return attribute;
    }

    private CoreAttribute[] ReadAttributes()
    {
        using var scope = _provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<DataConnection>().GetTable<CoreAttribute>().ToArray();
    }

    private void ExecuteExternal(string sql, string? path = null)
    {
        using var connection = new SqliteConnection(_settings.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        if (path is not null)
            command.Parameters.AddWithValue("$path", path);
        command.ExecuteNonQuery();
    }

    private static byte[] ReadSharedFile(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private sealed class TestSettings : IXnViewSettings
    {
        public string DbFolder { get; set; } = string.Empty;
        public string ImagesCatalogPath { get; set; } = string.Empty;
        public string BackupsFolder => Path.Combine(DbFolder, "backups");
        public int BackupsToKeep => 5;
        public string DbPath => Path.Combine(DbFolder, "XnView.db");
        public string ConnectionString => $"Data Source={DbPath};Pooling=False";
    }

    private sealed class CancellingCollection(
        XnViewFileAttributes[] files,
        CancellationTokenSource cts) : IReadOnlyCollection<XnViewFileAttributes>
    {
        public int Count => files.Length;
        public bool CancelledAfterFirstBatch { get; private set; }

        public IEnumerator<XnViewFileAttributes> GetEnumerator()
        {
            for (var i = 0; i < files.Length; i++)
            {
                if (i == 200)
                {
                    CancelledAfterFirstBatch = true;
                    cts.Cancel();
                }

                yield return files[i];
            }
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
