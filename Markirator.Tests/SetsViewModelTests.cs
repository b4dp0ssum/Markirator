using Markirator.App.ViewModels;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.MainWindow;
using Markirator.App.ViewModels.Sets;
using Markirator.Core;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.FileAttributes.GetAttributeCountsByFileIds;
using Markirator.Core.UseCases.Files.GetFileInfosForDirectory;
using Markirator.Core.UseCases.Sets.AddFilesToSet;
using Markirator.Core.UseCases.Sets.DuplicateSet;
using Markirator.Core.UseCases.Sets.GetSetFiles;
using Markirator.Core.UseCases.Sets.GetSets;
using Markirator.Core.UseCases.Sets.MoveSet;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests;

[TestFixture]
public class SetsViewModelTests
{
    [Test]
    public void SetPicker_ShowsOnlyLeavesWithFullPaths()
    {
        // Arrange
        var root = Set("Root");
        var middle = Set("Middle", root.Id);
        var leaf = Set("Leaf", middle.Id);
        var empty = Set("Empty");
        var roots = SetNodeViewModel.BuildTree([leaf, root, empty, middle]);
        var window = Substitute.For<ICloseable>();

        // Act
        var vm = new SelectSetDialogViewModel(window, roots);

        // Assert
        Assert.That(vm.Sets.Select(x => x.FullPath), Is.EqualTo(new[] { "Empty", "Root / Middle / Leaf" }));
        Assert.That(vm.AddCommand.CanExecute(null), Is.False);
        vm.SelectedSet = vm.Sets[0];
        Assert.That(vm.AddCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void SetEditor_RejectsWhitespaceAndConfirmsValidName()
    {
        // Arrange
        var window = Substitute.For<ICloseable>();
        var vm = new SetEditorDialogViewModel(window, "Create set");
        vm.Name = "   ";

        // Act
        var canSaveWhitespace = vm.SaveCommand.CanExecute(null);
        vm.Name = "Photos";
        vm.SaveCommand.Execute(null);

        // Assert
        Assert.That(canSaveWhitespace, Is.False);
        Assert.That(vm.IsConfirmed, Is.True);
        window.Received(1).Close();
    }

    [Test]
    public void SelectingParent_ClearsFilesAttributesSelectionAndSearch()
    {
        // Arrange
        var (vm, service, gallery) = Create();
        var root = Set("Root", galleryId: gallery.Id);
        var child = Set("Child", root.Id, gallery.Id);
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { root, child });
        vm.SelectedGallery = gallery;
        var file = new FileInfoViewModel(Image("previous"));
        vm.Files.Add(file);
        vm.UpdateSelectedFiles([file]);
        vm.SearchQuery = "cat";
        vm.IsSearchMode = true;
        service.ClearReceivedCalls();

        // Act
        vm.SelectedSet = vm.Sets.Single();

        // Assert
        Assert.That(vm.Files, Is.Empty);
        Assert.That(vm.Attributes, Is.Empty);
        Assert.That(vm.SelectedFile, Is.Null);
        Assert.That(vm.HasSelectedFiles, Is.False);
        Assert.That(vm.IsSearchMode, Is.False);
        Assert.That(vm.SearchQuery, Is.Empty);
        Assert.That(vm.IsSetOpen, Is.True);
        _ = service.DidNotReceive().GetSetFiles(Arg.Any<GetSetFiles_Params>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public void SelectingLeaf_LoadsFilesAndEnablesRemovalOnlyForSelection()
    {
        // Arrange
        var (vm, service, gallery) = Create();
        var leaf = Set("Leaf", galleryId: gallery.Id);
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { leaf });
        service.GetSetFiles(Arg.Any<GetSetFiles_Params>()).Returns(new[] { Image("in-set") });
        vm.SelectedGallery = gallery;

        // Act
        vm.SelectedSet = vm.Sets.Single();
        var beforeSelection = vm.RemoveFilesFromSetCommand.CanExecute(null);
        vm.UpdateSelectedFiles(vm.Files);

        // Assert
        Assert.That(vm.Files.Single().Name, Is.EqualTo("in-set.jpg"));
        Assert.That(beforeSelection, Is.False);
        Assert.That(vm.RemoveFilesFromSetCommand.CanExecute(null), Is.True);
        vm.IsSearchMode = true;
        Assert.That(vm.IsSetOpen, Is.False);
        Assert.That(vm.RemoveFilesFromSetCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void ChangingDirectoryWithinGallery_KeepsSetTreeAndReturnsToDirectoryFiles()
    {
        // Arrange
        var (vm, service, gallery) = Create();
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { Set("Set", galleryId: gallery.Id) });
        var directory = new GalleryNodeViewModel("Sub", @"C:\photos\sub", false, Guid.NewGuid());
        gallery.AddChild(directory);
        vm.SelectedGallery = gallery;
        vm.SelectedSet = vm.Sets.Single();
        var root = vm.Sets.Single();
        service.ClearReceivedCalls();

        // Act
        vm.SelectedGallery = directory;

        // Assert
        Assert.That(vm.SelectedSet, Is.Null);
        Assert.That(vm.Sets.Single(), Is.SameAs(root));
        Assert.That(vm.SetsGalleryId, Is.EqualTo(gallery.Id));
        Assert.That(vm.Files.Single().Name, Is.EqualTo("directory.jpg"));
        _ = service.DidNotReceive().GetSets(Arg.Any<GetSets_Params>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public void ClickingAlreadySelectedGallery_ExitsSet()
    {
        // Arrange
        var (vm, service, gallery) = Create();
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { Set("Set", galleryId: gallery.Id) });
        vm.SelectedGallery = gallery;
        vm.SelectedSet = vm.Sets.Single();

        // Act
        vm.ActivateGalleryNode(gallery);

        // Assert
        Assert.That(vm.SelectedSet, Is.Null);
        Assert.That(vm.Files.Single().Name, Is.EqualTo("directory.jpg"));
    }

    [Test]
    public void ClearSearch_ReloadsSelectedSetInsteadOfDirectory()
    {
        // Arrange
        var (vm, service, gallery) = Create();
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { Set("Set", galleryId: gallery.Id) });
        service.GetSetFiles(Arg.Any<GetSetFiles_Params>()).Returns(new[] { Image("in-set") });
        vm.SelectedGallery = gallery;
        vm.SelectedSet = vm.Sets.Single();
        vm.Files.Clear();
        vm.Files.Add(new FileInfoViewModel(Image("search-result")));
        vm.IsSearchMode = true;
        vm.SearchQuery = "cat";

        // Act
        vm.ClearSearchCommand.Execute(null);

        // Assert
        Assert.That(vm.Files.Single().Name, Is.EqualTo("in-set.jpg"));
        Assert.That(vm.IsSetOpen, Is.True);
        Assert.That(vm.SearchQuery, Is.Empty);
    }

    [Test]
    public async Task LateSetLoad_CannotOverwriteNewGalleryFiles()
    {
        // Arrange
        var (vm, service, gallery) = Create();
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { Set("Set", galleryId: gallery.Id) });
        var pending = new TaskCompletionSource<FileInfo[]>();
        service.GetSetFiles(Arg.Any<GetSetFiles_Params>()).Returns(pending.Task);
        vm.SelectedGallery = gallery;
        vm.SelectedSet = vm.Sets.Single();
        var oldLoad = vm.LoadSetFilesAsync();

        // Act
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(Array.Empty<ImageSet>());
        vm.SelectedGallery = new GalleryNodeViewModel("Other", @"C:\other", true, Guid.NewGuid());
        pending.SetResult([Image("late")]);
        await oldLoad;

        // Assert
        Assert.That(vm.SelectedSet, Is.Null);
        Assert.That(vm.Sets, Is.Empty);
        Assert.That(vm.Files.Single().Name, Is.EqualTo("directory.jpg"));
    }

    [Test]
    public async Task LateTreeLoad_CannotRestorePreviousGallerySets()
    {
        // Arrange
        var (vm, service, gallery) = Create();
        vm.SelectedGallery = gallery;
        var pending = new TaskCompletionSource<ImageSet[]>();
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(pending.Task);
        var oldRefresh = vm.RefreshSetsAsync();
        var other = new GalleryNodeViewModel("Other", @"C:\other", true, Guid.NewGuid());
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { Set("Other set", galleryId: other.Id) });

        // Act
        vm.SelectedGallery = other;
        pending.SetResult([Set("Old set", galleryId: gallery.Id)]);
        await oldRefresh;

        // Assert
        Assert.That(vm.SetsGalleryId, Is.EqualTo(other.Id));
        Assert.That(vm.Sets.Single().Name, Is.EqualTo("Other set"));
    }

    [Test]
    public void ClearingGallery_ClearsSetsAndDisablesCreation()
    {
        // Arrange
        var (vm, service, gallery) = Create();
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { Set("Set", galleryId: gallery.Id) });
        vm.SelectedGallery = gallery;
        vm.SelectedSet = vm.Sets.Single();

        // Act
        vm.SelectedGallery = null;

        // Assert
        Assert.That(vm.SelectedSet, Is.Null);
        Assert.That(vm.Sets, Is.Empty);
        Assert.That(vm.SetsGalleryId, Is.Null);
        Assert.That(vm.Files, Is.Empty);
        Assert.That(vm.AddRootSetCommand.CanExecute(null), Is.False);
        Assert.That(vm.AddFilesToSetCommand.CanExecute(null), Is.False);
    }

