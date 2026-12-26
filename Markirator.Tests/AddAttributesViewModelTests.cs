using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.MainWindow;
using Markirator.Core;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.FileAttributes.AddFileAttributes;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using CoreFile = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests;

[TestFixture]
public class AddAttributesViewModelTests
{
    [Test]
    public void SelectionChanges_RequireOnlyIndexedFilesAndNotifyForNonEmptySelections()
    {
        // Arrange
        var (vm, _) = Create();
        var indexed = new FileInfoViewModel(new CoreFile { Id = Guid.NewGuid(), FilePath = @"C:\photo.jpg" });
        var unindexed = new FileInfoViewModel(new CoreFile { FilePath = @"C:\other.jpg" });
        var notifications = 0;
        vm.AddSelectedFilesAttributesCommand.CanExecuteChanged += (_, _) => notifications++;
        var empty = vm.AddSelectedFilesAttributesCommand.CanExecute(null);

        // Act
        vm.UpdateSelectedFiles([indexed]);
        var valid = vm.AddSelectedFilesAttributesCommand.CanExecute(null);
        vm.UpdateSelectedFiles([indexed, unindexed]);
        var mixed = vm.AddSelectedFilesAttributesCommand.CanExecute(null);
        vm.UpdateSelectedFiles([unindexed]);
        var notIndexed = vm.AddSelectedFilesAttributesCommand.CanExecute(null);
        vm.UpdateSelectedFiles([]);

        // Assert
        Assert.That(empty, Is.False);
        Assert.That(valid, Is.True);
        Assert.That(mixed, Is.False);
        Assert.That(notIndexed, Is.False);
        Assert.That(vm.AddSelectedFilesAttributesCommand.CanExecute(null), Is.False);
        Assert.That(notifications, Is.EqualTo(4));
    }

    [Test]
    public void BusyOperation_DisablesCommandAndNotifies()
    {
        // Arrange
        var (vm, _) = Create();
        vm.UpdateSelectedFiles([new FileInfoViewModel(new CoreFile { Id = Guid.NewGuid(), FilePath = @"C:\photo.jpg" })]);
        var notifications = 0;
        vm.AddSelectedFilesAttributesCommand.CanExecuteChanged += (_, _) => notifications++;

        // Act
        vm.IsIndexing = true;
        var busy = vm.AddSelectedFilesAttributesCommand.CanExecute(null);
        vm.IsIndexing = false;

        // Assert
        Assert.That(busy, Is.False);
        Assert.That(vm.AddSelectedFilesAttributesCommand.CanExecute(null), Is.True);
        Assert.That(notifications, Is.EqualTo(2));
    }

    [Test]
    public async Task NoWindow_DoesNotSaveAttributes()
    {
        // Arrange
        var (vm, service) = Create();
        vm.UpdateSelectedFiles([new FileInfoViewModel(new CoreFile { Id = Guid.NewGuid(), FilePath = @"C:\photo.jpg" })]);

        // Act
        await vm.AddSelectedFilesAttributesCommand.ExecuteAsync(null);

        // Assert
        await service.DidNotReceive().AddFileAttributes(Arg.Any<AddFileAttributes_Params>(), Arg.Any<CancellationToken>());
        Assert.That(vm.IsIndexing, Is.False);
    }

    private static (MainWindowViewModel Vm, IMarkiratorService Service) Create()
    {
        var service = Substitute.For<IMarkiratorService>();
        service.GetAllGalleries().Returns(Array.Empty<Gallery>());
        service.GetAllTags().Returns(Array.Empty<string>());
        return (new MainWindowViewModel(service, new ConfigurationBuilder().Build()), service);
    }
}
