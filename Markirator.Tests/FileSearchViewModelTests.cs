using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.MainWindow;
using Markirator.App.ViewModels.Search;
using Markirator.App.ViewModels.Sets;
using Markirator.Core;
using Markirator.Core.GalleryManagement.Model;
using Markirator.Core.UseCases.Complex.FilterFilesByTags;
using Markirator.Core.UseCases.Complex.SearchByDescription;
using Markirator.Core.UseCases.Complex.SearchByFace;
using Markirator.Core.UseCases.Files.GetFileInfosForDirectory;
using Markirator.Core.UseCases.Sets.GetSets;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using CoreFile = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests;

[TestFixture]
public class FileSearchViewModelTests
{
    [Test]
    public void NoSelectedGallery_DisablesSearchDialogAndNotifiesCommand()
    {
        // Arrange
        var (vm, _) = Create();
        var notifications = 0;
        vm.OpenFileSearchCommand.CanExecuteChanged += (_, _) => notifications++;

        // Act
        vm.SelectedGallery = null;

        // Assert
        Assert.That(vm.OpenFileSearchCommand.CanExecute(null), Is.False);
        Assert.That(notifications, Is.GreaterThan(0));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void SelectingGalleryOrDirectory_EnablesSearchDialogAndNotifiesCommand(bool isGallery)
    {
        // Arrange
        var (vm, _) = Create();
        vm.SelectedGallery = null;
        var notifications = 0;
        vm.OpenFileSearchCommand.CanExecuteChanged += (_, _) => notifications++;

        // Act
        vm.SelectedGallery = new GalleryNodeViewModel("Photos", @"C:\photos", isGallery, Guid.NewGuid());

        // Assert
        Assert.That(vm.OpenFileSearchCommand.CanExecute(null), Is.True);
        Assert.That(notifications, Is.GreaterThan(0));
    }

    [Test]
    public void SelectingSetAndReturningToGallery_UpdatesSearchDialogAvailability()
    {
        // Arrange
        var (vm, _) = Create();
        var gallery = vm.SelectedGallery!;
        var set = new SetNodeViewModel(
            new ImageSet { Id = Guid.NewGuid(), GalleryId = gallery.Id, Name = "Favorites" },
            "Favorites");
        var states = new List<bool>();
        vm.OpenFileSearchCommand.CanExecuteChanged += (_, _) =>
            states.Add(vm.OpenFileSearchCommand.CanExecute(null));

        // Act
        vm.SelectedSet = set;
        var canOpenInSet = vm.OpenFileSearchCommand.CanExecute(null);
        vm.ActivateGalleryNode(gallery);

        // Assert
        Assert.That(canOpenInSet, Is.False);
        Assert.That(vm.OpenFileSearchCommand.CanExecute(null), Is.True);
        Assert.That(states, Is.EqualTo(new[] { false, true }));
    }

    [Test]
    public void SearchInProgress_DisablesDialogUntilSearchFinishes()
    {
        // Arrange
        var (vm, _) = Create();
        var states = new List<bool>();
        vm.OpenFileSearchCommand.CanExecuteChanged += (_, _) =>
            states.Add(vm.OpenFileSearchCommand.CanExecute(null));

        // Act
        vm.IsSearching = true;
        var canOpenWhileSearching = vm.OpenFileSearchCommand.CanExecute(null);
        vm.IsSearching = false;

        // Assert
        Assert.That(canOpenWhileSearching, Is.False);
        Assert.That(vm.OpenFileSearchCommand.CanExecute(null), Is.True);
        Assert.That(states, Is.EqualTo(new[] { false, true }));
    }

    [Test, Combinatorial]
    public async Task SuccessfulSearch_DisplaysAppliedParametersAndRestoresDialog(
        [Values] FileSearchType type,
        [Values] bool includeSubdirectories)
    {
        // Arrange
        var (vm, service) = Create();
        var parameters = new FileSearchParameters(
            type,
            Query: "cat",
            ScoreThreshold: 0.65f,
            ImagePath: @"C:\reference.jpg",
            IncludeSubdirectories: includeSubdirectories);

        // Act
        await vm.ApplyFileSearchAsync(parameters);
        var dialog = vm.CreateFileSearchDialogViewModel();

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(vm.IsSearchMode, Is.True);
            Assert.That(vm.IsSearching, Is.False);
            Assert.That(vm.CanClearSearch, Is.True);
            Assert.That(vm.SearchSummary, Does.Contain(type == FileSearchType.Tags ? "cat" : "0.65"));
            Assert.That(vm.SearchSummary, Does.Contain(@"C:\photos"));
            Assert.That(vm.SearchSummary, Does.Not.Contain("all galleries"));
            Assert.That(vm.IsScoreVisible, Is.EqualTo(type != FileSearchType.Tags));
            Assert.That(dialog.SelectedSearchType.Type, Is.EqualTo(type));
            Assert.That(dialog.ScoreThreshold, Is.EqualTo(0.65m));
            Assert.That(dialog.IncludeSubdirectories, Is.EqualTo(includeSubdirectories));
            Assert.That(vm.SearchSummary, Does.Contain(includeSubdirectories
                ? "including subdirectories"
                : "current directory only"));
        });

