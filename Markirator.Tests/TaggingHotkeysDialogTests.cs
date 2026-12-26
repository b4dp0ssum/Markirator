using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.ViewModels.Tagging;
using Markirator.App.Views;
using Markirator.App.Views.Controls;
using Microsoft.Extensions.Configuration;

namespace Markirator.Tests;

[TestFixture]
public class TaggingHotkeysDialogTests
{
    [Test]
    public void HeaderActions_UseIconsAndBindToCurrentViewModel()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var viewModel = new TaggingHotkeysDialogViewModel(configuration);
        var dialog = new TaggingHotkeysDialog(viewModel);

        // Act
        var actions = (DialogActions)dialog.HeaderActions!;
        var save = actions.FindControl<Button>("PrimaryButton")!;
        var cancel = actions.FindControl<Button>("CloseButton")!;

        // Assert
        Assert.That(((TextBlock)save.Content!).Text, Is.EqualTo(""));
        Assert.That(((TextBlock)cancel.Content!).Text, Is.EqualTo(""));
        var buttons = ((StackPanel)actions.Content!).Children.OfType<Button>().ToArray();
        Assert.That(buttons, Is.EqualTo(new[] { save, cancel }));
        Assert.That(AutomationProperties.GetName((Button)dialog.HeaderContent!), Is.EqualTo("Add shortcut"));
        Assert.That(save.Command, Is.SameAs(viewModel.SaveCommand));
        Assert.That(cancel.Command, Is.SameAs(viewModel.CancelCommand));
        Assert.That(ToolTip.GetTip(save), Is.EqualTo("Save"));
        Assert.That(ToolTip.GetTip(cancel), Is.EqualTo("Cancel"));
        Assert.That(save.Classes, Does.Contain("icon-action"));
        Assert.That(cancel.Classes, Does.Contain("icon-action"));
        Assert.That(dialog.GetLogicalDescendants().OfType<DialogActions>(), Is.Empty);

        // Act
        var nextViewModel = new TaggingHotkeysDialogViewModel(configuration);
        dialog.DataContext = nextViewModel;

