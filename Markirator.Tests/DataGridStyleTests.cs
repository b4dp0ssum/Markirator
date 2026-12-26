using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless.NUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Rectangle = Avalonia.Controls.Shapes.Rectangle;

namespace Markirator.Tests;

[TestFixture]
public class DataGridStyleTests
{
    [AvaloniaTest]
    [TestCase(false)]
    [TestCase(true)]
    public void ResizedEmptyGrid_KeepsHeaderSeparatorsBeforeNextColumn(bool resizeColumn)
    {
        // Arrange
        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            CanUserResizeColumns = true,
            Width = 600,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            Columns =
            {
                new DataGridTextColumn
                {
                    Header = "Name",
                    Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                    MinWidth = 100
                },
                new DataGridTextColumn
                {
                    Header = "Value",
                    Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                    MinWidth = 100
                },
                new DataGridTextColumn { Header = "Date", MinWidth = 120 }
            }
        };
        grid.Classes.Add("panel-content");
        var root = CreateRoot(grid);
        root.Resources["BaseFontFamily"] = FontFamily.Default;
        root.Resources["BoldFontFamily"] = FontFamily.Default;
        var window = new Window { Content = root, Width = 600, Height = 200 };
        window.Show();
        window.UpdateLayout();

        try
        {
            foreach (var width in Enumerable.Range(320, 100))
            {
                // Act
                if (resizeColumn)
                {
                    grid.Columns[0].Width = new DataGridLength(100 + (width - 320) * 0.5);
                }
                else
                {
                    grid.Width = width;
                }

                window.UpdateLayout();
                var headers = grid.GetVisualDescendants()
                    .OfType<DataGridColumnHeader>()
                    .Where(header => header.Content is "Name" or "Value" or "Date")
                    .OrderBy(header => header.Bounds.X)
                    .ToArray();

                // Assert
                Assert.That(grid.Bounds.Width, Is.EqualTo(grid.Width));
                Assert.That(headers, Has.Length.EqualTo(3));
                for (var index = 0; index < headers.Length - 1; index++)
                {
                    var header = headers[index];
                    var separator = header.GetVisualDescendants()
                        .OfType<Rectangle>()
                        .Single(control => control.Name == "VerticalSeparator");
                    var origin = separator.TranslatePoint(default, grid)!.Value;
                    var nextOrigin = headers[index + 1].TranslatePoint(default, grid)!.Value;
                    Assert.That(separator.IsVisible, Is.True);
                    Assert.That(origin.X + separator.Bounds.Width,
                        Is.LessThanOrEqualTo(nextOrigin.X + 0.01),
                        $"Header {header.Content}, resize step {width}");
                }
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    [TestCase(false)]
    [TestCase(true)]
    public void NarrowedTextColumn_KeepsSeparatorAtColumnEdgeForEveryRow(bool resizeColumn)
    {
        // Arrange
        var files = new[]
        {
            new FileRow("short.jpg", 0),
            new FileRow("IMG_20140418_184336_very_long_filename.jpg", 0),
            new FileRow("WP_20170509_00_48_54_Pro.jpg", 0)
        };
        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            ItemsSource = files,
            Columns =
            {
                new DataGridTextColumn
                {
                    Header = "Name",
                    Binding = new Binding(nameof(FileRow.Name)),
                    Width = new DataGridLength(1, DataGridLengthUnitType.Star)
                },
                new DataGridTextColumn
                {
                    Header = "Attributes",
                    Binding = new Binding(nameof(FileRow.Attributes)),
                    Width = DataGridLength.Auto,
                    MinWidth = 80
                }
            }
        };
        var root = CreateRoot(grid);
        root.Resources["BaseFontFamily"] = FontFamily.Default;
        root.Resources["BoldFontFamily"] = FontFamily.Default;
        var window = new Window { Content = root, Width = 600, Height = 250 };
        window.Show();
        window.UpdateLayout();

        try
        {
            // Act
            if (resizeColumn)
            {
                grid.Columns[0].Width = new DataGridLength(100);
            }
            else
            {
                window.Width = 300;
            }

            window.UpdateLayout();
            var cells = grid.GetVisualDescendants().OfType<DataGridCell>()
                .Where(cell => cell.Content is TextBlock text && files.Any(file => file.Name == text.Text))
                .ToArray();

            // Assert
            Assert.That(cells, Has.Length.EqualTo(files.Length));
            foreach (var cell in cells)
            {
                var separator = cell.GetVisualDescendants().OfType<Rectangle>()
                    .Single(control => control.Name == "PART_RightGridLine");
                var presenter = cell.GetVisualDescendants().OfType<ContentPresenter>().Single();
                var origin = separator.TranslatePoint(default, cell)!.Value;
                var contentOrigin = presenter.TranslatePoint(default, cell)!.Value;
                Assert.That(separator.IsVisible, Is.True);
                Assert.That(origin.X + separator.Bounds.Width, Is.EqualTo(cell.Bounds.Width).Within(1),
                    $"Separator position for {((TextBlock)cell.Content!).Text}");
                Assert.That(contentOrigin.X + presenter.Bounds.Width, Is.LessThanOrEqualTo(origin.X));
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    [TestCase(typeof(TextBox))]
    [TestCase(typeof(Border))]
    public void NarrowedCell_ClipsContentBeforeColumnSeparator(Type contentType)
    {
        // Arrange
        var content = (Control)Activator.CreateInstance(contentType)!;
        content.MinWidth = 160;
        content.Height = 24;

        if (content is TemplatedControl templated)
        {
            templated.Background = Brushes.Red;
        }
        else if (content is Border border)
        {
            border.Background = Brushes.Red;
        }

        var cell = new DataGridCell { Content = content };
        var root = CreateRoot(cell);
        cell.ApplyStyling();
        cell.ApplyTemplate();
        var presenter = cell.GetVisualDescendants().OfType<ContentPresenter>().Single();
        presenter.UpdateChild();
        var separator = cell.GetVisualDescendants().OfType<Rectangle>()
            .Single(control => control.Name == "PART_RightGridLine");
        separator.IsVisible = true;
        cell.Measure(new Size(240, 32));
        cell.Arrange(new Rect(0, 0, 240, 32));

        // Act
        cell.Measure(new Size(40, 32));
        cell.Arrange(new Rect(0, 0, 40, 32));
        var contentOrigin = presenter.TranslatePoint(default, cell)!.Value;
        var separatorOrigin = separator.TranslatePoint(default, cell)!.Value;

        // Assert
        Assert.That(cell.ClipToBounds, Is.True);
        Assert.That(presenter.ClipToBounds, Is.True);
        Assert.That(content.Bounds.Width, Is.GreaterThan(presenter.Bounds.Width));
        Assert.That(contentOrigin.X + presenter.Bounds.Width, Is.LessThanOrEqualTo(separatorOrigin.X));
        Assert.That(separator.Bounds.Width, Is.EqualTo(1));
        Assert.That(separatorOrigin.X + separator.Bounds.Width, Is.EqualTo(cell.Bounds.Width));
    }

    [AvaloniaTest]
    [TestCase("idle")]
    [TestCase("hover")]
    [TestCase("focus")]
    [TestCase("pressed")]
    [TestCase("open")]
    [TestCase("disabled")]
    public void GridComboBox_KeepsInlineEditorBorderlessWithoutChangingStandaloneInputs(string state)
    {
        // Arrange
        var inline = new ComboBox { ItemsSource = new[] { "Source" }, PlaceholderText = "Choose source" };
        var standalone = new ComboBox { ItemsSource = new[] { "Scope" } };
        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            ItemsSource = new[] { "Row" },
            Columns =
            {
                new DataGridTemplateColumn
                {
                    Header = "Source",
                    Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                    CellTemplate = new FuncDataTemplate<string>((_, _) => inline)
                }
            }
        };
        var root = CreateRoot(new StackPanel { Children = { grid, standalone } });
        root.Resources["BaseFontFamily"] = FontFamily.Default;
        root.Resources["BoldFontFamily"] = FontFamily.Default;
        var window = new Window { Content = root, Width = 600, Height = 200 };
        window.Styles.Add(new FluentTheme());
        window.Show();

        try
        {
            window.UpdateLayout();

            // Act
            ((IPseudoClasses)inline.Classes).Set(":pointerover", state != "idle");
            ((IPseudoClasses)inline.Classes).Set(":focus", state is "focus" or "pressed");
            ((IPseudoClasses)inline.Classes).Set(":focus-visible", state == "focus");
            ((IPseudoClasses)inline.Classes).Set(":pressed", state == "pressed");
            inline.IsDropDownOpen = state == "open";
            inline.IsEnabled = state != "disabled";
            window.UpdateLayout();
            var borders = inline.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Name is "Background" or "HighlightBackground")
                .ToArray();

            // Assert
            Assert.That(inline.BorderThickness, Is.EqualTo(new Thickness(0)));
            Assert.That(borders, Has.Length.EqualTo(2));
            Assert.That(borders.All(border => border.BorderThickness == new Thickness(0)), Is.True);
            Assert.That(standalone.BorderThickness, Is.EqualTo(new Thickness(1)));
        }
        finally
        {
            inline.IsDropDownOpen = false;
            window.Close();
        }
    }

    private static ThemeVariantScope CreateRoot(Control control)
    {
        var root = new ThemeVariantScope { Child = control, RequestedThemeVariant = ThemeVariant.Dark };
        root.Styles.Add(new FluentTheme());

        var loaderType = typeof(App.App).Assembly.GetType("CompiledAvaloniaXaml.!XamlLoader")!;
        var load = loaderType.GetMethod("TryLoad", [typeof(IServiceProvider), typeof(string)])!;
        root.Styles.Add((Styles)load.Invoke(null, [null, "avares://Markirator.App/AppTheme.axaml"])!);

        var gridTheme = new StyleInclude(new Uri("avares://Markirator.Tests/"))
        {
            Source = new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml")
        };
        // The standalone DataGrid theme still references this legacy Fluent resource.
        ((Styles)gridTheme.Loaded!).Resources["SystemControlTransparentBrush"] = Brushes.Transparent;
        root.Styles.Add(gridTheme);

        return root;
    }

    private sealed record FileRow(string Name, int Attributes);
}
