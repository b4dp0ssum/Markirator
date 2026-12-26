using Avalonia.Controls;
using Avalonia.LogicalTree;
using Markirator.App.Services;
using Markirator.App.ViewModels.Search;
using Markirator.App.Views;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public class FileSearchDialogTests
{
    [Test]
    public void IncludeSubdirectories_BindsCheckboxToSearchDraft()
    {
        // Arrange
        var vm = new FileSearchDialogViewModel(
            current: null,
            canFilterByTags: true,
            scope: @"C:\photos",
            allTags: [],
            pathPicker: Substitute.For<IPathPicker>());
        var dialog = new FileSearchDialog(vm);
        var checkbox = dialog.GetLogicalDescendants().OfType<CheckBox>().Single();
        Assert.That(checkbox.IsChecked, Is.True);

        // Act
        checkbox.IsChecked = false;

        // Assert
        Assert.That(checkbox.Content, Is.EqualTo("Include subdirectories"));
        Assert.That(vm.IncludeSubdirectories, Is.False);
    }

    [Test]
    public void ValidSearch_CollapsesValidationRowAndRestoresItWhenInvalid()
    {
        // Arrange
        var vm = new FileSearchDialogViewModel(
            current: null,
            canFilterByTags: true,
            scope: @"C:\photos",
            allTags: [],
            pathPicker: Substitute.For<IPathPicker>());
        var dialog = new FileSearchDialog(vm);
        var validationRow = dialog.FindControl<Grid>("ValidationRow")!;

        // Act
        vm.DescriptionQuery = "A red car";

        // Assert
        Assert.That(validationRow.IsVisible, Is.False);

        // Act
        vm.DescriptionQuery = string.Empty;

        // Assert
        Assert.That(validationRow.IsVisible, Is.True);
    }

    [Test]
    public void MinimumRelevance_ReservesEnoughWidthForValueAndSpinnerButtons()
    {
        // Arrange
        var dialog = new FileSearchDialog();

        // Act
        var relevance = dialog.GetLogicalDescendants().OfType<NumericUpDown>().Single();

        // Assert
        Assert.That(relevance.Width, Is.EqualTo(160));
    }

    [Test]
    public void TagAutocomplete_PreservesOperatorsAndQuotesSuggestedTag()
    {
        // Arrange
        var vm = new FileSearchDialogViewModel(
            current: null,
            canFilterByTags: true,
            scope: @"C:\photos",
            allTags: ["cat", "dog"],
            pathPicker: Substitute.For<IPathPicker>());
        var dialog = new FileSearchDialog(vm);
        var box = dialog.FindControl<AutoCompleteBox>("TagQueryBox")!;

        // Act
        var matches = box.ItemFilter!("cat OR do", "dog");
        var replacement = box.TextSelector!("cat OR do", "dog");
        var quoted = box.TextSelector!("NOT ", "cat,dog");

        // Assert
        Assert.That(matches, Is.True);
        Assert.That(replacement, Is.EqualTo("cat OR \"dog\""));
        Assert.That(quoted, Is.EqualTo("NOT \"cat,dog\""));
        Assert.That(box.ItemFilter!("cat OR ", "dog"), Is.False);
        Assert.That(box.ItemFilter!("cat OR do", "cat"), Is.False);
    }
}