        // Assert
        Assert.That(save.Command, Is.SameAs(nextViewModel.SaveCommand));
        Assert.That(cancel.Command, Is.SameAs(nextViewModel.CancelCommand));
    }

    [AvaloniaTest]
    [TestCase(1000, false)]
    [TestCase(1000, true)]
    [TestCase(560, false)]
    [TestCase(560, true)]
    public void OpenDialog_OuterColumnsKeepUsableWidths(int windowWidth, bool hasHotkeys)
    {
        // Arrange
        var configuration = new ConfigurationBuilder().Build();
        var viewModel = new TaggingHotkeysDialogViewModel(configuration);
        if (hasHotkeys)
            viewModel.AddCommand.Execute(null);

        var dialog = new TaggingHotkeysDialog(viewModel);
        var window = CreateWindow(dialog, windowWidth);

        try
        {
            // Act
            window.UpdateLayout();
            var table = dialog.GetVisualDescendants().OfType<DataGrid>().Single();

            // Assert
            Assert.That(table.Columns[0].ActualWidth, Is.GreaterThanOrEqualTo(180));
            Assert.That(table.Columns[3].ActualWidth, Is.GreaterThanOrEqualTo(40));
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    [AvaloniaTest]
    public void HeaderPlusAndTrashButtons_AddAndRemoveShortcuts()
    {
        // Arrange
        var configuration = new ConfigurationBuilder().Build();
        var viewModel = new TaggingHotkeysDialogViewModel(configuration);
        var dialog = new TaggingHotkeysDialog(viewModel);
        var window = CreateWindow(dialog, width: 1000);

        try
        {
            // Act
            window.UpdateLayout();
            var host = window.GetVisualDescendants().OfType<DialogOverlayHost>().Single();
            var header = host.FindControl<ContentControl>("HeaderContent")!;
            var actions = (DialogActions)dialog.HeaderActions!;
            var add = (Button)header.Content!;
            var headerButtons = actions.GetVisualDescendants().OfType<Button>().Append(add).ToArray();
            add.Command!.Execute(null);
            window.UpdateLayout();
            var addedRow = viewModel.Hotkeys.Single();
            var remove = dialog.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == "Remove shortcut");

            // Assert
            Assert.That(header.Content, Is.SameAs(dialog.HeaderContent));
            Assert.That(Grid.GetColumn((Control)header.Parent!), Is.EqualTo(3));
            var separator = host.FindControl<Border>("HeaderSeparator")!;
            Assert.That(separator.Bounds.Width, Is.EqualTo(1));
            Assert.That(separator.Bounds.Height, Is.EqualTo(20));
            Assert.That(separator.Background, Is.Not.Null);
            var separatorLeft = separator.TranslatePoint(default, window)!.Value.X;
            var cancelRight = headerButtons[1].TranslatePoint(new Point(headerButtons[1].Bounds.Width, 0), window)!.Value.X;
            var addLeft = add.TranslatePoint(default, window)!.Value.X;
            Assert.That(separator.IsEffectivelyVisible, Is.True);
            Assert.That(separatorLeft, Is.GreaterThanOrEqualTo(cancelRight));
            Assert.That(addLeft, Is.GreaterThan(separatorLeft + separator.Bounds.Width));
            Assert.That(((TextBlock)add.Content!).Text, Is.EqualTo(""));
            Assert.That(AutomationProperties.GetName(add), Is.EqualTo("Add shortcut"));
            Assert.That(ToolTip.GetTip(add), Is.EqualTo("Add shortcut"));
            Assert.That(((TextBlock)remove.Content!).Text, Is.EqualTo("󰆴"));
            Assert.That(ToolTip.GetTip(remove), Is.EqualTo("Remove shortcut"));
            Assert.That(remove.CommandParameter, Is.SameAs(addedRow));
            foreach (var button in headerButtons.Append(remove))
            {
                var glyph = (TextBlock)button.Content!;
                var origin = glyph.TranslatePoint(default, button)!.Value;
                Assert.That(button.Classes, Does.Contain("icon-action"));
                Assert.That(button.BorderThickness, Is.EqualTo(new Thickness(0)));
                Assert.That(glyph.Bounds.Width, Is.GreaterThan(0));
                Assert.That(origin.X, Is.GreaterThanOrEqualTo(0));
                Assert.That(origin.X + glyph.Bounds.Width, Is.LessThanOrEqualTo(button.Bounds.Width));
                Assert.That(origin.X + glyph.Bounds.Width / 2, Is.EqualTo(button.Bounds.Width / 2).Within(1));
                Assert.That(origin.Y + glyph.Bounds.Height / 2, Is.EqualTo(button.Bounds.Height / 2).Within(1));
            }

            // Act
            remove.Command!.Execute(remove.CommandParameter);

            // Assert
            Assert.That(viewModel.Hotkeys, Is.Empty);

            // Act
            var nextViewModel = new TaggingHotkeysDialogViewModel(configuration);
            dialog.DataContext = nextViewModel;
            add.Command!.Execute(null);

            // Assert
            Assert.That(nextViewModel.Hotkeys, Has.Count.EqualTo(1));
            Assert.That(viewModel.Hotkeys, Is.Empty);
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    [AvaloniaTest]
    public void HeaderHelp_ShowsInstructionsAndRemainsAvailableWhileSaving()
    {
        // Arrange
        var configuration = new ConfigurationBuilder().Build();
        var viewModel = new TaggingHotkeysDialogViewModel(configuration);
        var dialog = new TaggingHotkeysDialog(viewModel);
        var window = CreateWindow(dialog, width: 1000);

        try
        {
            // Act
            window.UpdateLayout();
            var host = window.GetVisualDescendants().OfType<DialogOverlayHost>().Single();
            var help = host.FindControl<Button>("HelpButton")!;
            viewModel.IsSaving = true;

            // Assert
            Assert.That(help.IsEffectivelyVisible, Is.True);
            Assert.That(help.IsEffectivelyEnabled, Is.True);
            Assert.That(((TextBlock)help.Content!).Text, Is.EqualTo(""));
            Assert.That(ToolTip.GetTip(help), Is.TypeOf<TextBlock>());
            Assert.That(dialog.HelpText, Does.Contain("Ctrl+1–5: UserRate = 1–5"));
            Assert.That(dialog.HelpText, Does.Contain("then selects the next image in the same directory"));
            Assert.That(dialog.HelpText, Does.Contain("other tags are added without duplicates"));
            Assert.That(dialog.HelpText, Does.Contain("Click a shortcut field and press the keys"));
            Assert.That(dialog.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text?.Contains("Ctrl+1–5") == true), Is.False);
            var add = (Button)dialog.HeaderContent!;
            Assert.That(add.IsEffectivelyEnabled, Is.False);
        }
        finally
        {
            viewModel.IsSaving = false;
            dialog.Close();
            window.Close();
        }
    }

    [AvaloniaTest]
    [TestCase(null)]
    [TestCase("")]
    public void EmptyError_TableFillsContentWithoutMargins(string? emptyError)
    {
        // Arrange
        var configuration = new ConfigurationBuilder().Build();
        var viewModel = new TaggingHotkeysDialogViewModel(configuration) { ErrorMessage = emptyError };
        var dialog = new TaggingHotkeysDialog(viewModel);
        var window = CreateWindow(dialog, width: 1000);

        try
        {
            // Act
            window.UpdateLayout();
            var table = dialog.GetVisualDescendants().OfType<DataGrid>().Single();
            var root = (Grid)table.Parent!;
            var errorRow = root.Children.OfType<Grid>().Single();
            var tableOrigin = table.TranslatePoint(default, dialog)!.Value;

            // Assert
            Assert.That(root.Margin, Is.EqualTo(new Thickness(0)));
            Assert.That(table.BorderThickness, Is.EqualTo(new Thickness(0)));
            Assert.That(table.GridLinesVisibility, Is.EqualTo(DataGridGridLinesVisibility.All));
            Assert.That(tableOrigin, Is.EqualTo(default(Point)));
            Assert.That(table.Bounds.Size, Is.EqualTo(dialog.Bounds.Size));
            Assert.That(errorRow.IsVisible, Is.False);

            // Act
            viewModel.ErrorMessage = "Row 1: tag name and value are required.";
            window.UpdateLayout();

            // Assert
            Assert.That(errorRow.IsEffectivelyVisible, Is.True);
            Assert.That(errorRow.Bounds.Height, Is.GreaterThan(0));
            Assert.That(errorRow.Margin, Is.EqualTo(new Thickness(16)));
            Assert.That(errorRow.GetVisualDescendants().OfType<TextBlock>().Single().Text,
                Is.EqualTo(viewModel.ErrorMessage));

            // Act
            viewModel.ErrorMessage = emptyError;
            window.UpdateLayout();

            // Assert
            Assert.That(table.Bounds.Size, Is.EqualTo(dialog.Bounds.Size));
            Assert.That(errorRow.IsVisible, Is.False);
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    private static Window CreateWindow(TaggingHotkeysDialog dialog, int width)
    {
        var state = new DialogOverlayViewModel();
        var host = new DialogOverlayHost { DataContext = state };
        var root = new Border { Child = host };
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
        var window = new Window { Content = root, Width = width, Height = 600 };
        window.Show();
        _ = state.ShowAsync(dialog);

        return window;
    }
}
