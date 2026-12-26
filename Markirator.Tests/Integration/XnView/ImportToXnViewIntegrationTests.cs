using LinqToDB;
using LinqToDB.Data;
using Markirator.Core.DataAccess;
using Markirator.Core.Reports;
using Markirator.Core.UseCases;
using Markirator.Core.UseCases.Complex.ImportToXnView;
using Markirator.Core.UseCases.Tools.Targets;
using Markirator.Core.XnView;
using Markirator.Core.XnView.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using CoreFileAttribute = Markirator.Core.GalleryManagement.Model.FileAttribute;
using CoreFileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests.Integration.XnView;

[TestFixture]
public class ImportToXnViewIntegrationTests
{
    private string _testDir = null!;
    private TestXnViewSettings _settings = null!;
    private ServiceProvider _services = null!;
    private Guid _fileId;

    [SetUp]
    public void Setup()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"markirator_xnview_import_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);
        _settings = new TestXnViewSettings
        {
            DbFolder = _testDir,
            ImagesCatalogPath = _testDir,
            BackupsFolder = Path.Combine(_testDir, "backups")
        };

        // External database schema, including fields that import must not change.
        using (var connection = new SqliteConnection(_settings.ConnectionString))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE Folders (FolderID INTEGER PRIMARY KEY, Pathname TEXT NOT NULL UNIQUE);
                CREATE TABLE Images (
                    ImageID INTEGER PRIMARY KEY, FolderID INTEGER NOT NULL, Filename TEXT NOT NULL,
                    Size INTEGER, ModifiedDate DATE, Rating INTEGER DEFAULT 0, Color INTEGER DEFAULT 0,
                    Meta BLOB, UNIQUE (Filename, FolderID));
                CREATE TABLE Tags (
                    TagID INTEGER PRIMARY KEY AUTOINCREMENT, Label CHAR(64), ParentID INTEGER, ID INTEGER,
                    Hidden INTEGER DEFAULT 0, Description CHAR(96), Shortcut CHAR(32),
                    UNIQUE (Label, ParentID));
                CREATE TABLE TagsTree (
                    ImageID INTEGER NOT NULL, TagID INTEGER NOT NULL, UNIQUE (ImageID, TagID));
                INSERT INTO Folders VALUES (1, '@/');
                INSERT INTO Images VALUES (1, 1, 'image.jpg', 123, '2026-01-01', 2, 4, X'010203');
                INSERT INTO Images VALUES (2, 1, 'other.jpg', 456, '2026-01-02', 3, 1, X'040506');
                """;
            command.ExecuteNonQuery();
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataAccessWithDbPath(Path.Combine(_testDir, "markirator.db"));
        services.AddUseCases();
        services.AddXnView();
        services.AddSingleton<IXnViewSettings>(_settings);
        _services = services.BuildServiceProvider();
        _services.GetRequiredService<IDbInitializer>().Initialize();

        _fileId = Guid.NewGuid();
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        db.Insert(CoreFileInfo.Build(_fileId, Guid.NewGuid(), Path.Combine(_testDir, "image.jpg")));
    }

    [TearDown]
    public void TearDown()
    {
        _services?.Dispose();
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_testDir))
            Directory.Delete(_testDir, recursive: true);
    }

    [TestCase("0", 0)]
    [TestCase("1", 1)]
    [TestCase("2", 2)]
    [TestCase("3", 3)]
    [TestCase("4", 4)]
    [TestCase("5", 5)]
    public async Task UserRateIsImportedAsRatingInsteadOfTag(string value, int expected)
    {
        AddAttribute("UserRate", value);
        AddAttribute("WD_Tag", "cat");

        await Import();

        Assert.Multiple(() =>
        {
            Assert.That(ReadScalar("SELECT Rating FROM Images WHERE ImageID = 1"), Is.EqualTo((long)expected));
            Assert.That(ReadScalar("SELECT Rating FROM Images WHERE ImageID = 2"), Is.EqualTo(3L));
            Assert.That(ReadScalar("SELECT COUNT(*) FROM Tags WHERE Label = '" + value + "'"), Is.EqualTo(0L));
            Assert.That(ReadScalar("""
                SELECT COUNT(*) FROM TagsTree tt JOIN Tags t ON t.TagID = tt.TagID
                WHERE tt.ImageID = 1 AND t.Label = 'cat'
                """), Is.EqualTo(1L));
            Assert.That(ReadScalar("""
                SELECT COUNT(*) FROM Images WHERE ImageID = 1 AND FolderID = 1 AND Filename = 'image.jpg'
                AND Size = 123 AND ModifiedDate = '2026-01-01' AND Color = 4 AND Meta = X'010203'
                """), Is.EqualTo(1L));
        });

        var backup = Directory.GetFiles(_settings.BackupsFolder, "*.db").Single();
        Assert.That(ReadScalar("SELECT Rating FROM Images WHERE ImageID = 1", backup), Is.EqualTo(2L));
    }

    [Test]
    public async Task RatingOnlyFileAndCaseInsensitiveNameAreSupported()
    {
        AddAttribute("userrate", "5");

        await Import();

        Assert.That(ReadScalar("SELECT Rating FROM Images WHERE ImageID = 1"), Is.EqualTo(5L));
        Assert.That(ReadScalar("SELECT COUNT(*) FROM TagsTree"), Is.EqualTo(0L));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("invalid")]
    [TestCase("-1")]
    [TestCase("6")]
    [TestCase("3.5")]
    [TestCase("999999999999")]
    public async Task InvalidRatingIsReportedAndDoesNotOverwriteExistingRating(string? value)
    {
        AddAttribute("UserRate", value);
        AddAttribute("WD_Tag", "cat");

        var result = await Import();

        Assert.That(ReadScalar("SELECT Rating FROM Images WHERE ImageID = 1"), Is.EqualTo(2L));
        Assert.That(result.Report.Records.Any(x =>
            x.Level == ReportLevel.Warning && x.Message.Contains("UserRate")), Is.True);
        Assert.That(ReadScalar("SELECT COUNT(*) FROM TagsTree"), Is.EqualTo(1L));
    }

    [Test]
    public async Task MissingUserRatePreservesExistingRatingAndImportsNumericTags()
    {
        AddAttribute("Manual", "5");

        await Import();

        Assert.That(ReadScalar("SELECT Rating FROM Images WHERE ImageID = 1"), Is.EqualTo(2L));
        Assert.That(ReadScalar("SELECT COUNT(*) FROM Tags WHERE Label = '5'"), Is.EqualTo(1L));
    }

    [Test]
    public async Task ConflictingUserRatesAreReportedWithoutChoosingArbitraryRating()
    {
        AddAttribute("UserRate", "1");
        AddAttribute("UserRate", "5");

        var result = await Import();

        Assert.That(ReadScalar("SELECT Rating FROM Images WHERE ImageID = 1"), Is.EqualTo(2L));
        Assert.That(result.Report.Records.Any(x =>
            x.Level == ReportLevel.Warning && x.Message.Contains("UserRate")), Is.True);
    }

    [Test]
    public async Task RepeatedImportUpdatesRatingWithoutDuplicatingTags()
    {
        AddAttribute("UserRate", "4");
        AddAttribute("WD_Tag", "cat");
        await Import();

        using (var scope = _services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
            db.GetTable<CoreFileAttribute>()
                .Where(x => x.FileInfoId == _fileId && x.Name == "UserRate")
                .Set(x => x.Value, "5")
                .Update();
        }

        await Import();
        await Import();

        Assert.That(ReadScalar("SELECT Rating FROM Images WHERE ImageID = 1"), Is.EqualTo(5L));
        Assert.That(ReadScalar("SELECT COUNT(*) FROM TagsTree"), Is.EqualTo(1L));
    }

    [Test]
    public async Task UnindexedImageIsReportedAndDoesNotChangeOtherRatings()
    {
        AddAttribute("UserRate", "5");
        using (var connection = new SqliteConnection(_settings.ConnectionString))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM Images WHERE ImageID = 1";
            command.ExecuteNonQuery();
        }

        var result = await Import();

        Assert.That(ReadScalar("SELECT Rating FROM Images WHERE ImageID = 2"), Is.EqualTo(3L));
        Assert.That(result.Report.Records.Any(x =>
            x.Level == ReportLevel.Warning && x.Message.Contains("Image not found")), Is.True);
    }

    private void AddAttribute(string name, string? value)
    {
        using var scope = _services.CreateScope();
        var attribute = CoreFileAttribute.Build(null, _fileId, name, string.Empty);
        attribute.Value = value;
        scope.ServiceProvider.GetRequiredService<DataConnection>().Insert(attribute);
    }

    private async Task<ImportToXnView_Result> Import()
    {
        using var scope = _services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IImportToXnView_UseCase>()
            .Execute(new(new Targets(null, null, [_fileId])), CancellationToken.None);
    }

    private object? ReadScalar(string sql, string? dbPath = null)
    {
        using var connection = new SqliteConnection($"Data Source={dbPath ?? _settings.DbPath};Mode=ReadOnly");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private sealed class TestXnViewSettings : IXnViewSettings
    {
        public string DbFolder { get; set; } = string.Empty;
        public string ImagesCatalogPath { get; set; } = string.Empty;
        public string BackupsFolder { get; set; } = string.Empty;
        public int BackupsToKeep { get; set; }
        public string DbPath => Path.Combine(DbFolder, "XnView.db");
        public string ConnectionString => $"Data Source={DbPath};";
    }
}
