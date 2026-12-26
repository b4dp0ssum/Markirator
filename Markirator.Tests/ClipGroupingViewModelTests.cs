using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.ImageGrouping;
using Markirator.App.ViewModels.MainWindow;
using Markirator.Core;
using Markirator.Core.UseCases.Complex.GroupImagesClip;
using Markirator.Core.UseCases.FileAttributes.GetAttributeCountsByFileIds;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using CoreFile = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests;

[TestFixture]
public class ClipGroupingViewModelTests
{
    [Test]
    public void DialogCreated_HasNoStatusAndIsNotRunning()
    {
        // Arrange
        var service = Substitute.For<IMarkiratorService>();
        var configuration = new ConfigurationBuilder().Build();
        var node = new GalleryNodeViewModel("Images", @"C:\images", true, Guid.NewGuid());

        // Act
        var vm = new ClipGroupingDialogViewModel(service, configuration, node);

        // Assert
        Assert.That(vm.Status, Is.Empty);
        Assert.That(vm.IsRunning, Is.False);
    }

    [Test]
    public void ApplyingGroups_ShowsAllFilesWithGroupLabelsAndHidesScore()
    {
        // Arrange
        var vm = Create();
        var first = new ClipImageGroup("Group 1", [CoreFile.Build(null, Guid.NewGuid(), "one.jpg")]);
        var second = new ClipImageGroup("Group 2", [CoreFile.Build(null, Guid.NewGuid(), "two.jpg")]);

        // Act
        vm.ApplyClipGroups(new([first, second], 2, 0, 0, []));

        // Assert
        Assert.That(vm.HasImageGroups, Is.True);
        Assert.That(vm.Files.Select(file => file.FilePath), Is.EqualTo(new[] { "one.jpg", "two.jpg" }));
        Assert.That(vm.Files.Select(file => file.GroupName), Is.EqualTo(new[] { "Group 1", "Group 2" }));
        Assert.That(vm.IsSearchMode, Is.True);
        Assert.That(vm.IsScoreVisible, Is.False);
    }

    [Test]
    public void ClearingSearch_RemovesTemporaryGroups()
    {
        // Arrange
        var vm = Create();
        vm.ApplyClipGroups(new([new("Group 1", [CoreFile.Build(null, Guid.NewGuid(), "one.jpg")])], 1, 0, 0, []));

        // Act
        vm.ClearSearchCommand.Execute(null);

        // Assert
        Assert.That(vm.HasImageGroups, Is.False);
        Assert.That(vm.ImageGroups, Is.Empty);
        Assert.That(vm.FilesView.SortDescriptions, Is.Empty);
        Assert.That(vm.IsSearchMode, Is.False);
    }

    [Test]
    public void SelectingAnotherDirectory_RemovesTemporaryGroups()
    {
        // Arrange
        var vm = Create();
        vm.ApplyClipGroups(new([new("Group 1", [CoreFile.Build(null, Guid.NewGuid(), "one.jpg")])], 1, 0, 0, []));

        // Act
        vm.SelectedGallery = new GalleryNodeViewModel("Other", @"C:\other", false, Guid.NewGuid());

        // Assert
        Assert.That(vm.HasImageGroups, Is.False);
        Assert.That(vm.ImageGroups, Is.Empty);
        Assert.That(vm.FilesView.SortDescriptions, Is.Empty);
        Assert.That(vm.IsSearchMode, Is.False);
    }

    [Test]
    public async Task StartingGrouping_RunsServiceOutsideCallerSynchronizationContext()
    {
        // Arrange
        var callerContext = new SynchronizationContext();
        SynchronizationContext? serviceContext = callerContext;
        var result = new GroupImagesClip_Result([], 0, 0, 0, []);
        var service = Substitute.For<IMarkiratorService>();
        service.GroupImagesClip(Arg.Any<GroupImagesClip_Params>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                serviceContext = SynchronizationContext.Current;
                return Task.FromResult(result);
            });
        var node = new GalleryNodeViewModel("Images", @"C:\images", true, Guid.NewGuid());
        var vm = new ClipGroupingDialogViewModel(service, new ConfigurationBuilder().Build(), node);
        var previousContext = SynchronizationContext.Current;

        // Act
        Task running;
        try
        {
            SynchronizationContext.SetSynchronizationContext(callerContext);
            running = vm.StartCommand.ExecuteAsync(null);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }
        await running;

