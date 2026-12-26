using Avalonia.Collections;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.MainWindow;
using Markirator.Core;
using Markirator.Core.UseCases.Complex.FilterFilesByTags;
using Markirator.Core.UseCases.FileAttributes.GetAttributeCountsByFileIds;
using Markirator.Core.UseCases.Tools.ImageGrouping;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using System.ComponentModel;
using CoreFile = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests;

[TestFixture]
public class ImageGroupingGridTests
{
    [Test]
    public void ApplyingGroups_ReplacesPreviousSortAndOrdersGroupsNumericallyWithUnmatchedLast()
    {
        // Arrange
        var vm = Create();
        vm.FilesView.SortDescriptions.Add(DataGridSortDescription.FromPath(
            nameof(FileInfoViewModel.Name), ListSortDirection.Descending));
        var groups = Enumerable.Range(1, 12)
            .Select(index => new ImageGroup($"Copies {index}",
                [Image($"z-{index}.jpg"), Image($"a-{index}.jpg")]))
            .ToArray();
        var unmatched = new ImageGroup("No match", [Image("0-unmatched.jpg")]) { IsUngrouped = true };

        // Act
        vm.ApplyPerceptualHashGroups(new([unmatched, .. groups], 25, 0, 0, []));
        var displayedFiles = vm.FilesView.Cast<FileInfoViewModel>().ToArray();

        // Assert
        Assert.That(displayedFiles, Has.Length.EqualTo(25));
        Assert.That(displayedFiles.Select(file => file.GroupName),
            Is.EqualTo(groups.SelectMany(group => new[] { group.Name, group.Name }).Append("No match")));
        Assert.That(displayedFiles.Take(2).Select(file => file.Name), Is.EqualTo(new[] { "a-1.jpg", "z-1.jpg" }));
        Assert.That(vm.FilesView.SortDescriptions.First().PropertyPath, Is.EqualTo(nameof(FileInfoViewModel.GroupOrder)));
        Assert.That(vm.SearchStatus, Does.Contain("Total: 25 image(s)"));
    }

    [Test]
    public void GroupColumnSort_UsesNumericGroupOrderInBothDirections()
    {
        // Arrange
        var vm = Create();
        var groups = Enumerable.Range(1, 12)
            .Select(index => new ImageGroup($"Copies {index}", [Image($"{index}.jpg")]))
            .ToArray();
        vm.ApplyPerceptualHashGroups(new(groups, 12, 0, 0, []));

        // Act
        using (vm.FilesView.DeferRefresh())
        {
            vm.FilesView.SortDescriptions.Clear();
            vm.FilesView.SortDescriptions.Add(DataGridSortDescription.FromPath(
                nameof(FileInfoViewModel.GroupOrder), ListSortDirection.Descending));
        }

        // Assert
        Assert.That(vm.FilesView.Cast<FileInfoViewModel>().Select(file => file.GroupName),
            Is.EqualTo(groups.Reverse().Select(group => group.Name)));
    }

    [Test]
    public void EmptyGrouping_ReplacesOldFilesAndClearsGroupSorting()
    {
        // Arrange
        var vm = Create();
        vm.ApplyPerceptualHashGroups(new([new("Copies 1", [Image("old.jpg")])], 1, 0, 0, []));

        // Act
        vm.ApplyPerceptualHashGroups(new([], 0, 0, 0, []));

        // Assert
        Assert.That(vm.Files, Is.Empty);
        Assert.That(vm.FilesView, Is.Empty);
        Assert.That(vm.HasImageGroups, Is.False);
        Assert.That(vm.FilesView.SortDescriptions, Is.Empty);
        Assert.That(vm.SearchStatus, Does.Contain("no images could be grouped"));
    }

    [Test]
    public async Task LateSearchResult_DoesNotReplaceGroupedFiles()
    {
        // Arrange
        var service = Substitute.For<IMarkiratorService>();
        var pendingSearch = new TaskCompletionSource<CoreFile[]>();
        service.FilterFilesByTags(Arg.Any<FilterFilesByTags_Params>(), Arg.Any<CancellationToken>())
            .Returns(pendingSearch.Task);
        var vm = Create(service);
        vm.SelectedGallery = new GalleryNodeViewModel("Images", @"C:\images", true, Guid.NewGuid());
        vm.SearchQuery = "cat";
        var searching = vm.FilterByTagsCommand.ExecuteAsync(null);

        // Act
        vm.ApplyPerceptualHashGroups(new([new("Copies 1", [Image("grouped.jpg")])], 1, 0, 0, []));
        pendingSearch.SetResult([Image("late-search.jpg")]);
        await searching;

        // Assert
        Assert.That(vm.Files.Single().Name, Is.EqualTo("grouped.jpg"));
        Assert.That(vm.HasImageGroups, Is.True);
        Assert.That(vm.IsSearching, Is.False);
        Assert.That(vm.SearchStatus, Does.StartWith("pHash:"));
    }

    [Test]
    public void RegularFile_HasNoGroupMetadata()
    {
        // Arrange
        var file = Image("regular.jpg");

        // Act
        var vm = new FileInfoViewModel(file);

        // Assert
        Assert.That(vm.GroupName, Is.Empty);
        Assert.That(vm.GroupDetails, Is.Empty);
    }

    private static CoreFile Image(string path) => CoreFile.Build(null, Guid.NewGuid(), path);

    private static MainWindowViewModel Create(IMarkiratorService? service = null)
    {
        service ??= Substitute.For<IMarkiratorService>();
        service.GetAttributeCountsByFileIds(Arg.Any<GetAttributeCountsByFileIds_Params>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new Dictionary<Guid, int>()));

        return new MainWindowViewModel(
            service,
            new ConfigurationBuilder().Build())
        {
            IsPreviewVisible = false
        };
    }
}
