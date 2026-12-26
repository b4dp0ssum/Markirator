using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.ViewModels.Tagging;
using Markirator.App.Views;
using Markirator.App.Views.Controls;
using Markirator.Core;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public class LlmDescribeDialogTests
{
    [AvaloniaTest]
    [TestCase("QDRANT", 1000, false)]
    [TestCase("QDRANT", 440, false)]
    [TestCase("REINDEX", 1000, false)]
    [TestCase("REINDEX", 440, false)]
    [TestCase("REINDEX", 1000, true)]
    [TestCase("REINDEX", 440, true)]
    public void StatusButtonVisibility_LeavesRowAndTextLayoutUnchanged(
        string buttonLabel,
        int windowWidth,
        bool longStatus)
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var viewModel = new LlmDescribeDialogViewModel(Substitute.For<IMarkiratorService>(), configuration)
        {
            IsQdrantRunning = buttonLabel == "REINDEX",
            OutdatedDescriptions = 1,
            EmbeddingsStatus = longStatus
                ? "12345 description(s) use an outdated embedding schema"
                : "Up to date"
        };
        var dialog = new LlmDescribeDialog(viewModel);
        var state = new DialogOverlayViewModel();
        var host = new DialogOverlayHost { DataContext = state };
        var root = new Border { Child = host };
        root.Styles.Add(new FluentTheme());
        root.Styles.Add(new StyleInclude(new Uri("avares://Markirator.Tests/"))
        {
            Source = new Uri("avares://Markirator.App/AppTheme.axaml")
        });
        root.Resources["BaseFontFamily"] = FontFamily.Default;
        root.Resources["BoldFontFamily"] = FontFamily.Default;
        var window = new Window { Content = root, Width = windowWidth, Height = 600 };
        window.Show();
        _ = state.ShowAsync(dialog);

        try
        {
            window.UpdateLayout();
            var form = (Grid)dialog.Content!;
            var rows = form.Children.OfType<Grid>().ToArray();
            var fields = rows.SelectMany(row => row.Children.OfType<TextBlock>()).ToArray();
            var button = rows
                .SelectMany(row => row.Children.OfType<IconButton>())
                .Single(control => control.Label == buttonLabel);
            var originalRowBounds = rows.Select(row => row.Bounds).ToArray();
            var originalFieldBounds = fields.Select(field => field.Bounds).ToArray();
            var originalDialogBounds = dialog.Bounds;
            Assert.That(button.IsVisible, Is.True);

            // Act
            if (buttonLabel == "QDRANT")
                viewModel.IsQdrantRunning = true;
            else
                viewModel.OutdatedDescriptions = 0;

            window.UpdateLayout();

            // Assert
            Assert.That(button.IsVisible, Is.False);
            Assert.That(rows.Select(row => row.Bounds), Is.EqualTo(originalRowBounds));
            Assert.That(fields.Select(field => field.Bounds), Is.EqualTo(originalFieldBounds));
            Assert.That(dialog.Bounds, Is.EqualTo(originalDialogBounds));

            // Act
            if (buttonLabel == "QDRANT")
                viewModel.IsQdrantRunning = false;
            else
                viewModel.OutdatedDescriptions = 1;

            window.UpdateLayout();

            // Assert
            Assert.That(button.IsVisible, Is.True);
            Assert.That(rows.Select(row => row.Bounds), Is.EqualTo(originalRowBounds));
            Assert.That(fields.Select(field => field.Bounds), Is.EqualTo(originalFieldBounds));
            Assert.That(dialog.Bounds, Is.EqualTo(originalDialogBounds));
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }
}
