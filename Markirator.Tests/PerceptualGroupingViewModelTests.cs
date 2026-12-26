using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.ImageGrouping;
using Markirator.App.ViewModels.MainWindow;
using Markirator.Core;
using Markirator.Core.UseCases.Complex.GroupImagesClip;
using Markirator.Core.UseCases.Complex.GroupImagesPerceptualHash;
using Markirator.Core.UseCases.FileAttributes.GetAttributeCountsByFileIds;
using Markirator.Core.UseCases.Tools.ImageGrouping;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using CoreFile = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests;

[TestFixture]
public class PerceptualGroupingViewModelTests
{
    [Test]
    public void DialogCreated_HasNoStatusAndIsNotRunning()
    {
        // Arrange
        var service = Substitute.For<IMarkiratorService>();
        var configuration = new ConfigurationBuilder().Build();
        var node = new GalleryNodeViewModel("Images", @"C:\images", true, Guid.NewGuid());

        // Act
        var vm = new PerceptualGroupingDialogViewModel(service, configuration, node);

        // Assert
        Assert.That(vm.Status, Is.Empty);
        Assert.That(vm.IsRunning, Is.False);
    }

    [Test]
    public void ApplyingCopyGroups_ShowsAllFilesWithGroupDetailsWithoutSearchScores()
    {
        // Arrange
        var vm = CreateMain();
        var group = new ImageGroup("Copies 1", [CoreFile.Build(null, Guid.NewGuid(), "copy.jpg")])
        {
            Description = "Maximum pairwise distance: 2/64."
        };
        var noMatch = new ImageGroup("No match", [CoreFile.Build(null, Guid.NewGuid(), "other.jpg")]) { IsUngrouped = true };

        // Act
        vm.ApplyPerceptualHashGroups(new([group, noMatch], 2, 0, 0, []));

        // Assert
        Assert.That(vm.Files.Select(file => file.FilePath), Is.EqualTo(new[] { "copy.jpg", "other.jpg" }));
        Assert.That(vm.Files.Select(file => file.GroupName), Is.EqualTo(new[] { "Copies 1", "No match" }));
        Assert.That(vm.Files[0].GroupDetails, Does.Contain("Maximum pairwise distance: 2/64."));
        Assert.That(vm.Files[0].GroupDetails, Does.Contain("1 image(s)"));
        Assert.That(vm.IsScoreVisible, Is.False);
        Assert.That(vm.HasImageGroups, Is.True);
    }

    [Test]
    public void SwitchingBetweenGroupingMethods_ReplacesGroupsAndTheirDescriptions()
    {
        // Arrange
        var vm = CreateMain();
        vm.ApplyPerceptualHashGroups(new(
            [new("Copies 1", [CoreFile.Build(null, Guid.NewGuid(), "copy.jpg")]) { Description = "pHash candidate" }],
            1, 0, 0, []));
        var clip = new ClipImageGroup("Group 1", [CoreFile.Build(null, Guid.NewGuid(), "clip.jpg")]);

        // Act
        vm.ApplyClipGroups(new([clip], 1, 0, 0, []));

        // Assert
        Assert.That(vm.ImageGroups, Has.Length.EqualTo(1));
        Assert.That(vm.Files.Single().GroupName, Is.EqualTo("Group 1"));
        Assert.That(vm.Files.Single().GroupDetails, Does.Not.Contain("pHash candidate"));
        Assert.That(vm.Files.Single().FilePath, Is.EqualTo("clip.jpg"));
    }

    [Test]
    public void ClearingSearch_RemovesCopyGroupsAndExplanation()
    {
        // Arrange
        var vm = CreateMain();
        vm.ApplyPerceptualHashGroups(new(
            [new("Copies 1", [CoreFile.Build(null, Guid.NewGuid(), "copy.jpg")]) { Description = "pHash candidate" }],
            1, 0, 0, []));

        // Act
        vm.ClearSearchCommand.Execute(null);

        // Assert
        Assert.That(vm.ImageGroups, Is.Empty);
        Assert.That(vm.HasImageGroups, Is.False);
        Assert.That(vm.FilesView.SortDescriptions, Is.Empty);
    }

