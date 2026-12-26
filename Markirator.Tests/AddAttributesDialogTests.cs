using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.ViewModels.Files;
using Markirator.App.Views;
using Markirator.App.Views.Controls;

namespace Markirator.Tests;

[TestFixture]
public class AddAttributesDialogTests
{
    [AvaloniaTest]
    public void HeaderPlusAndRowTrash_AddAndRemoveAttributes()
    {
        // Arrange
        var vm = new AddAttributesDialogViewModel(1);
        var dialog = new AddAttributesDialog(vm);
        var window = CreateWindow(dialog, out var shown);
        var host = window.GetVisualDescendants().OfType<DialogOverlayHost>().Single();
        window.UpdateLayout();

        try
        {
            // Act
            var header = host.FindControl<ContentControl>("HeaderContent")!;
            var add = (Button)header.Content!;
            add.Command!.Execute(null);
            window.UpdateLayout();
            var remove = dialog.GetVisualDescendants().OfType<Button>()
                .Last(button => AutomationProperties.GetName(button) == "Remove attribute");
            var addedRow = vm.Attributes[1];

            // Assert
            Assert.That(header.Content, Is.SameAs(dialog.HeaderContent));
            Assert.That(Grid.GetColumn((Control)header.Parent!), Is.EqualTo(3));
            Assert.That(((TextBlock)add.Content!).Text, Is.EqualTo(""));
            Assert.That(ToolTip.GetTip(add), Is.EqualTo("Add attribute"));
            Assert.That(AutomationProperties.GetName(add), Is.EqualTo("Add attribute"));
            Assert.That(vm.Attributes, Has.Count.EqualTo(2));
            Assert.That(((TextBlock)remove.Content!).Text, Is.EqualTo("󰆴"));
            Assert.That(ToolTip.GetTip(remove), Is.EqualTo("Remove attribute"));
            Assert.That(remove.CommandParameter, Is.SameAs(addedRow));
            Assert.That(((DialogActions)dialog.HeaderActions!).LeadingContent, Is.Null);
            foreach (var button in new[] { add, remove })
            {
                var glyph = (TextBlock)button.Content!;
                var origin = glyph.TranslatePoint(default, button)!.Value;
                Assert.That(button.Classes, Does.Contain("icon-action"));
                Assert.That(button.HorizontalContentAlignment, Is.EqualTo(HorizontalAlignment.Center));
                Assert.That(button.VerticalContentAlignment, Is.EqualTo(VerticalAlignment.Center));
                Assert.That(button.Padding, Is.EqualTo(new Thickness(0)));
                Assert.That(button.BorderThickness, Is.EqualTo(new Thickness(0)));
                Assert.That(glyph.FontSize, Is.EqualTo(16));
                Assert.That(origin.X + glyph.Bounds.Width / 2, Is.EqualTo(button.Bounds.Width / 2).Within(1));
                Assert.That(origin.Y + glyph.Bounds.Height / 2, Is.EqualTo(button.Bounds.Height / 2).Within(1));
            }

            // Act
            remove.Command!.Execute(remove.CommandParameter);

            // Assert
            Assert.That(vm.Attributes, Has.Count.EqualTo(1));
            Assert.That(vm.Attributes, Does.Not.Contain(addedRow));

            // Act
            var next = new AddAttributesDialogViewModel(2);
            dialog.DataContext = next;
            add.Command!.Execute(null);

            // Assert
            Assert.That(next.Attributes, Has.Count.EqualTo(2));
            Assert.That(vm.Attributes, Has.Count.EqualTo(1));
        }
        finally
        {
            dialog.Close();
            window.Close();
        }

        Assert.That(shown.IsCompletedSuccessfully, Is.True);
    }

