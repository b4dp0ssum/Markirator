using LinqToDB;
using LinqToDB.Data;
using Markirator.Core.DataAccess;
using Markirator.Core.GalleryManagement.Model;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using CoreDirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using CoreFileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests.Integration.DataAccess;

[TestFixture]
public class DbInitializerTests
{
    private string _dbPath = null!;
    private DataOptions _options = null!;
    private DbInitializer _initializer = null!;

    [SetUp]
    public void Setup()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"markirator_indexes_{Guid.NewGuid():N}.db");
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _dbPath,
            Pooling = false
        }.ToString();
        _options = new DataOptions().UseSQLite().UseConnectionString(connectionString);
        _initializer = new DbInitializer(_options, NullLogger<DbInitializer>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        File.Delete(_dbPath);
    }

    [Test]
    public void Initialize_NewDatabase_CreatesIndexes()
    {
        _initializer.Initialize();

        AssertIndexes();
    }

    [Test]
    public void Initialize_CalledTwice_DoesNotDuplicateIndexes()
    {
        _initializer.Initialize();
        _initializer.Initialize();

        AssertIndexes();
    }

    [Test]
    public void Initialize_ExistingDatabase_AddsIndexesAndPreservesData()
    {
        var file = CoreFileInfo.Build(null, Guid.NewGuid(), "image.jpg");
        using (var db = new DataConnection(_options))
        {
            db.CreateTable<Gallery>();
            db.CreateTable<CoreDirectoryInfo>();
            db.CreateTable<CoreFileInfo>();
            db.CreateTable<FileAttribute>();
            db.Insert(file);
        }

        _initializer.Initialize();

        AssertIndexes();
        using var connection = new DataConnection(_options);
        var storedFile = connection.GetTable<CoreFileInfo>().Single();
        Assert.Multiple(() =>
        {
            Assert.That(storedFile.Id, Is.EqualTo(file.Id));
            Assert.That(storedFile.DirectoryId, Is.EqualTo(file.DirectoryId));
            Assert.That(storedFile.FilePath, Is.EqualTo(file.FilePath));
        });
    }

    private void AssertIndexes()
    {
        using var db = new DataConnection(_options);
        var definitions = db.Query<string>(
            "SELECT sql FROM sqlite_master WHERE type = 'index' AND sql IS NOT NULL").ToArray();

        Assert.That(definitions, Is.EquivalentTo(new[]
        {
            "CREATE INDEX IX_ImageSets_GalleryId_ParentId ON ImageSets (GalleryId, ParentId)",
            "CREATE UNIQUE INDEX IX_ImageSetFiles_SetId_FileInfoId ON ImageSetFiles (SetId, FileInfoId)",
            "CREATE INDEX IX_ImageSetFiles_FileInfoId ON ImageSetFiles (FileInfoId)",
            "CREATE INDEX IX_Files_ContentHash ON Files (ContentHash)",
            "CREATE INDEX IX_Directories_GalleryId_Path ON Directories (GalleryId, Path)",
            "CREATE INDEX IX_Files_DirectoryId ON Files (DirectoryId)",
            "CREATE INDEX IX_Files_FilePath ON Files (FilePath)",
            "CREATE INDEX IX_FileAttributes_FileInfoId_Name ON FileAttributes (FileInfoId, Name)",
            "CREATE INDEX IX_FileAttributes_LowerValue ON FileAttributes (lower(Value))"
        }));
    }
}