    [Test]
    public async Task StartingGrouping_SendsScopeAndThresholdOutsideCallerContext()
    {
        // Arrange
        var service = Substitute.For<IMarkiratorService>();
        SynchronizationContext? serviceContext = new SynchronizationContext();
        var expected = new GroupImagesPerceptualHash_Result([], 0, 0, 0, []);
        service.GroupImagesPerceptualHash(Arg.Any<GroupImagesPerceptualHash_Params>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                serviceContext = SynchronizationContext.Current;
                return Task.FromResult(expected);
            });
        var node = new GalleryNodeViewModel("Images", @"C:\images", false, Guid.NewGuid());
        var vm = new PerceptualGroupingDialogViewModel(service, new ConfigurationBuilder().Build(), node)
        {
            MaxDistance = 8,
            Recompute = true
        };
        var previous = SynchronizationContext.Current;
        Task running;

        // Act
        try
        {
            SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
            running = vm.StartCommand.ExecuteAsync(null);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
        await running;

        // Assert
        Assert.That(serviceContext, Is.Null);
        Assert.That(vm.Result, Is.SameAs(expected));
        Assert.That(vm.CanClose, Is.True);
        Assert.That(vm.IsRunning, Is.False);
        await service.Received(1).GroupImagesPerceptualHash(
            Arg.Is<GroupImagesPerceptualHash_Params>(p =>
                p.DirectoryId == node.Id && p.GalleryId == null && p.MaxDistance == 8 && p.Recompute),
            Arg.Any<CancellationToken>());
    }

    [TestCase(-1, false)]
    [TestCase(0, true)]
    [TestCase(6, true)]
    [TestCase(64, true)]
    [TestCase(65, false)]
    public void Threshold_ControlsWhetherGroupingCanStart(int distance, bool expected)
    {
        // Arrange
        var vm = new PerceptualGroupingDialogViewModel(Substitute.For<IMarkiratorService>(), new ConfigurationBuilder().Build(),
            new GalleryNodeViewModel("Images", @"C:\images", true, Guid.NewGuid()));

        // Act
        vm.MaxDistance = distance;

        // Assert
        Assert.That(vm.StartCommand.CanExecute(null), Is.EqualTo(expected));
    }

    [Test]
    public async Task Stop_LeavesDialogOpenAndAllowsRestart()
    {
        // Arrange
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = Substitute.For<IMarkiratorService>();
        service.GroupImagesPerceptualHash(Arg.Any<GroupImagesPerceptualHash_Params>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                started.SetResult();
                return WaitForStop(call.Arg<CancellationToken>());
            });
        var vm = new PerceptualGroupingDialogViewModel(service, new ConfigurationBuilder().Build(),
            new GalleryNodeViewModel("Images", @"C:\images", true, Guid.NewGuid()));
        var closeRequested = false;
        vm.RequestClose += (_, _) => closeRequested = true;

        // Act
        var running = vm.StartCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var couldClose = vm.CanClose;
        var wasRunning = vm.IsRunning;
        var statusDuringRun = vm.Status;
        vm.StopCommand.Execute(null);
        await running;

        // Assert
        Assert.That(couldClose, Is.False);
        Assert.That(wasRunning, Is.True);
        Assert.That(statusDuringRun, Is.Not.Empty);
        Assert.That(vm.IsRunning, Is.False);
        Assert.That(vm.CanClose, Is.True);
        Assert.That(vm.Result, Is.Null);
        Assert.That(closeRequested, Is.False);
        Assert.That(vm.StartCommand.CanExecute(null), Is.True);
        Assert.That(vm.Status, Does.StartWith("Stopped."));
    }

    private static async Task<GroupImagesPerceptualHash_Result> WaitForStop(CancellationToken token)
    {
        await Task.Delay(Timeout.Infinite, token);
        throw new InvalidOperationException("Expected cancellation.");
    }

    private static MainWindowViewModel CreateMain()
    {
        var service = Substitute.For<IMarkiratorService>();
        service.GetAttributeCountsByFileIds(Arg.Any<GetAttributeCountsByFileIds_Params>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new Dictionary<Guid, int>()));

        return new MainWindowViewModel(service, new ConfigurationBuilder().Build()) { IsPreviewVisible = false };
    }
}
