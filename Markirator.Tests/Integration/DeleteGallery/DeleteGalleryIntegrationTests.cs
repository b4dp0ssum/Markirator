using LinqToDB;
using LinqToDB.Data;
using Markirator.Core.DataAccess;
using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.FileAttributes;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.DataAccess.Galleries;
using Markirator.Core.UseCases;
using Markirator.Core.UseCases.Galleries.DeleteGallery;
using Markirator.Core.VectorStore;
using Markirator.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using CoreDirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using CoreFileAttribute = Markirator.Core.GalleryManagement.Model.FileAttribute;
using CoreFileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;
using CoreGallery = Markirator.Core.GalleryManagement.Model.Gallery;

namespace Markirator.Tests.Integration.DeleteGallery;

/// <summary>
/// Integration tests for DeleteGallery_UseCase.
/// Verify that deleting a gallery cascades to all related objects.
/// </summary>
[TestFixture]
public class DeleteGalleryIntegrationTests
{
    private string _testDir = null!;
    private string _dbPath = null!;
    private ServiceProvider _serviceProvider = null!;
    private IDeleteGallery_UseCase _useCase = null!;
    private IGalleriesRepository _galleriesRepo = null!;
    private IDirectoriesRepository _directoriesRepo = null!;
    private IFilesRepository _filesRepo = null!;
    private IFileAttributesRepository _fileAttributesRepo = null!;
    private FakeDescriptionVectorStore _vectorStore = null!;
    private Guid _galleryId;

