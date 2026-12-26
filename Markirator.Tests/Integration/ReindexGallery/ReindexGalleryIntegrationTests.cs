using LinqToDB;
using LinqToDB.Data;
using Markirator.Core;
using Markirator.Core.DataAccess;
using Markirator.Core.DataAccess.Directories;
using Markirator.Core.DataAccess.Files;
using Markirator.Core.FileSystem;
using Markirator.Core.Inference;
using Markirator.Core.UseCases;
using Markirator.Core.UseCases.Complex.ReindexPath;
using Markirator.Core.UseCases.Files.GetFileInfosForDirectory;
using Markirator.Core.UseCases.Sets.AddFilesToSet;
using Markirator.Core.UseCases.Sets.CreateSet;
using Markirator.Core.UseCases.Sets.GetSetFiles;
using Markirator.Core.VectorStore;
using Markirator.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using CoreDirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using CoreFileAttribute = Markirator.Core.GalleryManagement.Model.FileAttribute;
using CoreFileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;
using CoreGallery = Markirator.Core.GalleryManagement.Model.Gallery;

namespace Markirator.Tests.Integration.ReindexGallery;

/// <summary>
/// Integration tests for IMarkiratorService.ReindexGallery.
/// Use a temporary SQLite database and temporary file system directories.
/// </summary>
[TestFixture]
public class ReindexGalleryIntegrationTests
{
    private string _testDir = null!;
    private string _galleryRoot = null!;
    private string _dbPath = null!;
    private ServiceProvider _serviceProvider = null!;
    private IMarkiratorService _service = null!;
    private FakeDescriptionVectorStore _vectorStore = null!;
    private Guid _galleryId;

