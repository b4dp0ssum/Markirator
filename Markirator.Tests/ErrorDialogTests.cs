using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.NUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Markirator.App.ViewModels;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.Views;
using Markirator.App.Views.Controls;
using Markirator.Core.Reports;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public class ErrorDialogTests
{
    [TestCase(false)]
    [TestCase(true)]
    public void ReportMode_PreservesCompleteLogWithoutStackTrace(bool emptyReport)
    {
        // Arrange
        var report = emptyReport ? new Report([]) : CreateReport();
        var window = Substitute.For<ICloseable>();

        // Act
        var viewModel = new ErrorDialogViewModel(window, report);

        // Assert
        Assert.That(viewModel.Title, Is.EqualTo("Processing Results"));
        Assert.That(viewModel.Message, Is.EqualTo(report.Print()));
        Assert.That(viewModel.Details, Is.Empty);
        Assert.That(viewModel.IsReport, Is.True);
        Assert.That(viewModel.ShowDetails, Is.False);
        Assert.That(viewModel.DialogWidth, Is.EqualTo(680));
        Assert.That(viewModel.DialogHeight, Is.EqualTo(480));
        Assert.That(viewModel.MessageRowSpan, Is.EqualTo(3));
        Assert.That(viewModel.MessageMaxHeight, Is.EqualTo(double.PositiveInfinity));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void MessageMode_PreservesErrorAndWarningLayout(bool isWarning)
    {
        // Arrange
        var window = Substitute.For<ICloseable>();

        // Act
        var viewModel = new ErrorDialogViewModel(window, "Message", "Details", isWarning);

        // Assert
        Assert.That(viewModel.Title, Is.EqualTo(isWarning ? "Qdrant unavailable" : "Error"));
        Assert.That(viewModel.Message, Is.EqualTo("Message"));
        Assert.That(viewModel.Details, Is.EqualTo("Details"));
        Assert.That(viewModel.IsReport, Is.False);
        Assert.That(viewModel.ShowDetails, Is.EqualTo(!isWarning));
        Assert.That(viewModel.DialogWidth, Is.EqualTo(isWarning ? 480 : 680));
        Assert.That(viewModel.DialogHeight, Is.EqualTo(isWarning ? 300 : 480));
        Assert.That(viewModel.MessageRowSpan, Is.EqualTo(isWarning ? 3 : 1));
        Assert.That(viewModel.MessageMaxHeight, Is.EqualTo(isWarning ? double.PositiveInfinity : 180));
    }

    [Test]
    public void ReportCloseCommand_ClosesDialog()
    {
        // Arrange
        var window = Substitute.For<ICloseable>();
        var viewModel = new ErrorDialogViewModel(window, CreateReport());

        // Act
        viewModel.CloseCommand.Execute(null);

        // Assert
        window.Received(1).Close();
    }

    [AvaloniaTest]
    [TestCase("error")]
    [TestCase("warning")]
    [TestCase("report")]
    public void OpenDialog_UsesExpectedTextLayoutAndHeaderCloseAction(string mode)
    {
        // Arrange
        var report = CreateReport();
        var longText = new string('x', 200);
        var dialog = mode == "report"
            ? new ErrorDialog(report)
            : new ErrorDialog(longText, longText, isWarning: mode == "warning");
        var viewModel = (ErrorDialogViewModel)dialog.DataContext!;
        var state = new DialogOverlayViewModel();
        var root = new Border { Child = new DialogOverlayHost { DataContext = state } };
        root.Styles.Add(new FluentTheme());
        root.Styles.Add(new StyleInclude(new Uri("avares://Markirator.Tests/"))
        {
            Source = new Uri("avares://Markirator.App/AppTheme.axaml")
        });
        root.Resources["BaseFontFamily"] = FontFamily.Default;
        root.Resources["BoldFontFamily"] = FontFamily.Default;
        var window = new Window { Content = root, Width = 1000, Height = 700 };
        var shown = state.ShowAsync(dialog);
        window.Show();

        try
        {
            // Act
            window.UpdateLayout();
            var message = dialog.GetVisualDescendants()
                .OfType<TextBox>()
                .Single(textBox => textBox.Classes.Contains("dialog-message"));
            var visibleInputs = dialog.GetVisualDescendants()
                .OfType<TextBox>()
                .Where(textBox => textBox.IsEffectivelyVisible)
                .ToArray();
            var actions = (DialogActions)dialog.HeaderActions!;
            var close = actions.FindControl<Button>("CloseButton")!;

            // Assert
            Assert.That(dialog.Title, Is.EqualTo(viewModel.Title));
            Assert.That(message.Text, Is.EqualTo(viewModel.Message));
            Assert.That(message.Classes.Contains("processing-report"), Is.EqualTo(mode == "report"));
            Assert.That(visibleInputs, Has.Length.EqualTo(mode == "error" ? 2 : 1));
            Assert.That(((Grid)dialog.Content!).Margin, Is.EqualTo(new Thickness(8)));
            Assert.That(close.Command, Is.SameAs(viewModel.CloseCommand));
            foreach (var input in visibleInputs)
            {
                Assert.That(input.IsReadOnly, Is.True);
                Assert.That(input.BorderThickness, Is.EqualTo(new Thickness(0)));
                Assert.That(input.Padding, Is.EqualTo(new Thickness(4, 2)));
                Assert.That(input.TextWrapping, Is.EqualTo(TextWrapping.Wrap));
                Assert.That(ScrollViewer.GetHorizontalScrollBarVisibility(input), Is.EqualTo(ScrollBarVisibility.Disabled));
                var scroll = input.GetVisualDescendants().OfType<ScrollViewer>().Single();
                Assert.That(scroll.Extent.Width, Is.LessThanOrEqualTo(scroll.Viewport.Width + 1));
            }

            if (mode == "report")
            {
                Assert.That(message.Text, Is.EqualTo(report.Print()));
                Assert.That(message.Bounds.Height, Is.GreaterThan(180));
                Assert.That(ScrollViewer.GetVerticalScrollBarVisibility(message), Is.EqualTo(ScrollBarVisibility.Auto));
                var scroll = message.GetVisualDescendants().OfType<ScrollViewer>().Single();
                Assert.That(scroll.Extent.Height, Is.GreaterThan(scroll.Viewport.Height));
            }

            // Act
            close.Command!.Execute(null);

            // Assert
            Assert.That(shown.IsCompletedSuccessfully, Is.True);
            Assert.That(state.IsOpen, Is.False);
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    private static Report CreateReport()
    {
        var records = Enumerable.Range(1, 100)
            .Select(index => new ReportRecord(
                (ReportLevel)(index % 3),
                $"File {index}: {new string('x', 200)}"))
            .ToArray();

        return new Report(records);
    }
}