        if (type == FileSearchType.Face)
        {
            Assert.That(dialog.ImagePath, Is.EqualTo(parameters.ImagePath));
            await service.Received(1).SearchByFace(
                new SearchByFace_Params(
                    parameters.ImagePath,
                    parameters.ScoreThreshold,
                    GalleryId: vm.SelectedGallery!.Id,
                    IncludeSubdirectories: includeSubdirectories),
                Arg.Any<CancellationToken>());
        }
        else if (type == FileSearchType.Description)
        {
            Assert.That(dialog.DescriptionQuery, Is.EqualTo(parameters.Query));
            await service.Received(1).SearchByDescription(
                new SearchByDescription_Params(
                    parameters.Query,
                    parameters.ScoreThreshold,
                    GalleryId: vm.SelectedGallery!.Id,
                    IncludeSubdirectories: includeSubdirectories),
                Arg.Any<CancellationToken>());
        }
        else
        {
            Assert.That(dialog.TagExpression, Is.EqualTo(parameters.Query));
            await service.Received(1).FilterFilesByTags(
                Arg.Is<FilterFilesByTags_Params>(request => request.GalleryId == vm.SelectedGallery!.Id
                    && request.Expression == parameters.Query
                    && request.IncludeSubdirectories == includeSubdirectories),
                Arg.Any<CancellationToken>());
        }
    }

    [Test, Combinatorial]
    public async Task DirectorySearch_PassesSelectedDirectoryAndDisplaysItsScope(
        [Values] FileSearchType type,
        [Values] bool includeSubdirectories)
    {
        // Arrange
        var (vm, service) = Create();
        var directory = new GalleryNodeViewModel("Sub", @"C:\photos\sub", false, Guid.NewGuid());
        vm.SelectedGallery!.AddChild(directory);
        vm.SelectedGallery = directory;
        var parameters = new FileSearchParameters(
            type,
            Query: "cat",
            ImagePath: @"C:\elsewhere\reference.jpg",
            Scope: @"C:\outdated",
            IncludeSubdirectories: includeSubdirectories);
        service.ClearReceivedCalls();

        // Act
        await vm.ApplyFileSearchAsync(parameters);
        var dialog = vm.CreateFileSearchDialogViewModel();

        // Assert
        Assert.That(vm.AppliedSearch?.Scope, Is.EqualTo(directory.Path));
        Assert.That(vm.SearchSummary, Does.Contain(directory.Path).And.Contain(includeSubdirectories
            ? "including subdirectories"
            : "current directory only"));
        Assert.That(dialog.ScopeText, Does.Contain(directory.Path).And.Not.Contain("all galleries"));
        Assert.That(dialog.IncludeSubdirectories, Is.EqualTo(includeSubdirectories));
        if (type == FileSearchType.Face)
        {
            await service.Received(1).SearchByFace(
                new SearchByFace_Params(
                    parameters.ImagePath,
                    parameters.ScoreThreshold,
                    DirectoryId: directory.Id,
                    IncludeSubdirectories: includeSubdirectories),
                Arg.Any<CancellationToken>());
        }
        else if (type == FileSearchType.Description)
        {
            await service.Received(1).SearchByDescription(
                new SearchByDescription_Params(
                    parameters.Query,
                    parameters.ScoreThreshold,
                    DirectoryId: directory.Id,
                    IncludeSubdirectories: includeSubdirectories),
                Arg.Any<CancellationToken>());
        }
        else
        {
            await service.Received(1).FilterFilesByTags(
                Arg.Is<FilterFilesByTags_Params>(request => request.DirectoryId == directory.Id
                    && request.GalleryId == null
                    && request.Expression == parameters.Query
                    && request.IncludeSubdirectories == includeSubdirectories),
                Arg.Any<CancellationToken>());
        }
    }

    [TestCase(FileSearchType.Description, false)]
    [TestCase(FileSearchType.Tags, false)]
    [TestCase(FileSearchType.Face, false)]
    [TestCase(FileSearchType.Description, true)]
    [TestCase(FileSearchType.Tags, true)]
    [TestCase(FileSearchType.Face, true)]
    public async Task MissingSelectionOrSelectedSet_DoesNotStartAnySearch(FileSearchType type, bool selectSet)
    {
        // Arrange
        var (vm, service) = Create();
        if (selectSet)
        {
            vm.SelectedSet = new SetNodeViewModel(
                new ImageSet { Id = Guid.NewGuid(), GalleryId = vm.SelectedGallery!.Id, Name = "Favorites" },
                "Favorites");
        }
        else
        {
            vm.SelectedGallery = null;
        }
        service.ClearReceivedCalls();

        // Act
        await vm.ApplyFileSearchAsync(new FileSearchParameters(type, Query: "cat", ImagePath: @"C:\face.jpg"));

        // Assert
        Assert.That(service.ReceivedCalls(), Is.Empty);
        Assert.That(vm.AppliedSearch, Is.Null);
        Assert.That(vm.IsSearching, Is.False);
        Assert.That(vm.IsSearchMode, Is.False);
    }

    [Test]
    public async Task EditingAndCancellingDialog_LeavesSummaryAndResultsUnchanged()
    {
        // Arrange
        var (vm, _) = Create();
        await vm.ApplyFileSearchAsync(new FileSearchParameters(FileSearchType.Description, Query: "cat"));
        var summary = vm.SearchSummary;
        var files = vm.Files.ToArray();
        var dialog = vm.CreateFileSearchDialogViewModel();

        // Act
        dialog.DescriptionQuery = "dog";
        dialog.ScoreThreshold = 0.9m;
        dialog.IncludeSubdirectories = false;
        dialog.CancelCommand.Execute(null);

        // Assert
        Assert.That(vm.SearchSummary, Is.EqualTo(summary));
        Assert.That(vm.Files, Is.EqualTo(files));
        Assert.That(vm.AppliedSearch?.Query, Is.EqualTo("cat"));
        Assert.That(vm.AppliedSearch?.IncludeSubdirectories, Is.True);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task NavigationOrReset_ClearsAppliedParameters(bool reset)
    {
        // Arrange
        var (vm, _) = Create();
        await vm.ApplyFileSearchAsync(new FileSearchParameters(FileSearchType.Tags, Query: "cat"));

        // Act
        if (reset)
            vm.ClearSearchCommand.Execute(null);
        else
            vm.SelectedGallery = new GalleryNodeViewModel("Other", @"C:\other", true, Guid.NewGuid());

        // Assert
        Assert.That(vm.AppliedSearch, Is.Null);
        Assert.That(vm.SearchSummary, Is.EqualTo("No search or filter applied"));
        Assert.That(vm.CanClearSearch, Is.False);
    }

    [Test]
    public async Task FailedSearch_PreservesPreviousParametersAndResults()
    {
        // Arrange
        var (vm, service) = Create();
        await vm.ApplyFileSearchAsync(new FileSearchParameters(FileSearchType.Tags, Query: "cat"));
        var previous = vm.AppliedSearch;
        var previousStatus = vm.SearchStatus;
        var previousFiles = vm.Files.ToArray();
        service.SearchByDescription(Arg.Any<SearchByDescription_Params>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<FileSearchHit[]>(new InvalidOperationException("Search unavailable")));

        // Act
        await vm.ApplyFileSearchAsync(new FileSearchParameters(FileSearchType.Description, Query: "dog"));

        // Assert
        Assert.That(vm.AppliedSearch, Is.EqualTo(previous));
        Assert.That(vm.SearchStatus, Is.EqualTo(previousStatus));
        Assert.That(vm.Files, Is.EqualTo(previousFiles));
        Assert.That(vm.IsSearching, Is.False);
    }

    [TestCase(FileSearchType.Description, false)]
    [TestCase(FileSearchType.Face, false)]
    [TestCase(FileSearchType.Description, true)]
    [TestCase(FileSearchType.Face, true)]
    public async Task LateSearchAfterNavigationOrReset_DoesNotRestoreSummaryOrResults(FileSearchType type, bool reset)
    {
        // Arrange
        var (vm, service) = Create();
        var source = new TaskCompletionSource<FileSearchHit[]>();
        service.SearchByDescription(Arg.Any<SearchByDescription_Params>(), Arg.Any<CancellationToken>())
            .Returns(source.Task);
        service.SearchByFace(Arg.Any<SearchByFace_Params>(), Arg.Any<CancellationToken>())
            .Returns(source.Task);
        var pending = vm.ApplyFileSearchAsync(new FileSearchParameters(type, Query: "cat", ImagePath: @"C:\face.jpg"));
        var canClearWhileSearching = vm.CanClearSearch;

        // Act
        if (reset)
            vm.ClearSearchCommand.Execute(null);
        else
            vm.SelectedGallery = new GalleryNodeViewModel("Other", @"C:\other", true, Guid.NewGuid());
        source.SetResult([new FileSearchHit(@"C:\late.jpg", "cat", 0.8f, null)]);
        await pending;

        // Assert
        Assert.That(canClearWhileSearching, Is.True);
        Assert.That(vm.AppliedSearch, Is.Null);
        Assert.That(vm.SearchSummary, Is.EqualTo("No search or filter applied"));
        Assert.That(vm.Files, Is.Empty);
        Assert.That(vm.IsSearching, Is.False);
    }

    private static (MainWindowViewModel Vm, IMarkiratorService Service) Create()
    {
        var service = Substitute.For<IMarkiratorService>();
        service.GetAllGalleries().Returns(Array.Empty<Gallery>());
        service.GetAllTags().Returns(new[] { "cat", "dog" });
        service.GetSets(Arg.Any<GetSets_Params>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<ImageSet>());
        service.GetRootFileInfosForGallery(Arg.Any<GetFileInfosForDirectory_Params>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CoreFile>());
        service.FilterFilesByTags(Arg.Any<FilterFilesByTags_Params>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CoreFile>());
        service.SearchByDescription(Arg.Any<SearchByDescription_Params>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<FileSearchHit>());
        service.SearchByFace(Arg.Any<SearchByFace_Params>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<FileSearchHit>());
        var vm = new MainWindowViewModel(service, new ConfigurationBuilder().Build())
        {
            IsPreviewVisible = false,
            SelectedGallery = new GalleryNodeViewModel("Photos", @"C:\photos", true, Guid.NewGuid())
        };

        return (vm, service);
    }
}