    [Test]
    public async Task RefreshTree_PreservesSelectionAndUpdatesDescendantPaths()
    {
        // Arrange
        var (vm, service, gallery) = Create();
        var root = Set("Root", galleryId: gallery.Id);
        var leaf = Set("Leaf", root.Id, gallery.Id);
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { root, leaf });
        vm.SelectedGallery = gallery;
        vm.Sets.Single().IsExpanded = false;
        vm.SelectedSet = vm.Sets.Single().Children.Single();
        root.Name = "Renamed";

        // Act
        await vm.RefreshSetsAsync();

        // Assert
        Assert.That(vm.SelectedSet!.Id, Is.EqualTo(leaf.Id));
        Assert.That(vm.SelectedSet.FullPath, Is.EqualTo("Renamed / Leaf"));
        Assert.That(vm.Sets.Single().IsExpanded, Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task SetBatch_RunsOutsideCallerContextAndRefreshesResults(bool duplicate)
    {
        // Arrange
        var (vm, service, gallery) = Create();
        var leaf = Set("Leaf", galleryId: gallery.Id);
        var copy = Set("Leaf (copy)", galleryId: gallery.Id);
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { leaf, copy });
        service.GetSetFiles(Arg.Any<GetSetFiles_Params>()).Returns(new[] { Image("in-set") });
        vm.SelectedGallery = gallery;
        vm.SelectedSet = vm.Sets.Single(x => x.Id == leaf.Id);
        var node = vm.SelectedSet;
        var ids = vm.Files.Select(x => x.Id).ToArray();
        service.ClearReceivedCalls();
        var callerContext = new SynchronizationContext();
        SynchronizationContext? serviceContext = callerContext;
        CancellationToken serviceToken = default;
        service.AddFilesToSet(Arg.Any<AddFilesToSet_Params>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                serviceContext = SynchronizationContext.Current;
                serviceToken = call.Arg<CancellationToken>();
                return Task.CompletedTask;
            });
        service.DuplicateSet(Arg.Any<DuplicateSet_Params>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                serviceContext = SynchronizationContext.Current;
                serviceToken = call.Arg<CancellationToken>();
                return Task.FromResult(copy);
            });
        var previousContext = SynchronizationContext.Current;

        // Act
        Task running;
        try
        {
            SynchronizationContext.SetSynchronizationContext(callerContext);
            running = duplicate
                ? vm.DuplicateSetCommand.ExecuteAsync(node)
                : vm.AddFilesToSetAndRefreshAsync(new AddFilesToSet_Params(gallery.Id, leaf.Id, ids));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }
        await running;

        // Assert
        Assert.That(serviceContext, Is.Null, "Synchronous SQLite writes must not run in the UI context.");
        Assert.That(serviceToken.CanBeCanceled, Is.True);
        Assert.That(vm.IsIndexing, Is.False);
        Assert.That(vm.IsIndexIndeterminate, Is.False);
        Assert.That(vm.IndexStatus, Is.Empty);
        Assert.That(vm.SelectedSet!.Id, Is.EqualTo(duplicate ? copy.Id : leaf.Id));
        Assert.That(vm.Files.Single().Name, Is.EqualTo("in-set.jpg"));
        await service.Received(1).GetSetFiles(
            Arg.Is<GetSetFiles_Params>(x => x.GalleryId == gallery.Id && x.SetId == (duplicate ? copy.Id : leaf.Id)),
            Arg.Any<CancellationToken>());
        if (duplicate)
            await service.Received(1).DuplicateSet(
                new DuplicateSet_Params(gallery.Id, leaf.Id), Arg.Any<CancellationToken>());
        else
            await service.Received(1).AddFilesToSet(
                Arg.Is<AddFilesToSet_Params>(x => x.GalleryId == gallery.Id && x.SetId == leaf.Id && x.FileIds.SequenceEqual(ids)),
                Arg.Any<CancellationToken>());
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task CancelingSetBatch_RestoresBusyStateWithoutRefreshing(bool duplicate)
    {
        // Arrange
        var (vm, service, gallery) = Create();
        var leaf = Set("Leaf", galleryId: gallery.Id);
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { leaf });
        service.GetSetFiles(Arg.Any<GetSetFiles_Params>()).Returns(new[] { Image("in-set") });
        vm.SelectedGallery = gallery;
        vm.SelectedSet = vm.Sets.Single();
        vm.UpdateSelectedFiles(vm.Files);
        var node = vm.SelectedSet;
        var ids = vm.Files.Select(x => x.Id).ToArray();
        service.ClearReceivedCalls();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.AddFilesToSet(Arg.Any<AddFilesToSet_Params>(), Arg.Any<CancellationToken>())
            .Returns(call => WaitForCancellation(call.Arg<CancellationToken>()));
        service.DuplicateSet(Arg.Any<DuplicateSet_Params>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                await WaitForCancellation(call.Arg<CancellationToken>());
                return leaf;
            });
        var creationNotifications = 0;
        vm.AddRootSetCommand.CanExecuteChanged += (_, _) => creationNotifications++;

        // Act
        var running = duplicate
            ? vm.DuplicateSetCommand.ExecuteAsync(node)
            : vm.AddFilesToSetAndRefreshAsync(new AddFilesToSet_Params(gallery.Id, leaf.Id, ids));
        bool busy;
        bool commandsDisabled;
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            busy = vm.IsIndexing && vm.IsIndexIndeterminate && !string.IsNullOrEmpty(vm.IndexStatus);
            commandsDisabled = !vm.AddRootSetCommand.CanExecute(null)
                && !vm.AddChildSetCommand.CanExecute(node)
                && !vm.RenameSetCommand.CanExecute(node)
                && !vm.DeleteSetCommand.CanExecute(node)
                && !vm.DuplicateSetCommand.CanExecute(node)
                && !vm.AddFilesToSetCommand.CanExecute(null)
                && !vm.RemoveFilesFromSetCommand.CanExecute(null);
        }
        finally
        {
            vm.CancelIndexingCommand.Execute(null);
            await running;
        }

        // Assert
        Assert.That(busy, Is.True);
        Assert.That(commandsDisabled, Is.True);
        Assert.That(vm.IsIndexing, Is.False);
        Assert.That(vm.IsIndexIndeterminate, Is.False);
        Assert.That(vm.IndexStatus, Is.Empty);
        Assert.That(vm.AddRootSetCommand.CanExecute(null), Is.True);
        Assert.That(vm.AddFilesToSetCommand.CanExecute(null), Is.True);
        Assert.That(vm.RemoveFilesFromSetCommand.CanExecute(null), Is.True);
        Assert.That(creationNotifications, Is.EqualTo(2));
        Assert.That(vm.SelectedSet, Is.SameAs(node));
        _ = service.DidNotReceive().GetSets(Arg.Any<GetSets_Params>(), Arg.Any<CancellationToken>());
        _ = service.DidNotReceive().GetSetFiles(Arg.Any<GetSetFiles_Params>(), Arg.Any<CancellationToken>());

        async Task WaitForCancellation(CancellationToken token)
        {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        }
    }

    [Test]
    public void AddingFilesFailure_RestoresBusyState()
    {
        // Arrange
        var (vm, service, gallery) = Create();
        vm.SelectedGallery = gallery;
        service.AddFilesToSet(Arg.Any<AddFilesToSet_Params>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("Write failed.")));
        var request = new AddFilesToSet_Params(gallery.Id, Guid.NewGuid(), [Guid.NewGuid()]);

        // Act
        var running = vm.AddFilesToSetAndRefreshAsync(request);
        var error = Assert.ThrowsAsync<InvalidOperationException>(async () => await running);

        // Assert
        Assert.That(error!.Message, Is.EqualTo("Write failed."));
        Assert.That(vm.IsIndexing, Is.False);
        Assert.That(vm.IsIndexIndeterminate, Is.False);
        Assert.That(vm.IndexStatus, Is.Empty);
        Assert.That(vm.AddRootSetCommand.CanExecute(null), Is.True);
    }

    [Test]
    public async Task InvalidSetDrops_AreRejectedWithoutCallingService()
    {
        // Arrange
        var (vm, service, gallery) = Create();
        var root = Set("Root", galleryId: gallery.Id);
        var child = Set("Child", root.Id, gallery.Id);
        var leaf = Set("Leaf", child.Id, gallery.Id);
        var other = Set("Other gallery");
        var missing = Set("Missing", galleryId: gallery.Id);
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { root, child, leaf });
        vm.SelectedGallery = gallery;
        var rootNode = vm.Sets.Single();
        var childNode = rootNode.Children.Single();
        var leafNode = childNode.Children.Single();
        var otherNode = new SetNodeViewModel(other, other.Name);
        var missingNode = new SetNodeViewModel(missing, missing.Name);

        // Act
        var rejected = new[]
        {
            vm.CanMoveSet(rootNode, rootNode),
            vm.CanMoveSet(rootNode, childNode),
            vm.CanMoveSet(rootNode, leafNode),
            vm.CanMoveSet(childNode, rootNode),
            vm.CanMoveSet(rootNode, null),
            vm.CanMoveSet(childNode, otherNode),
            vm.CanMoveSet(otherNode, rootNode),
            vm.CanMoveSet(childNode, missingNode),
            vm.CanMoveSet(missingNode, rootNode),
            vm.CanMoveSet(null, rootNode)
        };
        await vm.MoveSetAsync(rootNode, leafNode);
        await vm.MoveSetAsync(childNode, rootNode);

        // Assert
        Assert.That(rejected, Is.All.False);
        Assert.That(vm.CanMoveSet(leafNode, rootNode), Is.True);
        Assert.That(vm.CanMoveSet(childNode, null), Is.True);
        _ = service.DidNotReceive().MoveSet(Arg.Any<MoveSet_Params>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public void SetDropPreview_HighlightsOnlyValidDestinationAndClearsOnGalleryChange()
    {
        // Arrange
        var (vm, service, gallery) = Create();
        var root = Set("Root", galleryId: gallery.Id);
        var child = Set("Child", root.Id, gallery.Id);
        var destination = Set("Destination", galleryId: gallery.Id);
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { root, child, destination });
        vm.SelectedGallery = gallery;
        var rootNode = vm.Sets.Single(x => x.Id == root.Id);
        var childNode = rootNode.Children.Single();
        var destinationNode = vm.Sets.Single(x => x.Id == destination.Id);

        // Act
        var valid = vm.PreviewSetMove(childNode, destinationNode);
        var highlighted = destinationNode.IsDropTarget;
        var rootValid = vm.PreviewSetMove(childNode, null);
        var rootHighlighted = vm.IsRootSetDropTarget && !destinationNode.IsDropTarget;
        var invalid = vm.PreviewSetMove(rootNode, childNode);
        var invalidCleared = !vm.IsRootSetDropTarget && !childNode.IsDropTarget;
        vm.PreviewSetMove(childNode, destinationNode);
        vm.SelectedGallery = null;

        // Assert
        Assert.That(valid && highlighted && rootValid && rootHighlighted && invalidCleared, Is.True);
        Assert.That(invalid, Is.False);
        Assert.That(destinationNode.IsDropTarget, Is.False);
        Assert.That(vm.IsRootSetDropTarget, Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task MovingSet_RefreshesPathsPreservesSelectedDescendantAndRevealsBranch(bool toRoot)
    {
        // Arrange
        var (vm, service, gallery) = Create();
        var root = Set("Root", galleryId: gallery.Id);
        var branch = Set("Branch", root.Id, gallery.Id);
        var leaf = Set("Leaf", branch.Id, gallery.Id);
        var destination = Set("Destination", galleryId: gallery.Id);
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { root, branch, leaf, destination });
        service.GetSetFiles(Arg.Any<GetSetFiles_Params>()).Returns(new[] { Image("in-set") });
        vm.SelectedGallery = gallery;
        var branchNode = vm.Sets.Single(x => x.Id == root.Id).Children.Single();
        var destinationNode = vm.Sets.Single(x => x.Id == destination.Id);
        destinationNode.IsExpanded = false;
        vm.SelectedSet = branchNode.Children.Single();
        service.MoveSet(Arg.Any<MoveSet_Params>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            branch.ParentId = call.Arg<MoveSet_Params>().ParentId;
            return Task.FromResult(branch);
        });

        // Act
        await vm.MoveSetAsync(branchNode, toRoot ? null : destinationNode);

        // Assert
        Assert.That(vm.SelectedSet!.Id, Is.EqualTo(leaf.Id));
        Assert.That(vm.SelectedSet.FullPath, Is.EqualTo(toRoot ? "Branch / Leaf" : "Destination / Branch / Leaf"));
        Assert.That(vm.Files.Single().Name, Is.EqualTo("in-set.jpg"));
        Assert.That(vm.Sets.Single(x => x.Id == destination.Id).IsExpanded, Is.EqualTo(!toRoot));
        Assert.That(vm.IsIndexing, Is.False);
        await service.Received(1).MoveSet(
            new MoveSet_Params(gallery.Id, branch.Id, toRoot ? null : destination.Id), Arg.Any<CancellationToken>());
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task PendingSetMove_BlocksFurtherDropsAndDoesNotRestorePreviousGallery(bool cancel)
    {
        // Arrange
        var (vm, service, gallery) = Create();
        var root = Set("Root", galleryId: gallery.Id);
        var child = Set("Child", root.Id, gallery.Id);
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(new[] { root, child });
        vm.SelectedGallery = gallery;
        var childNode = vm.Sets.Single().Children.Single();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var completion = new TaskCompletionSource<ImageSet>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken serviceToken = default;
        service.MoveSet(Arg.Any<MoveSet_Params>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            serviceToken = call.Arg<CancellationToken>();
            started.SetResult();
            return await completion.Task.WaitAsync(serviceToken);
        });
        service.ClearReceivedCalls();

        // Act
        var running = vm.MoveSetAsync(childNode, null);
        bool blocked;
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            blocked = !vm.CanDragSet(childNode) && !vm.CanMoveSet(childNode, null);
            await vm.MoveSetAsync(childNode, null);
            service.GetSets(Arg.Any<GetSets_Params>()).Returns(Array.Empty<ImageSet>());
            vm.SelectedGallery = new GalleryNodeViewModel("Other", @"C:\other", true, Guid.NewGuid());
            if (cancel)
                vm.CancelIndexingCommand.Execute(null);
            else
                completion.SetResult(child);
        }
        finally
        {
            completion.TrySetResult(child);
            await running;
        }

        // Assert
        Assert.That(blocked, Is.True);
        Assert.That(serviceToken.CanBeCanceled, Is.True);
        Assert.That(vm.SetsGalleryId, Is.Not.EqualTo(gallery.Id));
        Assert.That(vm.Sets, Is.Empty);
        Assert.That(vm.SelectedSet, Is.Null);
        Assert.That(vm.IsIndexing, Is.False);
        await service.Received(1).MoveSet(Arg.Any<MoveSet_Params>(), Arg.Any<CancellationToken>());
        await service.Received(1).GetSets(Arg.Any<GetSets_Params>(), Arg.Any<CancellationToken>());
    }

    private static ImageSet Set(string name, Guid? parent = null, Guid? galleryId = null) =>
        new() { Id = Guid.NewGuid(), GalleryId = galleryId ?? Guid.NewGuid(), ParentId = parent, Name = name };

    private static FileInfo Image(string name) =>
        new() { Id = Guid.NewGuid(), FilePath = $@"C:\photos\{name}.jpg" };

    private static (MainWindowViewModel Vm, IMarkiratorService Service, GalleryNodeViewModel Gallery) Create()
    {
        var service = Substitute.For<IMarkiratorService>();
        service.GetAllGalleries().Returns(Array.Empty<Gallery>());
        service.GetAllTags().Returns(Array.Empty<string>());
        service.GetSets(Arg.Any<GetSets_Params>()).Returns(Array.Empty<ImageSet>());
        service.GetSetFiles(Arg.Any<GetSetFiles_Params>()).Returns(Array.Empty<FileInfo>());
        service.GetAttributeCountsByFileIds(Arg.Any<GetAttributeCountsByFileIds_Params>()).Returns(new Dictionary<Guid, int>());
        service.GetRootFileInfosForGallery(Arg.Any<GetFileInfosForDirectory_Params>()).Returns(new[] { Image("directory") });
        var vm = new MainWindowViewModel(service, new ConfigurationBuilder().Build()) { IsPreviewVisible = false };
        var gallery = new GalleryNodeViewModel("Photos", @"C:\photos", true, Guid.NewGuid());
        vm.Galleries.Add(gallery);
        return (vm, service, gallery);
    }
}
