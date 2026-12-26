using Markirator.Core.XnView.Settings;
using Markirator.Core.XnView.Tools.Backup;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace Markirator.Tests.Unit.XnView;

/// <summary>
/// Tests for backing up the external XnView database before import.
/// </summary>
[TestFixture]
public class XnViewDbBackuperTests
{
    private string _testDir = null!;
    private string _dbFolder = null!;
    private string _backupsFolder = null!;
    private StubXnViewSettings _settings = null!;
    private XnViewDbBackuper _backuper = null!;

    [SetUp]
    public void Setup()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"markirator_xnview_backup_{Guid.NewGuid():N}");
        _dbFolder = Path.Combine(_testDir, "db");
        _backupsFolder = Path.Combine(_testDir, "backups");

        Directory.CreateDirectory(_dbFolder);

        _settings = new StubXnViewSettings
        {
            DbFolder = _dbFolder,
            ImagesCatalogPath = _testDir,
            BackupsFolder = _backupsFolder,
            BackupsToKeep = 2
        };

        _backuper = new XnViewDbBackuper(_settings, NullLogger<XnViewDbBackuper>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(_testDir))
            Directory.Delete(_testDir, recursive: true);
    }

    [Test]
    public async Task CreateBackup_ShouldCopyDatabaseContent()
    {
        CreateXnViewDb("cosplay");

        var backupPath = await _backuper.CreateBackup(CancellationToken.None);

        Assert.That(File.Exists(backupPath), Is.True, "Backup file was not created");
        Assert.That(ReadTagLabels(backupPath), Is.EqualTo(new[] { "cosplay" }));
    }

    [Test]
    public async Task CreateBackup_ShouldNotChangeSourceDatabase()
    {
        CreateXnViewDb("cosplay");

        await _backuper.CreateBackup(CancellationToken.None);

        Assert.That(ReadTagLabels(_settings.DbPath), Is.EqualTo(new[] { "cosplay" }));
    }

    [Test]
    public void CreateBackup_ShouldThrowWhenDatabaseIsMissing()
    {
        Assert.ThrowsAsync<FileNotFoundException>(() => _backuper.CreateBackup(CancellationToken.None));
    }

    [Test]
    public async Task CreateBackup_ShouldKeepOnlyConfiguredNumberOfBackups()
    {
        CreateXnViewDb("cosplay");

        var first = await _backuper.CreateBackup(CancellationToken.None);
        var second = await _backuper.CreateBackup(CancellationToken.None);
        var third = await _backuper.CreateBackup(CancellationToken.None);

        Assert.Multiple(() =>
        {
            // BackupsToKeep = 2: the oldest backup must be deleted
            Assert.That(File.Exists(first), Is.False, "Obsolete backup was not removed");
            Assert.That(File.Exists(second), Is.True);
            Assert.That(File.Exists(third), Is.True);
        });
    }

    [Test]
    public async Task CreateBackup_ShouldKeepAllBackupsWhenLimitIsZero()
    {
        _settings.BackupsToKeep = 0;
        CreateXnViewDb("cosplay");

        var first = await _backuper.CreateBackup(CancellationToken.None);
        var second = await _backuper.CreateBackup(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(first), Is.True);
            Assert.That(File.Exists(second), Is.True);
        });
    }

    private void CreateXnViewDb(string tagLabel)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _settings.DbPath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();

        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText =
            "CREATE TABLE Tags (Id INTEGER PRIMARY KEY, Label TEXT NOT NULL);" +
            "INSERT INTO Tags (Label) VALUES ($label);";
        command.Parameters.AddWithValue("$label", tagLabel);
        command.ExecuteNonQuery();
    }

    private static string[] ReadTagLabels(string dbPath)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWrite
        }.ToString();

        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Label FROM Tags ORDER BY Id;";

        var labels = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            labels.Add(reader.GetString(0));

        return labels.ToArray();
    }

    private sealed class StubXnViewSettings : IXnViewSettings
    {
        public string DbFolder { get; set; } = string.Empty;
        public string ImagesCatalogPath { get; set; } = string.Empty;
        public string BackupsFolder { get; set; } = string.Empty;
        public int BackupsToKeep { get; set; }

        public string DbPath => Path.Combine(DbFolder, "XnView.db");
        public string ConnectionString => $"Data Source={DbPath};";
    }
}
