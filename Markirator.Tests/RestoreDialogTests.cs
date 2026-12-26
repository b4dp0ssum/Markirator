using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.NUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.ViewModels.Files;
using Markirator.App.Views;
using Markirator.App.Views.Controls;
using Markirator.Core;
using Markirator.Core.UseCases.Complex.FindRestoreMatches;
using Markirator.Core.UseCases.Tools.Targets;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public sealed class RestoreDialogTests
{
    [AvaloniaTest]
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void MatchesTable_ShowsColumnsAndEditorsForAvailableSources(int candidateCount)
    {
        // Arrange
        var dialog = CreateDialog(candidateCount);
        var viewModel = (RestoreDialogViewModel)dialog.DataContext!;
        var match = viewModel.Matches.Single();
        var window = ShowDialog(dialog);

        try
        {
            // Act
            window.UpdateLayout();
            var table = dialog.GetVisualDescendants().OfType<DataGrid>().Single();
            var source = table.GetVisualDescendants().OfType<ComboBox>().Single();
            var skip = table.GetVisualDescendants().OfType<CheckBox>().Single();
            var row = table.GetVisualDescendants().OfType<DataGridRow>().Single();

            // Assert
            Assert.That(table.ItemsSource, Is.SameAs(viewModel.Matches));
            Assert.That(table.Columns.Select(column => column.Header),
                Is.EqualTo(new[] { "Target file", "Status", "Source file", "Skip" }));
            Assert.That(table.IsReadOnly, Is.True);
            Assert.That(table.CanUserResizeColumns, Is.True);
            Assert.That(table.CanUserSortColumns, Is.False);
            Assert.That(table.Columns[2].ActualWidth, Is.GreaterThanOrEqualTo(240));
            Assert.That(table.Columns[3].ActualWidth, Is.GreaterThanOrEqualTo(72));
            Assert.That(row.Bounds.Height, Is.EqualTo(52));
            Assert.That(source.IsEffectivelyVisible, Is.EqualTo(candidateCount > 0));
            Assert.That(skip.IsEffectivelyVisible, Is.EqualTo(candidateCount > 0));
            Assert.That(source.ItemsSource, Is.SameAs(match.Candidates));
            Assert.That(source.SelectedItem, Is.SameAs(match.SelectedSource));
            Assert.That(match.SelectedSource, Is.EqualTo(candidateCount == 1 ? match.Candidates[0] : null));
            Assert.That(table.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text == match.TargetPath && Equals(ToolTip.GetTip(text), match.TargetPath)), Is.True);

            if (candidateCount > 0)
            {
                Assert.That(source.Bounds.Height, Is.EqualTo(48));
                Assert.That(source.Bounds.Height, Is.LessThan(row.Bounds.Height));
            }

            if (candidateCount == 1)
            {
                var sourceDetails = source.GetVisualDescendants()
                    .OfType<StackPanel>()
                    .Single(panel => Equals(ToolTip.GetTip(panel), match.SelectedSource!.Attributes));

                foreach (var text in sourceDetails.Children.OfType<TextBlock>())
                {
                    var origin = text.TranslatePoint(default, source)!.Value;
                    Assert.That(origin.Y, Is.GreaterThanOrEqualTo(0));
                    Assert.That(origin.Y + text.Bounds.Height, Is.LessThanOrEqualTo(source.Bounds.Height));
                }
            }
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    [AvaloniaTest]
    [TestCase(1000)]
    [TestCase(700)]
    public void MatchesTable_ReachesDialogSidesWithoutSideBordersAndKeepsOtherRowsInset(int windowWidth)
    {
        // Arrange
        var dialog = CreateDialog(candidateCount: 1);
        var window = ShowDialog(dialog);

        try
        {
            // Act
            window.Width = windowWidth;
            window.UpdateLayout();
            var table = dialog.GetVisualDescendants().OfType<DataGrid>().Single();
            var form = (Grid)dialog.Content!;
            var origin = table.TranslatePoint(default, dialog)!.Value;

            // Assert
            Assert.That(origin.X, Is.EqualTo(0).Within(0.01));
            Assert.That(table.Bounds.Width, Is.EqualTo(dialog.Bounds.Width).Within(0.01));
            Assert.That(table.BorderThickness, Is.EqualTo(new Thickness(0, 1, 0, 0)));
            Assert.That(table.GridLinesVisibility, Is.EqualTo(DataGridGridLinesVisibility.All));

            foreach (var row in form.Children.OfType<Grid>().Where(row => row.IsVisible))
            {
                var rowOrigin = row.TranslatePoint(default, dialog)!.Value;
                Assert.That(rowOrigin.X, Is.EqualTo(16).Within(0.01));
                Assert.That(rowOrigin.X + row.Bounds.Width, Is.EqualTo(dialog.Bounds.Width - 16).Within(0.01));
            }
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    [AvaloniaTest]
    [TestCase(false)]
    [TestCase(true)]
    public void StatusBar_StaysAtBottomAndShowsStatusAndProcessingProgress(bool hasErrors)
    {
        // Arrange
        var dialog = CreateDialog(candidateCount: 1);
        var viewModel = (RestoreDialogViewModel)dialog.DataContext!;
        viewModel.Errors = hasErrors ? "An unavailable file was skipped." : "";
        var window = ShowDialog(dialog);

        try
        {
            // Act
            window.UpdateLayout();
            var statusBar = dialog.FindControl<Border>("RestoreStatusBar")!;
            var statusText = dialog.FindControl<TextBlock>("RestoreStatusText")!;
            var progress = statusBar.GetVisualDescendants().OfType<ProgressBar>().Single();
            var table = dialog.GetVisualDescendants().OfType<DataGrid>().Single();
            var origin = statusBar.TranslatePoint(default, dialog)!.Value;

            // Assert
            Assert.That(statusBar.Classes, Does.Contain("status-bar"));
            Assert.That(statusBar.Classes, Does.Contain("main-status-bar"));
            Assert.That(origin.X, Is.Zero);
            Assert.That(statusBar.Bounds.Width, Is.EqualTo(dialog.Bounds.Width).Within(0.01));
            Assert.That(origin.Y + statusBar.Bounds.Height, Is.EqualTo(dialog.Bounds.Height).Within(0.01));
            Assert.That(statusBar.Bounds.Height, Is.EqualTo(24));
            Assert.That(statusBar.BorderThickness, Is.EqualTo(new Thickness(0, 1, 0, 0)));
            Assert.That(((ISolidColorBrush)statusBar.Background!).Color, Is.EqualTo(Color.Parse("#282828")));
            Assert.That(statusText.Text, Is.EqualTo(viewModel.Status));
            Assert.That(ToolTip.GetTip(statusText), Is.EqualTo(viewModel.Status));
            Assert.That(statusText.TextTrimming, Is.EqualTo(TextTrimming.CharacterEllipsis));
            Assert.That(statusText.TextWrapping, Is.EqualTo(TextWrapping.NoWrap));
            Assert.That(progress.IsEffectivelyVisible, Is.False);

            if (!hasErrors)
            {
                var tableOrigin = table.TranslatePoint(default, dialog)!.Value;
                Assert.That(tableOrigin.Y + table.Bounds.Height, Is.EqualTo(origin.Y).Within(0.01));
                Assert.That(table.BorderThickness.Bottom, Is.Zero);
            }

            // Act
            viewModel.Status = "Computing hashes and looking for matching files...";
            viewModel.IsBusy = true;
            window.UpdateLayout();

            // Assert
            Assert.That(statusText.Text, Is.EqualTo(viewModel.Status));
            Assert.That(ToolTip.GetTip(statusText), Is.EqualTo(viewModel.Status));
            Assert.That(statusBar.IsEffectivelyEnabled, Is.True);
            Assert.That(statusBar.Bounds.Height, Is.EqualTo(24));
            Assert.That(progress.IsEffectivelyVisible, Is.True);
            Assert.That(progress.IsIndeterminate, Is.True);
            Assert.That(progress.Bounds.Size, Is.EqualTo(new Size(80, 4)));
            Assert.That(table.IsEffectivelyEnabled, Is.False);

            // Act
            viewModel.IsBusy = false;
            window.UpdateLayout();

            // Assert
            Assert.That(progress.IsEffectivelyVisible, Is.False);
            Assert.That(statusBar.Bounds.Height, Is.EqualTo(24));
        }
        finally
        {
            viewModel.IsBusy = false;
            dialog.Close();
            window.Close();
        }
    }

    [AvaloniaTest]
    public void InlineEditors_UpdateSourceAndSkipInBothDirections()
    {
        // Arrange
        var dialog = CreateDialog(candidateCount: 2);
        var viewModel = (RestoreDialogViewModel)dialog.DataContext!;
        var match = viewModel.Matches.Single();
        var window = ShowDialog(dialog);

        try
        {
            window.UpdateLayout();
            var table = dialog.GetVisualDescendants().OfType<DataGrid>().Single();
            var source = table.GetVisualDescendants().OfType<ComboBox>().Single();
            var skip = table.GetVisualDescendants().OfType<CheckBox>().Single();

            // Act
            source.SelectedItem = match.Candidates[1];
            skip.IsChecked = true;
            window.UpdateLayout();

            // Assert
            Assert.That(match.SelectedSource, Is.SameAs(match.Candidates[1]));
            Assert.That(match.Skip, Is.True);
            Assert.That(source.GetVisualDescendants().OfType<StackPanel>()
                .Any(panel => Equals(ToolTip.GetTip(panel), match.Candidates[1].Attributes)), Is.True);

            // Act
            match.SelectedSource = match.Candidates[0];
            match.Skip = false;
            window.UpdateLayout();

            // Assert
            Assert.That(source.SelectedItem, Is.SameAs(match.Candidates[0]));
            Assert.That(skip.IsChecked, Is.False);
            Assert.That(source.GetVisualDescendants().OfType<StackPanel>()
                .Any(panel => Equals(ToolTip.GetTip(panel), match.Candidates[0].Attributes)), Is.True);
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    [AvaloniaTest]
    [TestCase("idle", "#D65D0E")]
    [TestCase("hover", "#D65D0E")]
    [TestCase("focus", "#D65D0E")]
    [TestCase("pressed", "#D65D0E")]
    [TestCase("disabled", "#686868")]
    public void SourcePlaceholder_UsesMutedOrangeUnlessDisabled(string state, string expectedColor)
    {
        // Arrange
        var dialog = CreateDialog(candidateCount: 2);
        var window = ShowDialog(dialog);

        try
        {
            window.UpdateLayout();
            var table = dialog.GetVisualDescendants().OfType<DataGrid>().Single();
            var source = table.GetVisualDescendants().OfType<ComboBox>().Single();

            // Act
            ((IPseudoClasses)source.Classes).Set(":pointerover", state != "idle");
            ((IPseudoClasses)source.Classes).Set(":focus", state is "focus" or "pressed");
            ((IPseudoClasses)source.Classes).Set(":focus-visible", state == "focus");
            ((IPseudoClasses)source.Classes).Set(":pressed", state == "pressed");
            table.IsEnabled = state != "disabled";
            window.UpdateLayout();
            var placeholder = source.GetVisualDescendants()
                .OfType<TextBlock>()
                .Single(text => text.Name == "PlaceholderTextBlock");

            // Assert
            Assert.That(placeholder.IsEffectivelyVisible, Is.True);
            Assert.That(placeholder.Foreground, Is.InstanceOf<ISolidColorBrush>());
            Assert.That(((ISolidColorBrush)placeholder.Foreground!).Color, Is.EqualTo(Color.Parse(expectedColor)));
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    [AvaloniaTest]
    [TestCase(false)]
    [TestCase(true)]
    public void HeaderHelp_ShowsRestoreNotesWithoutBodyRowAndRemainsAvailableWhileBusy(bool isBusy)
    {
        // Arrange
        var dialog = CreateDialog(candidateCount: 1);
        var viewModel = (RestoreDialogViewModel)dialog.DataContext!;
        var window = ShowDialog(dialog);

        try
        {
            // Act
            viewModel.IsBusy = isBusy;
            window.UpdateLayout();
            var host = window.GetVisualDescendants().OfType<DialogOverlayHost>().Single();
            var help = host.FindControl<Button>("HelpButton")!;
            var form = (Grid)dialog.Content!;
            var table = dialog.GetVisualDescendants().OfType<DataGrid>().Single();

            // Assert
            Assert.That(help.IsEffectivelyVisible, Is.True);
            Assert.That(help.IsEffectivelyEnabled, Is.True);
            Assert.That(help.Classes, Does.Contain("icon-action"));
            Assert.That(((TextBlock)help.Content!).Text, Is.EqualTo(""));
            Assert.That(ToolTip.GetTip(help), Is.TypeOf<TextBlock>());
            Assert.That(dialog.HelpText, Does.Contain("Matches use SHA-256."));
            Assert.That(dialog.HelpText, Does.Contain("Existing attributes are kept; missing name/value pairs are added."));
            Assert.That(dialog.HelpText, Does.Contain("Missing files kept by Soft reindexing can be sources."));
            Assert.That(dialog.HelpText, Does.Contain("Directories include subdirectories."));
            Assert.That(dialog.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text?.Contains("Matches use SHA-256") == true), Is.False);
            Assert.That(form.RowDefinitions, Has.Count.EqualTo(4));
            Assert.That(Grid.GetRow(table), Is.EqualTo(1));
        }
        finally
        {
            viewModel.IsBusy = false;
            dialog.Close();
            window.Close();
        }
    }

    private static RestoreDialog CreateDialog(int candidateCount)
    {
        var candidates = Enumerable.Range(1, candidateCount)
            .Select(index => new RestoreCandidate(
                Guid.NewGuid(),
                $@"C:\Archive{index}\image.jpg",
                $"Archive {index}",
                index,
                $"Tag = source{index}"))
            .ToArray();
        var dialog = new RestoreDialog(
            Substitute.For<IMarkiratorService>(),
            new Targets(null, null, null),
            [new RestoreScope()]);
        var viewModel = (RestoreDialogViewModel)dialog.DataContext!;
        viewModel.Matches.Add(new RestoreMatchViewModel(
            new RestoreMatch(Guid.NewGuid(), @"C:\Photos\image.jpg", candidates)));

        return dialog;
    }

    private static Window ShowDialog(RestoreDialog dialog)
    {
        var state = new DialogOverlayViewModel();
        var root = new Border { Child = new DialogOverlayHost { DataContext = state } };
        root.Styles.Add(new FluentTheme());
        root.Styles.Add(new StyleInclude(new Uri("avares://Markirator.Tests/"))
        {
            Source = new Uri("avares://Markirator.App/AppTheme.axaml")
        });
        var gridTheme = new StyleInclude(new Uri("avares://Markirator.Tests/"))
        {
            Source = new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml")
        };
        ((Avalonia.Styling.Styles)gridTheme.Loaded!).Resources["SystemControlTransparentBrush"] = Brushes.Transparent;
        root.Styles.Add(gridTheme);
        root.Resources["BaseFontFamily"] = FontFamily.Default;
        root.Resources["BoldFontFamily"] = FontFamily.Default;
        var window = new Window { Content = root, Width = 1000, Height = 800 };
        window.Show();
        _ = state.ShowAsync(dialog);

        return window;
    }
}