    [AvaloniaTest]
    [TestCase(800)]
    [TestCase(480)]
    public void AttributesTable_ShowsResizableColumnsAndReachesDialogSides(int windowWidth)
    {
        // Arrange
        var vm = new AddAttributesDialogViewModel(3);
        var dialog = new AddAttributesDialog(vm);
        var window = CreateWindow(dialog, out _, windowWidth);

        try
        {
            // Act
            window.UpdateLayout();
            var table = dialog.GetVisualDescendants().OfType<DataGrid>().Single();
            var origin = table.TranslatePoint(default, dialog)!.Value;
            var editors = table.GetVisualDescendants().OfType<TextBox>().ToArray();
            var row = table.GetVisualDescendants().OfType<DataGridRow>().Single();

            // Assert
            Assert.That(table.ItemsSource, Is.SameAs(vm.Attributes));
            Assert.That(table.Columns.Select(column => column.Header), Is.EqualTo(new object?[] { "Name", "Value", null }));
            Assert.That(table.HeadersVisibility, Is.EqualTo(DataGridHeadersVisibility.Column));
            Assert.That(table.IsReadOnly, Is.True);
            Assert.That(table.CanUserResizeColumns, Is.True);
            Assert.That(table.CanUserSortColumns, Is.False);
            Assert.That(table.CanUserReorderColumns, Is.False);
            Assert.That(table.Columns[0].ActualWidth, Is.GreaterThanOrEqualTo(120));
            Assert.That(table.Columns[1].ActualWidth, Is.GreaterThanOrEqualTo(120));
            Assert.That(table.Columns[2].ActualWidth, Is.EqualTo(40));
            Assert.That(table.Columns[2].CanUserResize, Is.False);
            Assert.That(origin.X, Is.Zero.Within(0.01));
            Assert.That(table.Bounds.Width, Is.EqualTo(dialog.Bounds.Width).Within(0.01));
            Assert.That(table.BorderThickness, Is.EqualTo(new Thickness(0)));
            Assert.That(table.GridLinesVisibility, Is.EqualTo(DataGridGridLinesVisibility.All));
            Assert.That(row.Bounds.Height, Is.EqualTo(28));
            Assert.That(editors, Has.Length.EqualTo(2));

            foreach (var editor in editors)
            {
                Assert.That(editor.IsReadOnly, Is.False);
                Assert.That(editor.Bounds.Height, Is.EqualTo(24));
                Assert.That(editor.BorderThickness, Is.EqualTo(new Thickness(0)));
                Assert.That(ScrollViewer.GetHorizontalScrollBarVisibility(editor), Is.EqualTo(Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden));
                Assert.That(ScrollViewer.GetVerticalScrollBarVisibility(editor), Is.EqualTo(Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden));
            }
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    [AvaloniaTest]
    public void Header_ShowsSelectedFileCountAndHelpInsteadOfBodyNotes()
    {
        // Arrange
        var vm = new AddAttributesDialogViewModel(18);
        var dialog = new AddAttributesDialog(vm);
        var window = CreateWindow(dialog, out _);

        try
        {
            // Act
            window.UpdateLayout();
            var host = window.GetVisualDescendants().OfType<DialogOverlayHost>().Single();
            var help = host.FindControl<Button>("HelpButton")!;
            var title = host.FindControl<TextBlock>("HeaderTitle")!;
            var suffix = host.FindControl<TextBlock>("HeaderTitleSuffix")!;
            var table = dialog.GetVisualDescendants().OfType<DataGrid>().Single();

            // Assert
            Assert.That(dialog.Title, Is.EqualTo("Add attributes"));
            Assert.That(title.Text, Is.EqualTo("ADD ATTRIBUTES"));
            Assert.That(title.IsEffectivelyVisible, Is.True);
            Assert.That(title.FontSize, Is.EqualTo(13));
            Assert.That(title.Opacity, Is.EqualTo(0.5));
            Assert.That(suffix.Text, Is.EqualTo("to 18 selected file(s)"));
            Assert.That(suffix.IsEffectivelyVisible, Is.True);
            Assert.That(suffix.Opacity, Is.EqualTo(0.6));
            Assert.That(suffix.TranslatePoint(default, title)!.Value.X,
                Is.EqualTo(title.Bounds.Width + 6).Within(0.01));
            Assert.That(suffix.Bounds.Center.Y, Is.EqualTo(title.Bounds.Center.Y).Within(0.5));
            Assert.That(host.FindControl<Grid>("HeaderTitleArea")!.VerticalAlignment,
                Is.EqualTo(VerticalAlignment.Center));
            Assert.That(help.IsEffectivelyVisible, Is.True);
            Assert.That(help.IsEffectivelyEnabled, Is.True);
            Assert.That(((TextBlock)help.Content!).Text, Is.EqualTo(""));
            Assert.That(ToolTip.GetTip(help), Is.TypeOf<TextBlock>());
            Assert.That(dialog.HelpText, Is.EqualTo("Existing attributes are kept. Identical name/value pairs are skipped."));
            Assert.That(dialog.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text == dialog.HelpText), Is.False);
            Assert.That(table.TranslatePoint(default, dialog), Is.EqualTo(default(Point)));
            Assert.That(table.Bounds.Size, Is.EqualTo(dialog.Bounds.Size));

            // Act
            dialog.DataContext = new AddAttributesDialogViewModel(2);

            // Assert
            Assert.That(dialog.Title, Is.EqualTo("Add attributes"));
            Assert.That(suffix.Text, Is.EqualTo("to 2 selected file(s)"));
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    [AvaloniaTest]
    public void InlineEditors_UpdateAttributesInBothDirectionsAndSaveCurrentValues()
    {
        // Arrange
        var vm = new AddAttributesDialogViewModel(1);
        var dialog = new AddAttributesDialog(vm);
        var window = CreateWindow(dialog, out _);

        try
        {
            window.UpdateLayout();
            var table = dialog.GetVisualDescendants().OfType<DataGrid>().Single();
            var editors = table.GetVisualDescendants().OfType<TextBox>().ToArray();
            var name = editors.Single(editor => AutomationProperties.GetName(editor) == "Attribute name");
            var value = editors.Single(editor => AutomationProperties.GetName(editor) == "Attribute value");

            // Act
            vm.Attributes[0].Name = "Initial name";
            vm.Attributes[0].Value = "Initial value";

            // Assert
            Assert.That(name.Text, Is.EqualTo("Initial name"));
            Assert.That(value.Text, Is.EqualTo("Initial value"));

            // Act
            name.Text = "Tag";
            value.Text = "landscape";

            // Assert
            Assert.That(vm.Attributes[0].Name, Is.EqualTo("Tag"));
            Assert.That(vm.Attributes[0].Value, Is.EqualTo("landscape"));

            // Act
            var actions = (DialogActions)dialog.HeaderActions!;
            actions.PrimaryCommand!.Execute(null);

            // Assert
            Assert.That(vm.IsConfirmed, Is.True);
            Assert.That(vm.Result.Single().Name, Is.EqualTo("Tag"));
            Assert.That(vm.Result.Single().Value, Is.EqualTo("landscape"));
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    [AvaloniaTest]
    public void ValidationError_KeepsInsetsAndCollapsesWhenEmpty()
    {
        // Arrange
        var vm = new AddAttributesDialogViewModel(1);
        var dialog = new AddAttributesDialog(vm);
        var window = CreateWindow(dialog, out _);

        try
        {
            // Act
            window.UpdateLayout();
            var form = (Grid)dialog.Content!;
            var errors = form.Children.OfType<Grid>().Single();
            var table = dialog.GetVisualDescendants().OfType<DataGrid>().Single();
            var origin = table.TranslatePoint(default, dialog)!.Value;

            // Assert
            Assert.That(errors.IsVisible, Is.False);
            Assert.That(origin, Is.EqualTo(default(Point)));
            Assert.That(origin.Y + table.Bounds.Height, Is.EqualTo(dialog.Bounds.Height).Within(0.01));

            // Act
            vm.SaveCommand.Execute(null);
            window.UpdateLayout();

            // Assert
            Assert.That(errors.IsEffectivelyVisible, Is.True);
            Assert.That(errors.Margin, Is.EqualTo(new Thickness(16)));
            Assert.That(errors.GetVisualDescendants().OfType<TextBlock>().Single().Text,
                Is.EqualTo("Row 1: attribute name is required."));

            // Act
            vm.ErrorMessage = "";
            window.UpdateLayout();

            // Assert
            Assert.That(errors.IsVisible, Is.False);
            Assert.That(table.Bounds.Height, Is.GreaterThan(0));
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    private static Window CreateWindow(AddAttributesDialog dialog, out Task shown, int width = 800)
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

        var window = new Window { Content = root, Width = width, Height = 600 };
        shown = state.ShowAsync(dialog);
        window.Show();

        return window;
    }
}
