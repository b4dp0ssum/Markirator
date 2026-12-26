using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.MainWindow;
using Markirator.Core;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Files.CopyFiles;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using CoreFile = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests;

[TestFixture]
public class CopyFilesViewModelTests
{
    [Test]
    public void SelectionChanges_UpdateCommandAvailabilityAndRaiseNotifications()
    {
        // Arrange
        var (vm, _) = Create();
        var file = new FileInfoViewModel(new CoreFile { Id = Guid.NewGuid(), FilePath = @"C:\photos\image.jpg" });
        var notifications = 0;
        vm.CopySelectedFilesCommand.CanExecuteChanged += (_, _) => notifications++;
        var withoutSelection = vm.CopySelectedFilesCommand.CanExecute(null);

        // Act
        vm.UpdateSelectedFiles([file]);
        var withSelection = vm.CopySelectedFilesCommand.CanExecute(null);
        vm.UpdateSelectedFiles([]);

        // Assert
        Assert.That(withoutSelection, Is.False);
        Assert.That(withSelection, Is.True);
        Assert.That(vm.CopySelectedFilesCommand.CanExecute(null), Is.False);
        Assert.That(notifications, Is.EqualTo(2));
    }

    [Test]
    public void BusyOperation_DisablesCopyCommandUntilFinished()
    {
        // Arrange
        var (vm, _) = Create();
        vm.UpdateSelectedFiles([new FileInfoViewModel(new CoreFile { FilePath = @"C:\photos\image.jpg" })]);
        var notifications = 0;
        vm.CopySelectedFilesCommand.CanExecuteChanged += (_, _) => notifications++;

        // Act
        vm.IsIndexing = true;
        var whileBusy = vm.CopySelectedFilesCommand.CanExecute(null);
        vm.IsIndexing = false;

        // Assert
        Assert.That(whileBusy, Is.False);
        Assert.That(vm.CopySelectedFilesCommand.CanExecute(null), Is.True);
        Assert.That(notifications, Is.EqualTo(2));
    }

    [Test]
    public void UnindexedSearchResults_AllowCopyingMultipleFiles()
    {
        // Arrange
        var (vm, _) = Create();
        var files = new[]
        {
            new FileInfoViewModel(new CoreFile { FilePath = @"C:\photos\first.jpg" }),
            new FileInfoViewModel(new CoreFile { FilePath = @"D:\other\second.jpg" })
        };

        // Act
        vm.UpdateSelectedFiles(files);

        // Assert
        Assert.That(files.All(x => !x.IsIndexed), Is.True);
        Assert.That(vm.CopySelectedFilesCommand.CanExecute(null), Is.True);
    }

    [Test]
    public async Task NoWindow_DoesNotStartCopying()
    {
        // Arrange
        var (vm, service) = Create();
        vm.UpdateSelectedFiles([new FileInfoViewModel(new CoreFile { FilePath = @"C:\photos\image.jpg" })]);

        // Act
        await vm.CopySelectedFilesCommand.ExecuteAsync(null);

        // Assert
        await service.DidNotReceive().CopyFiles(Arg.Any<CopyFiles_Params>(), Arg.Any<CancellationToken>());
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