    [SetUp]
    public void Setup()
    {
        // Create a temporary test directory
        _testDir = Path.Combine(Path.GetTempPath(), $"markirator_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);

        // Gallery root
        _galleryRoot = Path.Combine(_testDir, "gallery1");
        Directory.CreateDirectory(_galleryRoot);

        // Test database path
        _dbPath = Path.Combine(_testDir, "test_markirator.db");

        // Create and configure the DI container with the test database
        _vectorStore = new FakeDescriptionVectorStore();

        var services = new ServiceCollection();
        services.AddLogging(x => x.SetMinimumLevel(LogLevel.Warning));
        services.AddSingleton<IFileSystemManager>(new TestFileSystemManager());
        services.AddInference();
        services.AddDataAccessWithDbPath(_dbPath);
        services.AddUseCases();
        services.AddSingleton<IDescriptionVectorStore>(_vectorStore);
        services.AddSingleton<IMarkiratorService, MarkiratorService>();

        _serviceProvider = services.BuildServiceProvider();

        // Initialize the database: create tables using the same code as the application
        _serviceProvider.GetRequiredService<IDbInitializer>().Initialize();

        // Create a test gallery directly in the database
        _galleryId = Guid.NewGuid();
        using (var insertScope = _serviceProvider.CreateScope())
        {
            var insertDb = insertScope.ServiceProvider.GetRequiredService<DataConnection>();
            var gallery = CoreGallery.Build(_galleryId, "TestGallery3", null, _galleryRoot);
            insertDb.Insert(gallery);
        }

        _service = _serviceProvider.GetRequiredService<IMarkiratorService>();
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
    public async Task ReindexGallery_ShouldAddNewFilesToDatabase()
    {
        // Arrange: create files on disk
        var file1 = Path.Combine(_galleryRoot, "image1.jpg");
        var file2 = Path.Combine(_galleryRoot, "image2.jpg");
        await File.WriteAllTextAsync(file1, "dummy");
        await File.WriteAllTextAsync(file2, "dummy");

        var request = new ReindexPath_Request(_galleryId, _galleryRoot, null);

        // Act
        await _service.ReindexPath(request, CancellationToken.None);

        // Assert: verify that the files were added to the database
        var fileInfos = await GetFileInfosForGallery(_galleryId);
        Assert.That(fileInfos.Length, Is.EqualTo(2), "Два файла должны быть добавлены в БД");
        Assert.That(fileInfos.Any(f => f.FilePath == file1), Is.True);
        Assert.That(fileInfos.Any(f => f.FilePath == file2), Is.True);
    }

    [Test]
    public async Task ReindexGallery_ShouldRemoveDeletedFilesFromDatabase()
    {
        // Arrange: create a file and add it to the database manually
        var file1 = Path.Combine(_galleryRoot, "to_keep.jpg");
        var file2 = Path.Combine(_galleryRoot, "to_delete.jpg");
        await File.WriteAllTextAsync(file1, "dummy");
        await File.WriteAllTextAsync(file2, "dummy");

        // First add both files by reindexing
        var request = new ReindexPath_Request(_galleryId, _galleryRoot, null, Strategy: ReindexStrategy.Hard);
        await _service.ReindexPath(request, CancellationToken.None);

        // Verify that both files were added
        var fileInfosBefore = await GetFileInfosForGallery(_galleryId);
        Assert.That(fileInfosBefore.Length, Is.EqualTo(2), "Два файла должны быть добавлены");

        // Delete file2 from disk
        File.Delete(file2);

        // Act: reindex
        await _service.ReindexPath(request, CancellationToken.None);

        // Assert: file2 is removed from the database, while file1 remains
        var fileInfos = await GetFileInfosForGallery(_galleryId);
        Assert.That(fileInfos.Any(f => f.FilePath == file2), Is.False, "Удалённый файл не должен оставаться в БД");

        // Its description must not remain in the vector store either
        Assert.That(_vectorStore.DeletedPaths, Is.EquivalentTo(new[] { file2 }));
    }

    [Test]
    [Platform("Win", Reason = "Регистронезависимость путей — свойство файловой системы Windows")]
    public async Task ReindexGallery_ShouldNotRebuildIndexWhenRootPathCaseDiffers()
    {
        // Arrange: index the gallery and add an attribute to a file in a subdirectory
        var subDir = Path.Combine(_galleryRoot, "subdir");
        Directory.CreateDirectory(subDir);
        var fileInSubDir = Path.Combine(subDir, "sub_image.jpg");
        var fileInRoot = Path.Combine(_galleryRoot, "root_image.jpg");
        await File.WriteAllTextAsync(fileInSubDir, "dummy");
        await File.WriteAllTextAsync(fileInRoot, "dummy");

        await _service.ReindexPath(new ReindexPath_Request(_galleryId, _galleryRoot, null), CancellationToken.None);

        var filesBefore = await GetFileInfosForGallery(_galleryId);
        var directoriesBefore = await GetDirectoriesForGallery(_galleryId);
        var subFileId = filesBefore.Single(f => f.FilePath == fileInSubDir).Id;
        using (var insertScope = _serviceProvider.CreateScope())
        {
            var db = insertScope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Insert(CoreFileAttribute.Build(Guid.NewGuid(), subFileId, "tag", "nature"));
        }

        // Act: use the same root with different casing; on Windows, this is the same folder
        var upperCasedRoot = _galleryRoot.ToUpperInvariant();
        await _service.ReindexPath(new ReindexPath_Request(_galleryId, upperCasedRoot, null), CancellationToken.None);

        // Assert: the index is not rebuilt: file and directory IDs remain the same,
        // attributes are preserved, and nothing is removed from the vector store
        var filesAfter = await GetFileInfosForGallery(_galleryId);
        var directoriesAfter = await GetDirectoriesForGallery(_galleryId);

        Assert.That(filesAfter.Select(f => f.Id), Is.EquivalentTo(filesBefore.Select(f => f.Id)),
            "Смена регистра корня не должна пересоздавать файлы в индексе");
        Assert.That(directoriesAfter.Select(d => d.Id), Is.EquivalentTo(directoriesBefore.Select(d => d.Id)),
            "Смена регистра корня не должна пересоздавать директории в индексе");

        var attributes = await GetAllFileAttributes();
        Assert.That(attributes.Any(a => a.FileInfoId == subFileId), Is.True,
            "Атрибуты не должны теряться из-за регистра пути");
        Assert.That(_vectorStore.DeletedPaths, Is.Empty,
            "Описания не должны удаляться из векторного хранилища");
    }

    [Test]
    public async Task ReindexGallery_ShouldRemoveDeletedDirectoriesFromDatabase()
    {
        // Arrange: create a subdirectory with files
        var subDir = Path.Combine(_galleryRoot, "subdir");
        Directory.CreateDirectory(subDir);
        var fileInSubDir = Path.Combine(subDir, "sub_image.jpg");
        await File.WriteAllTextAsync(fileInSubDir, "dummy");

        var fileInRoot = Path.Combine(_galleryRoot, "root_image.jpg");
        await File.WriteAllTextAsync(fileInRoot, "dummy");

        // Index
        var request = new ReindexPath_Request(_galleryId, _galleryRoot, null, Strategy: ReindexStrategy.Hard);
        await _service.ReindexPath(request, CancellationToken.None);

        // Verify that both directories were created
        var directoriesBefore = await GetDirectoriesForGallery(_galleryId);
        Assert.That(directoriesBefore.Length, Is.EqualTo(2), "Две директории должны быть созданы");

        // Delete the subdirectory
        Directory.Delete(subDir, true);

        // Act: reindex
        await _service.ReindexPath(request, CancellationToken.None);

        // Assert: subdir is no longer in the database
        var directoriesAfter = await GetDirectoriesForGallery(_galleryId);
        Assert.That(directoriesAfter.Any(d => d.Path == subDir), Is.False, "Удалённая директория не должна оставаться в БД");
    }

    [Test]
    public async Task ReindexGallery_ShouldRemoveAttributesOfDeletedFiles()
    {
        // Arrange: two indexed files, each with an attribute
        var fileToKeep = Path.Combine(_galleryRoot, "to_keep.jpg");
        var fileToDelete = Path.Combine(_galleryRoot, "to_delete.jpg");
        await File.WriteAllTextAsync(fileToKeep, "dummy");
        await File.WriteAllTextAsync(fileToDelete, "dummy");

        var request = new ReindexPath_Request(_galleryId, _galleryRoot, null, Strategy: ReindexStrategy.Hard);
        await _service.ReindexPath(request, CancellationToken.None);

        var fileInfos = await GetFileInfosForGallery(_galleryId);
        var keptId = fileInfos.Single(f => f.FilePath == fileToKeep).Id;
        var deletedId = fileInfos.Single(f => f.FilePath == fileToDelete).Id;

        using (var insertScope = _serviceProvider.CreateScope())
        {
            var db = insertScope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Insert(CoreFileAttribute.Build(Guid.NewGuid(), keptId, "tag", "nature"));
            db.Insert(CoreFileAttribute.Build(Guid.NewGuid(), deletedId, "tag", "landscape"));
        }

        // Act: a file is missing from disk; reindex
        File.Delete(fileToDelete);
        await _service.ReindexPath(request, CancellationToken.None);

        // Assert: the deleted file's attribute is removed with it; the remaining file's attribute is preserved
        var attributes = await GetAllFileAttributes();
        Assert.That(attributes.Any(a => a.FileInfoId == deletedId), Is.False,
            "Атрибуты удалённого файла не должны оставаться в БД");
        Assert.That(attributes.Any(a => a.FileInfoId == keptId), Is.True,
            "Атрибуты оставшегося файла трогать нельзя");
    }

    [Test]
    public async Task ReindexGallery_ShouldRemoveFilesAndAttributesOfDeletedDirectories()
    {
        // Arrange: a file in a subdirectory with an attribute
        var subDir = Path.Combine(_galleryRoot, "subdir");
        Directory.CreateDirectory(subDir);
        var fileInSubDir = Path.Combine(subDir, "sub_image.jpg");
        await File.WriteAllTextAsync(fileInSubDir, "dummy");

        var request = new ReindexPath_Request(_galleryId, _galleryRoot, null, Strategy: ReindexStrategy.Hard);
        await _service.ReindexPath(request, CancellationToken.None);

        var subFileId = (await GetFileInfosForGallery(_galleryId)).Single(f => f.FilePath == fileInSubDir).Id;
        using (var insertScope = _serviceProvider.CreateScope())
        {
            var db = insertScope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Insert(CoreFileAttribute.Build(Guid.NewGuid(), subFileId, "tag", "nature"));
        }

        // Act
        Directory.Delete(subDir, true);
        await _service.ReindexPath(request, CancellationToken.None);

        // Assert: the file and its attributes are removed along with the directory
        var directories = await GetDirectoriesForGallery(_galleryId);
        Assert.That(directories.Any(d => d.Path == subDir), Is.False);

        var files = await GetAllFileInfos();
        Assert.That(files.Any(f => f.Id == subFileId), Is.False, "Файл удалённой директории не должен оставаться в БД");

        var attributes = await GetAllFileAttributes();
        Assert.That(attributes.Any(a => a.FileInfoId == subFileId), Is.False,
            "Атрибуты файла из удалённой директории не должны оставаться в БД");
    }

    [Test]
    public async Task ReindexGallery_ShouldRespectGalleryRegex()
    {
        // Arrange: create files with different extensions
        var jpgFile = Path.Combine(_galleryRoot, "photo.jpg");
        var pngFile = Path.Combine(_galleryRoot, "icon.png");
        await File.WriteAllTextAsync(jpgFile, "dummy");
        await File.WriteAllTextAsync(pngFile, "dummy");

        // Update the gallery with a regex that accepts only .jpg
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        var gallery = db.GetTable<CoreGallery>().First(g => g.Id == _galleryId);
        gallery.Regex = @"\.jpg$";
        db.Update(gallery);

        var request = new ReindexPath_Request(_galleryId, _galleryRoot, @"\.jpg$");

        // Act
        await _service.ReindexPath(request, CancellationToken.None);

        // Assert: only the jpg file is in the database
        var fileInfos = await GetFileInfosForGallery(_galleryId);
        Assert.That(fileInfos.Length, Is.EqualTo(1), "Только один .jpg файл должен быть добавлен");
        Assert.That(fileInfos[0].FilePath, Is.EqualTo(jpgFile));
    }

    [Test]
    public async Task ReindexGallery_ShouldHandleEmptyDirectory()
    {
        // Arrange: an empty gallery directory (no files)
        var request = new ReindexPath_Request(_galleryId, _galleryRoot, null);

        // Act
        await _service.ReindexPath(request, CancellationToken.None);

        // Assert: there are no files in the database
        var fileInfos = await GetFileInfosForGallery(_galleryId);
        Assert.That(fileInfos.Length, Is.EqualTo(0));
    }

    [Test]
    public async Task ReindexGallery_ShouldHandleNestedDirectories()
    {
        // Arrange: create a nested structure
        var subDir1 = Path.Combine(_galleryRoot, "level1");
        var subDir2 = Path.Combine(subDir1, "level2");
        Directory.CreateDirectory(subDir2);

        var fileRoot = Path.Combine(_galleryRoot, "root.jpg");
        var fileL1 = Path.Combine(subDir1, "level1.jpg");
        var fileL2 = Path.Combine(subDir2, "level2.jpg");
        await File.WriteAllTextAsync(fileRoot, "dummy");
        await File.WriteAllTextAsync(fileL1, "dummy");
        await File.WriteAllTextAsync(fileL2, "dummy");

        var request = new ReindexPath_Request(_galleryId, _galleryRoot, null);

        // Act
        await _service.ReindexPath(request, CancellationToken.None);

        // Assert: all 3 files are in the database
        var fileInfos = await GetFileInfosForGallery(_galleryId);
        Assert.That(fileInfos.Length, Is.EqualTo(3));

        // Verify that 3 directories were created
        var directories = await GetDirectoriesForGallery(_galleryId);
        Assert.That(directories.Length, Is.EqualTo(3));
    }

    [TestCase(ReindexStrategy.Soft)]
    [TestCase(ReindexStrategy.Hard)]
    public async Task ReindexGallery_FilesOnlyInDeepDirectory_CreatesCompleteDirectoryHierarchy(ReindexStrategy strategy)
    {
        // Arrange
        var phone = Path.Combine(_galleryRoot, "phone");
        var album = Path.Combine(phone, "2026", "December");
        Directory.CreateDirectory(album);
        var photo = Path.Combine(album, "photo.jpg");
        await File.WriteAllTextAsync(photo, "dummy");
        var request = new ReindexPath_Request(_galleryId, _galleryRoot, null, Strategy: strategy);

        // Act
        await _service.ReindexPath(request, CancellationToken.None);
        await _service.ReindexPath(request, CancellationToken.None);

        // Assert
        var directories = await GetDirectoriesForGallery(_galleryId);
        Assert.That(directories.Select(d => d.Path),
            Is.EquivalentTo(new[] { _galleryRoot, phone, Path.GetDirectoryName(album)!, album }));
        var files = await GetFileInfosForGallery(_galleryId);
        Assert.That(files.Select(f => f.FilePath), Is.EquivalentTo(new[] { photo }));
        Assert.That(files.Single().DirectoryId, Is.EqualTo(directories.Single(d => d.Path == album).Id));
        var rootFiles = await _service.GetRootFileInfosForGallery(
            new GetFileInfosForDirectory_Params(_galleryId, null, _galleryRoot));
        Assert.That(rootFiles, Is.Empty, "Файлы потомков не должны попадать в список файлов корня");
    }

    [TestCase(ReindexStrategy.Soft)]
    [TestCase(ReindexStrategy.Hard)]
    public async Task ReindexWithMissingSetFile_PreservesOrCleansMembershipAccordingToStrategy(ReindexStrategy strategy)
    {
        // Arrange
        var path = Path.Combine(_galleryRoot, "set-image.jpg");
        await File.WriteAllTextAsync(path, "dummy");
        await _service.ReindexPath(new ReindexPath_Request(_galleryId, _galleryRoot, null));
        var file = (await GetFileInfosForGallery(_galleryId)).Single();
        var set = await _service.CreateSet(new CreateSet_Params(_galleryId, null, "Photos"));
        await _service.AddFilesToSet(new AddFilesToSet_Params(_galleryId, set.Id, [file.Id]));
        File.Delete(path);

        // Act
        await _service.ReindexPath(new ReindexPath_Request(_galleryId, _galleryRoot, null, Strategy: strategy));

        // Assert
        var expectedCount = strategy == ReindexStrategy.Hard ? 0 : 1;
        Assert.That(await _service.GetSetFiles(new GetSetFiles_Params(_galleryId, set.Id)), Has.Length.EqualTo(expectedCount));
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        Assert.That(db.GetTable<Core.GalleryManagement.Model.ImageSetFile>().Count(), Is.EqualTo(expectedCount));
    }

    [TestCase(ReindexStrategy.Soft)]
    [TestCase(ReindexStrategy.Hard)]
    public async Task ReindexGallery_LegacyIndexWithoutAncestors_RepairsHierarchyWithoutReplacingFiles(ReindexStrategy strategy)
    {
        // Arrange
        var phone = Path.Combine(_galleryRoot, "phone");
        var album = Path.Combine(phone, "album");
        Directory.CreateDirectory(album);
        var photo = Path.Combine(album, "photo.jpg");
        await File.WriteAllTextAsync(photo, "dummy");
        var directory = CoreDirectoryInfo.BuildNew(_galleryId, album);
        var file = CoreFileInfo.Build(null, directory.Id, photo);
        var attribute = CoreFileAttribute.Build(Guid.NewGuid(), file.Id, "tag", "nature");
        using (var scope = _serviceProvider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Insert(directory);
            db.Insert(file);
            db.Insert(attribute);
        }

        // Act
        await _service.ReindexPath(new ReindexPath_Request(_galleryId, _galleryRoot, null, Strategy: strategy));

        // Assert
        var directories = await GetDirectoriesForGallery(_galleryId);
        Assert.That(directories.Select(d => d.Path), Is.EquivalentTo(new[] { _galleryRoot, phone, album }));
        Assert.That(directories.Single(d => d.Path == album).Id, Is.EqualTo(directory.Id));
        Assert.That((await GetFileInfosForGallery(_galleryId)).Select(f => f.Id), Is.EquivalentTo(new[] { file.Id }));
        Assert.That((await GetAllFileAttributes()).Select(a => a.Id), Is.EquivalentTo(new[] { attribute.Id }));
        Assert.That(_vectorStore.DeletedPaths, Is.Empty);
    }

    [Test]
    public async Task ReindexGallery_ParentLosesDirectFiles_KeepsHierarchyForDescendants()
    {
        // Arrange
        var phone = Path.Combine(_galleryRoot, "phone");
        var album = Path.Combine(phone, "album");
        Directory.CreateDirectory(album);
        var parentPhoto = Path.Combine(phone, "parent.jpg");
        var childPhoto = Path.Combine(album, "child.jpg");
        await File.WriteAllTextAsync(parentPhoto, "dummy");
        await File.WriteAllTextAsync(childPhoto, "dummy");
        var request = new ReindexPath_Request(_galleryId, _galleryRoot, null, Strategy: ReindexStrategy.Hard);
        await _service.ReindexPath(request);
        var parentId = (await GetDirectoriesForGallery(_galleryId)).Single(d => d.Path == phone).Id;
        File.Delete(parentPhoto);

        // Act
        await _service.ReindexPath(request);

        // Assert
        var directories = await GetDirectoriesForGallery(_galleryId);
        Assert.That(directories.Select(d => d.Path), Is.EquivalentTo(new[] { _galleryRoot, phone, album }));
        Assert.That(directories.Single(d => d.Path == phone).Id, Is.EqualTo(parentId));
        Assert.That((await GetFileInfosForGallery(_galleryId)).Select(f => f.FilePath),
            Is.EquivalentTo(new[] { childPhoto }));
        Assert.That(_vectorStore.DeletedPaths, Is.EquivalentTo(new[] { parentPhoto }));
    }

    [Test]
    public async Task ReindexGallery_ShouldNotDuplicateExistingFiles()
    {
        // Arrange: add a file
        var file1 = Path.Combine(_galleryRoot, "unique.jpg");
        await File.WriteAllTextAsync(file1, "dummy");

        var request = new ReindexPath_Request(_galleryId, _galleryRoot, null);

        // Act: run reindexing
        await _service.ReindexPath(request, CancellationToken.None);

        // Assert: the file is added exactly once (no duplicates)
        var fileInfos = await GetFileInfosForGallery(_galleryId);
        Assert.That(fileInfos.Count(f => f.FilePath == file1), Is.EqualTo(1), "Файл должен быть добавлен ровно один раз");
    }

    [Test]
    public async Task ReindexGallery_ShouldNotDuplicateRootFilesWhenRootPathHasTrailingSeparator()
    {
        // Arrange: the folder picker returns a path with a trailing slash
        var fileInRoot = Path.Combine(_galleryRoot, "root_image.jpg");
        await File.WriteAllTextAsync(fileInRoot, "dummy");
        var rootWithSeparator = _galleryRoot + Path.DirectorySeparatorChar;
        var request = new ReindexPath_Request(_galleryId, rootWithSeparator, null);

        // Act: reindex several times
        await _service.ReindexPath(request, CancellationToken.None);
        await _service.ReindexPath(request, CancellationToken.None);
        await _service.ReindexPath(request, CancellationToken.None);

        // Assert
        var fileInfos = await GetFileInfosForGallery(_galleryId);
        Assert.That(fileInfos.Count(f => f.FilePath == fileInRoot), Is.EqualTo(1),
            "Файл корня галереи должен быть в индексе ровно один раз");

        var files = await _service.GetRootFileInfosForGallery(
            new GetFileInfosForDirectory_Params(_galleryId, null, rootWithSeparator));
        Assert.That(files.Select(f => f.FilePath), Is.EquivalentTo(new[] { fileInRoot }),
            "Файлы корня должны находиться по пути корня со слэшем на конце");
    }

    [Test]
    public async Task ReindexGallery_ShouldRemoveDuplicateFileRecordsKeepingAttributes()
    {
        // Arrange: an indexed file and a duplicate left by the old reindexing implementation
        var fileInRoot = Path.Combine(_galleryRoot, "root_image.jpg");
        await File.WriteAllTextAsync(fileInRoot, "dummy");

        var request = new ReindexPath_Request(_galleryId, _galleryRoot, null, Strategy: ReindexStrategy.Hard);
        await _service.ReindexPath(request, CancellationToken.None);

        var original = (await GetFileInfosForGallery(_galleryId)).Single();
        var duplicate = CoreFileInfo.Build(null, original.DirectoryId, fileInRoot);
        using (var insertScope = _serviceProvider.CreateScope())
        {
            var db = insertScope.ServiceProvider.GetRequiredService<DataConnection>();
            db.Insert(duplicate);
            db.Insert(CoreFileAttribute.Build(Guid.NewGuid(), duplicate.Id, "tag", "nature"));
        }

        // Act
        await _service.ReindexPath(request, CancellationToken.None);

        // Assert: one record remains, the one with annotations; the Qdrant description is unchanged
        var files = await GetAllFileInfos();
        Assert.That(files.Select(f => f.Id), Is.EquivalentTo(new[] { duplicate.Id }));

        var attributes = await GetAllFileAttributes();
        Assert.That(attributes.Any(a => a.FileInfoId == duplicate.Id), Is.True);
        Assert.That(_vectorStore.DeletedPaths, Is.Empty);
    }

    [Test]
    public async Task ReindexGallery_ShouldReportProgress()
    {
        // Arrange
        for (int i = 0; i < 5; i++)
            await File.WriteAllTextAsync(Path.Combine(_galleryRoot, $"image{i}.jpg"), "dummy");

        var reports = new List<ReindexProgress>();
        var request = new ReindexPath_Request(
            _galleryId,
            _galleryRoot,
            null,
            new CallbackProgress<ReindexProgress>(reports.Add));

        // Act
        await _service.ReindexPath(request, CancellationToken.None);

        // Assert
        Assert.That(reports.Any(r => r.Stage == ReindexStage.Scanning), Is.True, "Должна быть стадия обхода ФС");
        Assert.That(reports.Any(r => r.Stage == ReindexStage.Cleanup), Is.True, "Должна быть стадия очистки");

        var lastIndexing = reports.Last(r => r.Stage == ReindexStage.Indexing);
        Assert.That(lastIndexing.Total, Is.EqualTo(5));
        Assert.That(lastIndexing.Processed, Is.EqualTo(5));
        Assert.That(lastIndexing.Percent, Is.EqualTo(100f));
    }

    [Test]
    public async Task ReindexGallery_ShouldStopWhenCancelled()
    {
        // Arrange: the file count exceeds the progress reporting interval
        const int fileCount = 200;
        for (int i = 0; i < fileCount; i++)
            await File.WriteAllTextAsync(Path.Combine(_galleryRoot, $"image{i}.jpg"), "dummy");

        using var cts = new CancellationTokenSource();
        var request = new ReindexPath_Request(
            _galleryId,
            _galleryRoot,
            null,
            new CallbackProgress<ReindexProgress>(report =>
            {
                if (report.Stage == ReindexStage.Indexing && report.Processed > 0)
                    cts.Cancel();
            }));

        // Act / Assert
        Assert.CatchAsync<OperationCanceledException>(async () => await _service.ReindexPath(request, cts.Token));

        var fileInfos = await GetFileInfosForGallery(_galleryId);
        Assert.That(fileInfos.Length, Is.LessThan(fileCount), "Индексация должна прерваться, не дойдя до конца");
    }

    // --- Helpers ---

    private async Task<CoreFileInfo[]> GetFileInfosForGallery(Guid galleryId)
    {
        using var scope = _serviceProvider.CreateScope();
        var directoriesRepo = scope.ServiceProvider.GetRequiredService<IDirectoriesRepository>();
        var filesRepo = scope.ServiceProvider.GetRequiredService<IFilesRepository>();

        var directories = await directoriesRepo.GetAllByGalleryId(galleryId);
        if (directories.Length == 0)
            return [];

        var dirIds = directories.Select(d => d.Id).ToArray();
        return await filesRepo.GetAllByDirectoryIds(dirIds);
    }

    private async Task<CoreDirectoryInfo[]> GetDirectoriesForGallery(Guid galleryId)
    {
        using var scope = _serviceProvider.CreateScope();
        var directoriesRepo = scope.ServiceProvider.GetRequiredService<IDirectoriesRepository>();
        return await directoriesRepo.GetAllByGalleryId(galleryId);
    }

    /// <summary>
    /// Read entire tables rather than querying through the gallery: orphaned records are dangerous
    /// precisely because they are no longer reachable through gallery relationships
    /// </summary>
    private Task<CoreFileInfo[]> GetAllFileInfos()
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        return Task.FromResult(db.GetTable<CoreFileInfo>().ToArray());
    }

    private Task<CoreFileAttribute[]> GetAllFileAttributes()
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataConnection>();
        return Task.FromResult(db.GetTable<CoreFileAttribute>().ToArray());
    }
}

/// <summary>
/// Synchronous IProgress: handles reports directly on the calling thread,
/// unlike System.Progress with its deferred delivery.
/// </summary>
internal sealed class CallbackProgress<T>(Action<T> onReport) : IProgress<T>
{
    public void Report(T value) => onReport(value);
}

/// <summary>
/// Test implementation of IFileSystemManager (a copy of the internal implementation for use in tests).
/// </summary>
internal sealed class TestFileSystemManager : IFileSystemManager
{
    public IReadOnlySet<string> Find(string rootDir, string pattern = "*", string? regex = null)
    {
        var files = Directory.GetFiles(rootDir, pattern, SearchOption.AllDirectories);

        if (!string.IsNullOrEmpty(regex))
        {
            var reg = new System.Text.RegularExpressions.Regex(regex);
            files = [.. files.Where(path => reg.IsMatch(Path.GetFileName(path)))];
        }

        return files.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public string GetCurrentDirectory() => Directory.GetCurrentDirectory();

    public IReadOnlySet<string> GetNotExisted(IEnumerable<string> pathList)
    {
        return pathList
            .Where(p => !File.Exists(p) && !Directory.Exists(p))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
