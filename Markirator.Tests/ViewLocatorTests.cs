using Avalonia.Controls;
using Markirator.App;
using Markirator.App.ViewModels;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Sets;
using Markirator.App.ViewModels.Tagging;
using Markirator.App.Views;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public class ViewLocatorTests
{
    private static IEnumerable<TestCaseData> GroupedViewModels()
    {
        yield return new TestCaseData(
            new AddAttributesDialogViewModel(fileCount: 2),
            typeof(AddAttributesDialog));
        yield return new TestCaseData(
            new ConfirmDialogViewModel(Substitute.For<ICloseable>(), message: "Confirm"),
            typeof(ConfirmDialog));
        yield return new TestCaseData(
            new SetEditorDialogViewModel(Substitute.For<ICloseable>(), title: "Create set"),
            typeof(SetEditorDialog));
        yield return new TestCaseData(
            new TaggingHotkeysDialogViewModel(new ConfigurationBuilder().Build()),
            typeof(TaggingHotkeysDialog));
    }

    [TestCaseSource(nameof(GroupedViewModels))]
    public void GroupedViewModel_BuildsMatchingView(ViewModelBase viewModel, Type expectedViewType)
    {
        // Arrange
        var locator = new ViewLocator();

        // Act
        var view = locator.Build(viewModel);

        // Assert
        Assert.That(view, Is.TypeOf(expectedViewType));
        Assert.That(locator.Match(viewModel), Is.True);
    }

    [Test]
    public void NullViewModel_ReturnsNull()
    {
        // Arrange
        var locator = new ViewLocator();

        // Act
        var view = locator.Build(param: null);

        // Assert
        Assert.That(view, Is.Null);
        Assert.That(locator.Match(data: null), Is.False);
    }

    [Test]
    public void MissingView_ReturnsDiagnosticText()
    {
        // Arrange
        var locator = new ViewLocator();
        var viewModel = new AttributeInputViewModel();

        // Act
        var view = locator.Build(viewModel);

        // Assert
        Assert.That(view, Is.TypeOf<TextBlock>());
        Assert.That(((TextBlock)view!).Text, Is.EqualTo("Not Found: Markirator.App.Views.AttributeInput"));
    }

    [Test]
    public void NonViewModel_DoesNotMatch()
    {
        // Arrange
        var locator = new ViewLocator();

        // Act
        var matches = locator.Match(new object());

        // Assert
        Assert.That(matches, Is.False);
    }
}
