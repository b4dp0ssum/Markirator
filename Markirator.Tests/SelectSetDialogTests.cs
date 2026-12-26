using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.ViewModels.Sets;
using Markirator.App.Views;
using Markirator.App.Views.Controls;

namespace Markirator.Tests;

[TestFixture]
public class SelectSetDialogTests
{
    [Test]
    public void HeaderActions_UseCheckmarkAndPreserveCommands()
    {
        // Arrange
        var dialog = new SelectSetDialog([]);
        var viewModel = (SelectSetDialogViewModel)dialog.DataContext!;

        // Act
        var actions = (DialogActions)dialog.HeaderActions!;
        var add = actions.FindControl<Button>("PrimaryButton")!;
        var cancel = actions.FindControl<Button>("CloseButton")!;

        // Assert
        Assert.That(((TextBlock)add.Content!).Text, Is.EqualTo(""));
        Assert.That(ToolTip.GetTip(add), Is.EqualTo("ADD"));
        Assert.That(add.Command, Is.SameAs(viewModel.AddCommand));
        Assert.That(cancel.Command, Is.SameAs(viewModel.CancelCommand));
    }

    [AvaloniaTest]
    public void OpenDialog_TableFillsContentWithoutBorderHeadersOrNote()
    {
        // Arrange
        var dialog = new SelectSetDialog([]);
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
        var window = new Window { Content = root, Width = 1000, Height = 600 };
        window.Show();
        _ = state.ShowAsync(dialog);

        try
        {
            // Act
            window.UpdateLayout();
            var table = dialog.GetVisualDescendants().OfType<DataGrid>().Single();
            var form = (Grid)dialog.Content!;

            // Assert
            Assert.That(form.Children, Has.Count.EqualTo(1));
            Assert.That(form.Margin, Is.EqualTo(new Thickness(0)));
            Assert.That(table.BorderThickness, Is.EqualTo(new Thickness(0)));
            Assert.That(table.HeadersVisibility, Is.EqualTo(DataGridHeadersVisibility.None));
            Assert.That(table.GridLinesVisibility, Is.EqualTo(DataGridGridLinesVisibility.All));
            Assert.That(table.TranslatePoint(default, dialog), Is.EqualTo(default(Point)));
            Assert.That(table.Bounds.Size, Is.EqualTo(dialog.Bounds.Size));
            Assert.That(form.GetLogicalDescendants().OfType<TextBlock>(), Is.Empty);
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }
}
