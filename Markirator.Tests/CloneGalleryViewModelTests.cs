using Markirator.App.ViewModels.MainWindow;
using Markirator.Core;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Directories.GetDirectoriesForGallery;
using Markirator.Core.UseCases.Files.GetFileCountsByDirectoryIds;
using Markirator.Core.UseCases.Files.GetTaggedFileCountsByDirectoryIds;
using Markirator.Core.UseCases.Galleries.CreateOrUpdateGallery;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using CoreDirectory = Markirator.Core.GalleryManagement.Model.DirectoryInfo;

namespace Markirator.Tests;

[TestFixture]
public class CloneGalleryViewModelTests
{
    [Test]
    public async Task CloneGallery_AddsCopySuffixAndPreservesSourceSettings()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var source = Gallery.Build(
            id: null,
            name: "Photos",
            regex: @"\.jpg$",
            rootPath: @"C:\photos");
        var (vm, service) = Create(configuration, source);
        var sourceNode = vm.Galleries.Single();

        // Act
        await vm.CloneGalleryCommand.ExecuteAsync(sourceNode);

        // Assert
        await service.Received(1).CreateOrUpdateGallery(
            Arg.Is<CreateOrUpdateGallery_Params>(request =>
                request.Id == null
                && request.Name == "Photos (copy)"
                && request.RootPath == source.RootPath
                && request.Regex == source.Regex),
            Arg.Any<CancellationToken>());
        Assert.That(vm.Galleries, Has.Count.EqualTo(2));
        Assert.That(vm.Galleries[1].Name, Is.EqualTo("Photos (copy)"));
        Assert.That(vm.Galleries[1].Id, Is.Not.EqualTo(source.Id));
        Assert.That(sourceNode.Name, Is.EqualTo("Photos"));
    }

    [Test]
    public async Task RepeatedCloning_UsesSequentialCopyNumbers()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var source = Gallery.Build(id: null, name: "Photos", regex: null, rootPath: @"C:\photos");
        var (vm, _) = Create(configuration, source);
        var sourceNode = vm.Galleries.Single();

        // Act
        for (var i = 0; i < 3; i++)
        {
            await vm.CloneGalleryCommand.ExecuteAsync(sourceNode);
        }

        // Assert
        Assert.That(
            vm.Galleries.Select(gallery => gallery.Name),
            Is.EqualTo(new[] { "Photos", "Photos (copy)", "Photos (copy 2)", "Photos (copy 3)" }));
        Assert.That(vm.Galleries.Select(gallery => gallery.Id).Distinct().Count(), Is.EqualTo(4));
    }

    [TestCase("Photos (copy)", "Photos (copy 2)", "Photos (copy 3)")]
    [TestCase("PHOTOS (COPY)", "photos (COPY 2)", "Photos (copy 3)")]
    [TestCase("Photos (copy)", "Photos (copy 3)", "Photos (copy 2)")]
    [TestCase("Unrelated", "Photos (copy 2)", "Photos (copy)")]
    public async Task ExistingNames_SelectsFirstAvailableNameIgnoringCase(
        string firstExistingName,
        string secondExistingName,
        string expectedName)
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var source = Gallery.Build(id: null, name: "Photos", regex: null, rootPath: @"C:\photos");
        var firstExisting = Gallery.Build(
            id: null,
            name: firstExistingName,
            regex: null,
            rootPath: @"D:\other");
        var secondExisting = Gallery.Build(
            id: null,
            name: secondExistingName,
            regex: null,
            rootPath: @"E:\another");
        var (vm, service) = Create(configuration, source, firstExisting, secondExisting);

        // Act
        await vm.CloneGalleryCommand.ExecuteAsync(vm.Galleries[0]);

        // Assert
        Assert.That(vm.Galleries.Last().Name, Is.EqualTo(expectedName));
        await service.Received(1).CreateOrUpdateGallery(
            Arg.Is<CreateOrUpdateGallery_Params>(request => request.Name == expectedName),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task UnnamedGallery_UsesDisplayedFolderNameForCopy()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var source = Gallery.Build(id: null, name: null, regex: null, rootPath: @"C:\photos");
        var (vm, _) = Create(configuration, source);

        // Act
        await vm.CloneGalleryCommand.ExecuteAsync(vm.Galleries.Single());

        // Assert
        Assert.That(vm.Galleries.Last().Name, Is.EqualTo("photos (copy)"));
    }

    private static (MainWindowViewModel Vm, IMarkiratorService Service) Create(
        IConfigurationRoot configuration,
        params Gallery[] galleries)
    {
        var service = Substitute.For<IMarkiratorService>();
        service.GetAllGalleries().Returns(galleries);
        service.GetAllTags().Returns(Array.Empty<string>());
        service.GetDirectoriesForGallery(
                Arg.Any<GetDirectoriesForGallery_Params>(),
                Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CoreDirectory>());
        service.GetFileCountsByDirectoryIds(
                Arg.Any<GetFileCountsByDirectoryIds_Params>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => new Dictionary<Guid, int>());
        service.GetTaggedFileCountsByDirectoryIds(
                Arg.Any<GetTaggedFileCountsByDirectoryIds_Params>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => new Dictionary<Guid, int>());
        service.CreateOrUpdateGallery(
                Arg.Any<CreateOrUpdateGallery_Params>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var request = call.Arg<CreateOrUpdateGallery_Params>();
                return Gallery.Build(request.Id, request.Name, request.Regex, request.RootPath);
            });

        return (new MainWindowViewModel(service, configuration), service);
    }
}
