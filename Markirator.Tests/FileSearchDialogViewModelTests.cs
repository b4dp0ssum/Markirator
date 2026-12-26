using Markirator.App.Services;
using Markirator.App.ViewModels.Search;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public class FileSearchDialogViewModelTests
{
    [TestCase(FileSearchType.Description)]
    [TestCase(FileSearchType.Tags)]
    [TestCase(FileSearchType.Face)]
    public void SearchType_ShowsOnlyRelevantParameters(FileSearchType type)
    {
        // Arrange
        var vm = Create();

        // Act
        vm.SelectedSearchType = vm.SearchTypes.Single(option => option.Type == type);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(vm.IsDescriptionSearch, Is.EqualTo(type == FileSearchType.Description));
            Assert.That(vm.IsTagSearch, Is.EqualTo(type == FileSearchType.Tags));
            Assert.That(vm.IsFaceSearch, Is.EqualTo(type == FileSearchType.Face));
            Assert.That(vm.HasScoreThreshold, Is.EqualTo(type != FileSearchType.Tags));
            Assert.That(vm.ApplyCommand.CanExecute(null), Is.False);
            Assert.That(vm.ValidationMessage, Is.Not.Empty);
            Assert.That(vm.ScopeText, Does.Contain(@"C:\photos").And.Contain("including subdirectories"));
        });
    }

    [Test]
    public void TagsUnavailable_OffersOnlyGlobalSearchTypes()
    {
        // Arrange
        var current = new FileSearchParameters(FileSearchType.Tags, Query: "cat");

        // Act
        var vm = Create(current, canFilterByTags: false);

        // Assert
        Assert.That(vm.SearchTypes.Select(option => option.Type),
            Is.EqualTo(new[] { FileSearchType.Description, FileSearchType.Face }));
        Assert.That(vm.IsDescriptionSearch, Is.True);
        Assert.That(vm.ScopeText, Does.Contain(@"C:\photos"));
    }

    [Test, Combinatorial]
    public void ExistingSearch_RestoresParametersAndAppliesSnapshot(
        [Values] FileSearchType type,
        [Values] bool includeSubdirectories)
    {
        // Arrange
        var current = new FileSearchParameters(
            type,
            Query: type == FileSearchType.Face ? "" : "cat",
            ScoreThreshold: 0.65f,
            ImagePath: type == FileSearchType.Face ? @"C:\face.jpg" : "",
            Scope: @"C:\photos",
            IncludeSubdirectories: includeSubdirectories);
        var vm = Create(current);
        var closed = false;
        vm.RequestClose += (_, _) => closed = true;

        // Act
        vm.ApplyCommand.Execute(null);

        // Assert
        Assert.That(vm.Result, Is.EqualTo(current));
        Assert.That(vm.IncludeSubdirectories, Is.EqualTo(includeSubdirectories));
        Assert.That(closed, Is.True);
    }

    [TestCase(FileSearchType.Description)]
    [TestCase(FileSearchType.Tags)]
    [TestCase(FileSearchType.Face)]
    public void DisablingSubdirectories_UpdatesScopeAndAppliedSnapshot(FileSearchType type)
    {
        // Arrange
        var vm = Create(new FileSearchParameters(type, Query: "cat", ImagePath: @"C:\face.jpg"));
        var notifications = new List<string?>();
        vm.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);
        Assert.That(vm.IncludeSubdirectories, Is.True);

        // Act
        vm.IncludeSubdirectories = false;
        vm.ApplyCommand.Execute(null);

        // Assert
        Assert.That(notifications, Does.Contain(nameof(vm.ScopeText)));
        Assert.That(vm.ScopeText, Does.Contain("current directory only").And.Not.Contain("including subdirectories"));
        Assert.That(vm.Result?.IncludeSubdirectories, Is.False);
        Assert.That(vm.Result?.Summary, Does.Contain("current directory only").And.Not.Contain("including subdirectories"));
    }

    [Test]
    public void ChangingSearchTypes_PreservesSeparateDraftQueries()
    {
        // Arrange
        var vm = Create();
        vm.IncludeSubdirectories = false;
        vm.DescriptionQuery = "a red car";

        // Act
        vm.SelectedSearchType = vm.SearchTypes.Single(option => option.Type == FileSearchType.Tags);
        vm.TagExpression = "NOT @UserRate";
        vm.SelectedSearchType = vm.SearchTypes.Single(option => option.Type == FileSearchType.Description);

        // Assert
        Assert.That(vm.DescriptionQuery, Is.EqualTo("a red car"));
        Assert.That(vm.TagExpression, Is.EqualTo("NOT @UserRate"));
        Assert.That(vm.ApplyCommand.CanExecute(null), Is.True);
        Assert.That(vm.IncludeSubdirectories, Is.False);
    }

    [TestCase(null)]
    [TestCase(-0.1)]
    [TestCase(1.1)]
    public void InvalidRelevance_PreventsApplyingSemanticSearch(double? score)
    {
        // Arrange
        var vm = Create();
        vm.DescriptionQuery = "cat";

        // Act
        vm.ScoreThreshold = (decimal?)score;

        // Assert
        Assert.That(vm.ApplyCommand.CanExecute(null), Is.False);
        Assert.That(vm.ValidationMessage, Does.Contain("between 0 and 1"));
    }

    [Test]
    public void TagSearch_DoesNotRequireRelevance()
    {
        // Arrange
        var vm = Create();
        vm.SelectedSearchType = vm.SearchTypes.Single(option => option.Type == FileSearchType.Tags);
        vm.TagExpression = "(cat OR dog) AND NOT indoors";
        vm.ScoreThreshold = null;

        // Act
        vm.ApplyCommand.Execute(null);

        // Assert
        Assert.That(vm.Result?.Query, Is.EqualTo(vm.TagExpression));
        Assert.That(vm.Result?.Scope, Is.EqualTo(@"C:\photos"));
    }

    [Test]
    public void Cancel_ClosesWithoutChangingAppliedParameters()
    {
        // Arrange
        var current = new FileSearchParameters(FileSearchType.Description, Query: "cat");
        var vm = Create(current);
        vm.DescriptionQuery = "dog";
        vm.IncludeSubdirectories = false;
        var closed = false;
        vm.RequestClose += (_, _) => closed = true;

        // Act
        vm.CancelCommand.Execute(null);

        // Assert
        Assert.That(closed, Is.True);
        Assert.That(vm.Result, Is.Null);
        Assert.That(current.Query, Is.EqualTo("cat"));
        Assert.That(current.IncludeSubdirectories, Is.True);
    }

    [Test]
    public async Task BrowseReferencePhoto_UsesPickerAndPreservesPathOnCancel()
    {
        // Arrange
        var picker = Substitute.For<IPathPicker>();
        var vm = Create(pathPicker: picker);
        picker.PickFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(@"C:\face.jpg"), Task.FromResult<string?>(null));

        // Act
        await vm.BrowseImageCommand.ExecuteAsync(null);
        await vm.BrowseImageCommand.ExecuteAsync(null);

        // Assert
        Assert.That(vm.ImagePath, Is.EqualTo(@"C:\face.jpg"));
        await picker.Received(2).PickFileAsync(
            "Select a photo with the face to find",
            "Images",
            Arg.Is<string[]>(patterns => patterns.Contains("*.jpg") && patterns.Contains("*.webp")),
            Arg.Any<CancellationToken>());
    }

    private static FileSearchDialogViewModel Create(
        FileSearchParameters? current = null,
        bool canFilterByTags = true,
        IPathPicker? pathPicker = null)
    {
        return new FileSearchDialogViewModel(
            current,
            canFilterByTags,
            scope: @"C:\photos",
            allTags: ["cat", "dog"],
            pathPicker: pathPicker ?? Substitute.For<IPathPicker>());
    }
}