    [SetUp]
    public void Setup()
    {
        // Create a temporary test directory
        _testDir = Path.Combine(Path.GetTempPath(), $"markirator_delete_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);

        // Test database path
        _dbPath = Path.Combine(_testDir, "test_delete.db");

        // Create and configure the DI container with the test database
        _vectorStore = new FakeDescriptionVectorStore();

        var services = new ServiceCollection();
        services.AddLogging(x => x.SetMinimumLevel(LogLevel.Warning));
        services.AddDataAccessWithDbPath(_dbPath);
        services.AddUseCases();
        services.AddSingleton<IDescriptionVectorStore>(_vectorStore);

        _serviceProvider = services.BuildServiceProvider();

        // Initialize the database: create tables using the same code as the application
        _serviceProvider.GetRequiredService<IDbInitializer>().Initialize();

        // Resolve repositories and the use case
        var scope = _serviceProvider.CreateScope();
        _galleriesRepo = scope.ServiceProvider.GetRequiredService<IGalleriesRepository>();
        _directoriesRepo = scope.ServiceProvider.GetRequiredService<IDirectoriesRepository>();
        _filesRepo = scope.ServiceProvider.GetRequiredService<IFilesRepository>();
        _fileAttributesRepo = scope.ServiceProvider.GetRequiredService<IFileAttributesRepository>();
        _useCase = scope.ServiceProvider.GetRequiredService<IDeleteGallery_UseCase>();

        // Create a test gallery
        _galleryId = Guid.NewGuid();
        var gallery = CoreGallery.Build(_galleryId, "TestGallery1", null, _testDir);
        using var insertScope = _serviceProvider.CreateScope();
        var insertDb = insertScope.ServiceProvider.GetRequiredService<DataConnection>();
        insertDb.Insert(gallery);
    }

    [TearDown]
    public void TearDown()
    {
        _serviceProvider?.Dispose();

        // Delete temporary files
        if (Directory.Exists(_testDir))
        {
            try
            {
                Directory.Delete(_testDir, true);
            }
            catch
            {
                // Ignore deletion errors
            }
        }
    }

    [Test]
    public async Task DeleteGallery_ShouldDeleteGalleryItself()
    {
        // Act
        await _useCase.Execute(new DeleteGallery_CaseRequest(_galleryId), CancellationToken.None);

        // Assert: the gallery is deleted
        var galleries = await _galleriesRepo.GetAll();
        Assert.That(galleries.Select(g => g.Id), Does.Not.Contain(_galleryId), "Галерея должна быть удалена");
    }

    [Test]
    public async Task DeleteGallery_ShouldDeleteAllDirectories()
    {
        // Arrange: create directories belonging to the gallery
        var dirId1 = Guid.NewGuid();
        var dirId2 = Guid.NewGuid();
        var dir1 = CoreDirectoryInfo.BuildNew(_galleryId, Path.Combine(_testDir, "subdir1"));
        dir1.Id = dirId1;
        var dir2 = CoreDirectoryInfo.BuildNew(_galleryId, Path.Combine(_testDir, "subdir2"));
        dir2.Id = dirId2;

        using (var insertScope = _serviceProvider.CreateScope())
        {
            var db = insertScope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Insert(dir1);
            db.Insert(dir2);
        }

        // Act
        await _useCase.Execute(new DeleteGallery_CaseRequest(_galleryId), CancellationToken.None);

        // Assert: all directories are deleted
        var allDirs = await _directoriesRepo.GetAll();
        Assert.That(allDirs.Select(d => d.Id), Does.Not.Contain(dirId1), "Первая директория должна быть удалена");
        Assert.That(allDirs.Select(d => d.Id), Does.Not.Contain(dirId2), "Вторая директория должна быть удалена");
    }

    [Test]
    public async Task DeleteGallery_ShouldDeleteAllFiles()
    {
        // Arrange: create a directory and files
        var dirId = Guid.NewGuid();
        var dir = CoreDirectoryInfo.BuildNew(_galleryId, _testDir);
        dir.Id = dirId;

        var fileId1 = Guid.NewGuid();
        var fileId2 = Guid.NewGuid();
        var file1 = CoreFileInfo.Build(fileId1, dirId, Path.Combine(_testDir, "file1.jpg"));
        var file2 = CoreFileInfo.Build(fileId2, dirId, Path.Combine(_testDir, "file2.jpg"));

        using (var insertScope = _serviceProvider.CreateScope())
        {
            var db = insertScope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Insert(dir);
            db.Insert(file1);
            db.Insert(file2);
        }

        // Act
        await _useCase.Execute(new DeleteGallery_CaseRequest(_galleryId), CancellationToken.None);

        // Assert: all files are deleted
        var allFiles = await _filesRepo.GetAll();
        Assert.That(allFiles.Select(f => f.Id), Does.Not.Contain(fileId1), "Первый файл должен быть удалён");
        Assert.That(allFiles.Select(f => f.Id), Does.Not.Contain(fileId2), "Второй файл должен быть удалён");
    }

    [Test]
    public async Task DeleteGallery_ShouldRemoveDescriptionsFromVectorStore()
    {
        // Arrange: a directory with two files whose descriptions are in the vector store
        var dirId = Guid.NewGuid();
        var dir = CoreDirectoryInfo.BuildNew(_galleryId, _testDir);
        dir.Id = dirId;

        var path1 = Path.Combine(_testDir, "described1.jpg");
        var path2 = Path.Combine(_testDir, "described2.jpg");
        var file1 = CoreFileInfo.Build(null, dirId, path1);
        var file2 = CoreFileInfo.Build(null, dirId, path2);

        using (var insertScope = _serviceProvider.CreateScope())
        {
            var db = insertScope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Insert(dir);
            db.Insert(file1);
            db.Insert(file2);
        }

        // Act
        await _useCase.Execute(new DeleteGallery_CaseRequest(_galleryId), CancellationToken.None);

        // Assert: points are deleted along with the files
        Assert.That(_vectorStore.DeletedPaths, Is.EquivalentTo(new[] { path1, path2 }));
    }

    [Test]
    public async Task DeleteGallery_ShouldDeleteAllFileAttributes()
    {
        // Arrange: create the full chain: gallery -> directory -> file -> attributes
        var dirId = Guid.NewGuid();
        var dir = CoreDirectoryInfo.BuildNew(_galleryId, _testDir);
        dir.Id = dirId;

        var fileId = Guid.NewGuid();
        var file = CoreFileInfo.Build(fileId, dirId, Path.Combine(_testDir, "image.jpg"));

        var attrId1 = Guid.NewGuid();
        var attrId2 = Guid.NewGuid();
        var attr1 = CoreFileAttribute.Build(attrId1, fileId, "tag", "nature");
        var attr2 = CoreFileAttribute.Build(attrId2, fileId, "tag", "landscape");

        using (var insertScope = _serviceProvider.CreateScope())
        {
            var db = insertScope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Insert(dir);
            db.Insert(file);
            db.Insert(attr1);
            db.Insert(attr2);
        }

        // Act
        await _useCase.Execute(new DeleteGallery_CaseRequest(_galleryId), CancellationToken.None);

        // Assert: all attributes are deleted
        var allAttrs = await _fileAttributesRepo.GetAll();
        Assert.That(allAttrs.Select(a => a.Id), Does.Not.Contain(attrId1), "Первый атрибут должен быть удалён");
        Assert.That(allAttrs.Select(a => a.Id), Does.Not.Contain(attrId2), "Второй атрибут должен быть удалён");
    }

    [Test]
    public async Task DeleteGallery_ShouldDeleteFullHierarchy_WithNestedDirectories()
    {
        // Arrange: create a nested directory structure with files and attributes
        var dirRoot = CoreDirectoryInfo.BuildNew(_galleryId, _testDir);
        var dirSub1 = CoreDirectoryInfo.BuildNew(_galleryId, Path.Combine(_testDir, "level1"));
        var dirSub2 = CoreDirectoryInfo.BuildNew(_galleryId, Path.Combine(_testDir, "level1", "level2"));

        using (var insertScope = _serviceProvider.CreateScope())
        {
            var db = insertScope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Insert(dirRoot);
            db.Insert(dirSub1);
            db.Insert(dirSub2);
        }

        // Create files in each directory
        var fileInRoot = CoreFileInfo.Build(null, dirRoot.Id, Path.Combine(_testDir, "root.jpg"));
        var fileInSub1 = CoreFileInfo.Build(null, dirSub1.Id, Path.Combine(_testDir, "level1", "l1.jpg"));
        var fileInSub2 = CoreFileInfo.Build(null, dirSub2.Id, Path.Combine(_testDir, "level1", "level2", "l2.jpg"));

        using (var insertScope = _serviceProvider.CreateScope())
        {
            var db = insertScope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Insert(fileInRoot);
            db.Insert(fileInSub1);
            db.Insert(fileInSub2);
        }

        // Create attributes for each file
        var attrRoot = CoreFileAttribute.Build(null, fileInRoot.Id, "source", "root");
        var attrSub1 = CoreFileAttribute.Build(null, fileInSub1.Id, "source", "level1");
        var attrSub2 = CoreFileAttribute.Build(null, fileInSub2.Id, "source", "level2");

        using (var insertScope = _serviceProvider.CreateScope())
        {
            var db = insertScope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Insert(attrRoot);
            db.Insert(attrSub1);
            db.Insert(attrSub2);
        }

        // Store all IDs for assertions
        var allDirIds = new[] { dirRoot.Id, dirSub1.Id, dirSub2.Id };
        var allFileIds = new[] { fileInRoot.Id, fileInSub1.Id, fileInSub2.Id };
        var allAttrIds = new[] { attrRoot.Id, attrSub1.Id, attrSub2.Id };

        // Act
        await _useCase.Execute(new DeleteGallery_CaseRequest(_galleryId), CancellationToken.None);

        // Assert: verify cascading deletion of the entire hierarchy
        var remainingDirs = await _directoriesRepo.GetAll();
        foreach (var dirId in allDirIds)
            Assert.That(remainingDirs.Select(d => d.Id), Does.Not.Contain(dirId), $"Директория {dirId} должна быть удалена");

        var remainingFiles = await _filesRepo.GetAll();
        foreach (var fileId in allFileIds)
            Assert.That(remainingFiles.Select(f => f.Id), Does.Not.Contain(fileId), $"Файл {fileId} должен быть удалён");

        var remainingAttrs = await _fileAttributesRepo.GetAll();
        foreach (var attrId in allAttrIds)
            Assert.That(remainingAttrs.Select(a => a.Id), Does.Not.Contain(attrId), $"Атрибут {attrId} должен быть удалён");

        var remainingGalleries = await _galleriesRepo.GetAll();
        Assert.That(remainingGalleries.Select(g => g.Id), Does.Not.Contain(_galleryId), "Галерея должна быть удалена");
    }

    [Test]
    public async Task DeleteGallery_ShouldNotAffectOtherGalleries()
    {
        // Arrange: create a second gallery with its own data
        var otherGalleryId = Guid.NewGuid();
        var otherGallery = CoreGallery.Build(otherGalleryId, "TestGallery2", null, Path.Combine(_testDir, "other"));

        var otherDirId = Guid.NewGuid();
        var otherDir = CoreDirectoryInfo.BuildNew(otherGalleryId, Path.Combine(_testDir, "other"));
        otherDir.Id = otherDirId;

        var otherFileId = Guid.NewGuid();
        var otherFile = CoreFileInfo.Build(otherFileId, otherDirId, Path.Combine(_testDir, "other", "img.jpg"));

        using (var insertScope = _serviceProvider.CreateScope())
        {
            var db = insertScope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Insert(otherGallery);
            db.Insert(otherDir);
            db.Insert(otherFile);
        }

        // Act: delete the first gallery
        await _useCase.Execute(new DeleteGallery_CaseRequest(_galleryId), CancellationToken.None);

        // Assert: the second gallery and its data remain unchanged
        var remainingGalleries = await _galleriesRepo.GetAll();
        Assert.That(remainingGalleries.Select(g => g.Id), Does.Contain(otherGalleryId), "Другая галерея не должна быть удалена");

        var remainingDirs = await _directoriesRepo.GetAll();
        Assert.That(remainingDirs.Select(d => d.Id), Does.Contain(otherDirId), "Директория другой галереи должна остаться");

        var remainingFiles = await _filesRepo.GetAll();
        Assert.That(remainingFiles.Select(f => f.Id), Does.Contain(otherFileId), "Файл другой галереи должен остаться");
    }

    [Test]
    public async Task DeleteGallery_ShouldHandleEmptyGallery()
    {
        // Arrange: a gallery without directories, files, or attributes
        // (the gallery was already created in SetUp)

        // Act
        await _useCase.Execute(new DeleteGallery_CaseRequest(_galleryId), CancellationToken.None);

        // Assert: the gallery is deleted without errors
        var galleries = await _galleriesRepo.GetAll();
        Assert.That(galleries.Select(g => g.Id), Does.Not.Contain(_galleryId), "Пустая галерея должна быть удалена");
    }
}