        // Assert
        Assert.That(serviceContext, Is.Null, "Synchronous cache processing must not run in the UI context.");
        Assert.That(vm.Result, Is.SameAs(result));
        Assert.That(vm.CanClose, Is.True);
        Assert.That(vm.IsRunning, Is.False);
    }

    [Test]
    public async Task StoppingGrouping_LeavesDialogOpenAndAllowsRestart()
    {
        // Arrange
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = Substitute.For<IMarkiratorService>();
        service.GroupImagesClip(Arg.Any<GroupImagesClip_Params>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                started.SetResult();
                return WaitForStop(call.Arg<CancellationToken>());
            });
        var node = new GalleryNodeViewModel("Images", @"C:\images", true, Guid.NewGuid());
        var vm = new ClipGroupingDialogViewModel(service, new ConfigurationBuilder().Build(), node);
        var closeRequested = false;
        vm.RequestClose += (_, _) => closeRequested = true;

        // Act
        var running = vm.StartCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var couldCloseDuringRun = vm.CanClose;
        var wasRunning = vm.IsRunning;
        var statusDuringRun = vm.Status;
        vm.StopCommand.Execute(null);
        await running;

        // Assert
        Assert.That(couldCloseDuringRun, Is.False);
        Assert.That(wasRunning, Is.True);
        Assert.That(statusDuringRun, Is.Not.Empty);
        Assert.That(vm.IsRunning, Is.False);
        Assert.That(vm.CanClose, Is.True);
        Assert.That(vm.StartCommand.CanExecute(null), Is.True);
        Assert.That(vm.Result, Is.Null);
        Assert.That(closeRequested, Is.False);
        Assert.That(vm.Status, Does.StartWith("Stopped."));
    }

    [Test]
    public async Task LegacySettings_DefaultToAutomaticAndSendMinimumSize()
    {
        // Arrange
        var service = Substitute.For<IMarkiratorService>();
        service.GroupImagesClip(Arg.Any<GroupImagesClip_Params>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new GroupImagesClip_Result([], 0, 0, 0, [])));
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ClipGrouping:GroupCount"] = "24"
        }).Build();
        var vm = new ClipGroupingDialogViewModel(service, configuration,
            new GalleryNodeViewModel("Images", @"C:\images", true, Guid.NewGuid()));

        // Act
        await vm.StartCommand.ExecuteAsync(null);

        // Assert
        Assert.That(vm.Automatic, Is.True);
        Assert.That(vm.IsFixedGroupCountVisible, Is.False);
        await service.Received(1).GroupImagesClip(
            Arg.Is<GroupImagesClip_Params>(p => p.Automatic && p.MinimumGroupSize == 5 && p.GroupCount == 24),
            Arg.Any<CancellationToken>());
    }

    [TestCase(true, 0, 5, true)]
    [TestCase(true, 10, 1, false)]
    [TestCase(false, 0, 5, false)]
    [TestCase(false, 10, 1, true)]
    public void ActiveMode_ValidatesOnlyItsOwnParameters(bool automatic, int count, int minimum, bool canStart)
    {
        // Arrange
        var vm = new ClipGroupingDialogViewModel(Substitute.For<IMarkiratorService>(), new ConfigurationBuilder().Build(),
            new GalleryNodeViewModel("Images", @"C:\images", true, Guid.NewGuid()));

        // Act
        vm.Automatic = automatic;
        vm.GroupCount = count;
        vm.MinimumGroupSize = minimum;

        // Assert
        Assert.That(vm.StartCommand.CanExecute(null), Is.EqualTo(canStart));
        Assert.That(vm.IsFixedGroupCountVisible, Is.EqualTo(!automatic));
    }

    [Test]
    public void UngroupedImages_RemainSelectableWithoutCountingAsCluster()
    {
        // Arrange
        var vm = Create();
        var ungrouped = new ClipImageGroup("Ungrouped", [CoreFile.Build(null, Guid.NewGuid(), "outlier.jpg")])
        {
            IsUngrouped = true
        };
        var result = new GroupImagesClip_Result([ungrouped], 1, 0, 0, []);

        // Act
        vm.ApplyClipGroups(result);

        // Assert
        Assert.That(result.GroupCount, Is.Zero);
        Assert.That(result.UngroupedCount, Is.EqualTo(1));
        Assert.That(vm.Files.Single().GroupName, Is.EqualTo("Ungrouped"));
        Assert.That(vm.Files.Single().FilePath, Is.EqualTo("outlier.jpg"));
        Assert.That(vm.HasImageGroups, Is.True);
    }

    [Test]
    public async Task FixedMode_SendsExplicitGroupCountToService()
    {
        // Arrange
        var service = Substitute.For<IMarkiratorService>();
        service.GroupImagesClip(Arg.Any<GroupImagesClip_Params>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new GroupImagesClip_Result([], 0, 0, 0, [])));
        var vm = new ClipGroupingDialogViewModel(service, new ConfigurationBuilder().Build(),
            new GalleryNodeViewModel("Images", @"C:\images", true, Guid.NewGuid()))
        {
            Automatic = false,
            GroupCount = 7
        };

        // Act
        await vm.StartCommand.ExecuteAsync(null);

        // Assert
        await service.Received(1).GroupImagesClip(
            Arg.Is<GroupImagesClip_Params>(p => !p.Automatic && p.GroupCount == 7),
            Arg.Any<CancellationToken>());
    }

    private static async Task<GroupImagesClip_Result> WaitForStop(CancellationToken token)
    {
        await Task.Delay(Timeout.Infinite, token);
        throw new InvalidOperationException("Expected cancellation.");
    }

    private static MainWindowViewModel Create()
    {
        var service = Substitute.For<IMarkiratorService>();
        service.GetAttributeCountsByFileIds(Arg.Any<GetAttributeCountsByFileIds_Params>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new Dictionary<Guid, int>()));

        return new MainWindowViewModel(service, new ConfigurationBuilder().Build()) { IsPreviewVisible = false };
    }
}
