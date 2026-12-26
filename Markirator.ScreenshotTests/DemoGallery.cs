using Markirator.App.ViewModels.MainWindow;
using Markirator.Core;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Directories.GetDirectoriesForGallery;
using Markirator.Core.UseCases.FileAttributes.GetAttributeCountsByFileIds;
using Markirator.Core.UseCases.FileAttributes.GetFileAttributes;
using Markirator.Core.UseCases.Files.GetFileCountsByDirectoryIds;
using Markirator.Core.UseCases.Files.GetFileInfosForDirectory;
using Markirator.Core.UseCases.Files.GetTaggedFileCountsByDirectoryIds;
using Markirator.Core.UseCases.Sets.GetSets;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using DirectoryInfo = Markirator.Core.GalleryManagement.Model.DirectoryInfo;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.ScreenshotTests;

internal sealed class DemoGallery : IDisposable
{
    private readonly string _directory = Path.Combine(
        AppContext.BaseDirectory, "screenshot-data", Guid.NewGuid().ToString("N"));
    private readonly ConfigurationRoot _configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();

    public MainWindowViewModel ViewModel { get; }

    public DemoGallery()
    {
        Directory.CreateDirectory(_directory);
        DemoPreview.Save(Path.Combine(_directory, "alpine-lake.png"));

        var gallery = new Gallery
        {
            Id = Guid.NewGuid(),
            Name = "Photo Library",
            RootPath = _directory
        };
        var directoryData = new (string RelativePath, int FileCount, int TaggedFileCount)[]
        {
            ("", 18, 12),
            ("Landscapes", 0, 0),
            (Path.Combine("Landscapes", "Mountains"), 0, 0),
            (Path.Combine("Landscapes", "Mountains", "Alps"), 18, 18),
            (Path.Combine("Landscapes", "Lakes"), 18, 12),
            ("Portraits", 18, 18),
            ("Travel", 18, 12),
            ("Wildlife", 18, 18)
        };
        var directories = directoryData
            .Select(data => new DirectoryInfo
            {
                Id = Guid.NewGuid(),
                GalleryId = gallery.Id,
                Path = Path.Combine(_directory, data.RelativePath)
            })
            .ToArray();
        var fileCounts = directories
            .Zip(directoryData)
            .ToDictionary(pair => pair.First.Id, pair => pair.Second.FileCount);
        var taggedFileCounts = directories
            .Zip(directoryData)
            .ToDictionary(pair => pair.First.Id, pair => pair.Second.TaggedFileCount);

        string[] fileNames =
        [
            "alpine-lake.png", "autumn-forest.jpg", "blue-hour.jpg",
            "coastal-trail.jpg", "desert-dunes.jpg", "evening-light.jpg",
            "forest-stream.jpg", "golden-valley.jpg", "misty-mountains.jpg",
            "ocean-sunset.jpg", "quiet-morning.jpg", "rocky-shore.jpg",
            "snowy-peaks.jpg", "spring-meadow.jpg", "starry-night.jpg",
            "sunrise-hike.jpg", "waterfall.jpg", "winter-lake.jpg"
        ];
        var files = fileNames
            .Select(name => new FileInfo
            {
                Id = Guid.NewGuid(),
                DirectoryId = directories[0].Id,
                FilePath = Path.Combine(_directory, name)
            })
            .ToArray();
        var attributes = new (string Name, string Value)[]
        {
            ("UserRate", "5"),
            ("Tag", "landscape"),
            ("Tag", "mountains"),
            ("Tag", "lake"),
            ("Tag", "sunset"),
            ("YOLO_Tag", "mountain"),
            ("YOLO_Tag", "water"),
            ("LLM_Description", "An alpine lake beneath sunlit mountain peaks.")
        };
        var fileAttributes = attributes
            .Select(attribute => new FileAttribute
            {
                Id = Guid.NewGuid(),
                FileInfoId = files[0].Id,
                Name = attribute.Name,
                Value = attribute.Value,
                Timestamp = new DateTime(2026, 6, 15, 18, 30, 0)
            })
            .ToArray();
        var collection = new ImageSet
        {
            Id = Guid.NewGuid(),
            GalleryId = gallery.Id,
            Name = "Portfolio"
        };
        var landscapes = new ImageSet
        {
            Id = Guid.NewGuid(),
            GalleryId = gallery.Id,
            ParentId = collection.Id,
            Name = "Landscapes"
        };
        var mountains = new ImageSet
        {
            Id = Guid.NewGuid(),
            GalleryId = gallery.Id,
            ParentId = landscapes.Id,
            Name = "Mountains"
        };
        ImageSet[] sets =
        [
            collection,
            landscapes,
            mountains,
            new() { Id = Guid.NewGuid(), GalleryId = gallery.Id, ParentId = mountains.Id, Name = "Alps" },
            new() { Id = Guid.NewGuid(), GalleryId = gallery.Id, ParentId = landscapes.Id, Name = "Lakes" },
            new() { Id = Guid.NewGuid(), GalleryId = gallery.Id, ParentId = collection.Id, Name = "Favorites" },
            new() { Id = Guid.NewGuid(), GalleryId = gallery.Id, Name = "To annotate" },
            new() { Id = Guid.NewGuid(), GalleryId = gallery.Id, Name = "Ready for export" }
        ];

        var service = Substitute.For<IMarkiratorService>();
        service.GetAllGalleries().Returns(Task.FromResult(new[] { gallery }));
        service.GetAllTags().Returns(Task.FromResult(new[] { "landscape", "mountains", "lake", "sunset" }));
        service.GetDirectoriesForGallery(Arg.Any<GetDirectoriesForGallery_Params>())
            .Returns(Task.FromResult(directories));
        service.GetFileCountsByDirectoryIds(Arg.Any<GetFileCountsByDirectoryIds_Params>())
            .Returns(Task.FromResult(fileCounts));
        service.GetTaggedFileCountsByDirectoryIds(Arg.Any<GetTaggedFileCountsByDirectoryIds_Params>())
            .Returns(Task.FromResult(taggedFileCounts));
        service.GetRootFileInfosForGallery(Arg.Any<GetFileInfosForDirectory_Params>())
            .Returns(Task.FromResult(files));
        service.GetAttributeCountsByFileIds(Arg.Any<GetAttributeCountsByFileIds_Params>())
            .Returns(Task.FromResult(files.ToDictionary(file => file.Id, _ => fileAttributes.Length)));
        service.GetFileAttributes(Arg.Any<GetFileAttributes_Params>())
            .Returns(Task.FromResult(fileAttributes));
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(Task.FromResult(sets));

        ViewModel = new MainWindowViewModel(service, _configuration) { IsPreviewVisible = false };
        ViewModel.SelectedGallery = ViewModel.Galleries.Single();
        ViewModel.SelectedFile = ViewModel.Files[0];
    }

    public void Dispose()
    {
        ViewModel.IsPreviewVisible = false;
        _configuration.Dispose();
        Directory.Delete(_directory, recursive: true);
    }
}
