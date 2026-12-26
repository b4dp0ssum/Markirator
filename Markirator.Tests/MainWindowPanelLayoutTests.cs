using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Markirator.App.ViewModels.MainWindow;
using Markirator.App.Views;
using Markirator.Core;
using Markirator.Core.GalleryManagement.Model;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public sealed class MainWindowPanelLayoutTests
{
    [AvaloniaTest]
    [TestCase(900)]
    [TestCase(1200)]
    public void DefaultLayout_MainColumnsHaveEqualWidths(double windowWidth)
    {
        // Arrange
        var window = CreateWindow();
        window.Width = windowWidth;

        try
        {
            // Act
            window.Show();
            window.UpdateLayout();

            // Assert
            var content = window.FindControl<Grid>("ContentGrid")!;
            var rightPanel = window.FindControl<Grid>("RightPanel")!;
            double expectedWidth = content.Bounds.Width / 3;

            Assert.That(content.ColumnDefinitions[0].ActualWidth,
                Is.EqualTo(expectedWidth).Within(1));
            Assert.That(rightPanel.ColumnDefinitions[0].ActualWidth,
                Is.EqualTo(expectedWidth).Within(1));
            Assert.That(rightPanel.ColumnDefinitions[2].ActualWidth,
                Is.EqualTo(expectedWidth).Within(1));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public void Panels_ShareEdgesWithoutGaps()
    {
        // Arrange
        var window = CreateWindow();

        try
        {
            // Act
            window.Show();
            window.UpdateLayout();

            // Assert
            foreach (var splitter in window.GetVisualDescendants().OfType<GridSplitter>())
            {
                var grid = (Grid)splitter.Parent!;
                bool vertical = splitter.ResizeDirection == GridResizeDirection.Columns;
                int index = vertical ? Grid.GetColumn(splitter) : Grid.GetRow(splitter);
                var before = grid.Children.Single(control => control != splitter
                    && (vertical ? Grid.GetColumn(control) : Grid.GetRow(control)) == index - 1);
                var after = grid.Children.Single(control => control != splitter
                    && (vertical ? Grid.GetColumn(control) : Grid.GetRow(control)) == index + 1);

                double end = vertical ? before.Bounds.Right : before.Bounds.Bottom;
                double start = vertical ? after.Bounds.Left : after.Bounds.Top;
                Assert.That(start, Is.EqualTo(end).Within(0.01), splitter.Name);
                Assert.That(vertical ? splitter.Bounds.Width : splitter.Bounds.Height,
                    Is.EqualTo(6), splitter.Name);
                Assert.That(splitter.ZIndex, Is.GreaterThan(before.ZIndex), splitter.Name);
                Assert.That(splitter.ZIndex, Is.GreaterThan(after.ZIndex), splitter.Name);
            }

            foreach (var toolbar in window.GetVisualDescendants().OfType<Border>()
                         .Where(border => border.Classes.Contains("toolbar")))
            {
                Assert.That(toolbar.Margin, Is.EqualTo(default(Thickness)), toolbar.Name);
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public void SplitterKeyboardInput_ResizesPanelsWithoutOpeningGaps()
    {
        // Arrange
        var window = CreateWindow();

        try
        {
            window.Show();
            window.UpdateLayout();
            var splitters = window.GetVisualDescendants().OfType<GridSplitter>().ToArray();
            Assert.That(splitters, Has.Length.EqualTo(4));

            foreach (var splitter in splitters)
            {
                var grid = (Grid)splitter.Parent!;
                bool vertical = splitter.ResizeDirection == GridResizeDirection.Columns;
                int index = vertical ? Grid.GetColumn(splitter) : Grid.GetRow(splitter);
                var before = grid.Children.Single(control => control != splitter
                    && (vertical ? Grid.GetColumn(control) : Grid.GetRow(control)) == index - 1);
                double originalSize = vertical ? before.Bounds.Width : before.Bounds.Height;

                // Act
                splitter.RaiseEvent(new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent,
                    Key = vertical ? Key.Right : Key.Down
                });
                window.UpdateLayout();

                // Assert
                Assert.That(vertical ? before.Bounds.Width : before.Bounds.Height,
                    Is.GreaterThan(originalSize), splitter.Name);
                Assert.That(vertical ? grid.ColumnDefinitions[index].ActualWidth : grid.RowDefinitions[index].ActualHeight,
                    Is.Zero, splitter.Name);
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public void PanelContentBorders_MatchToolbarPreviewAndStatusBarBorders()
    {
        // Arrange
        var window = CreateWindow();
        string[] names = ["GalleryTreeView", "SetsTreeView", "FilesDataGrid", "AttributesDataGrid"];

        try
        {
            // Act
            window.Show();
            window.UpdateLayout();
            var toolbar = window.FindControl<Border>("FilesToolbar")!;
            var expectedColor = ((ISolidColorBrush)toolbar.BorderBrush!).Color;

            // Assert
            Assert.That(expectedColor, Is.EqualTo(Color.Parse("#504945")));

            foreach (var name in names)
            {
                var control = window.FindControl<TemplatedControl>(name)!;
                Assert.That(control.BorderBrush, Is.InstanceOf<ISolidColorBrush>(), name);
                Assert.That(((ISolidColorBrush)control.BorderBrush!).Color, Is.EqualTo(expectedColor), name);
                var expectedThickness = name switch
                {
                    "FilesDataGrid" => new Thickness(0, 1, 1, 1),
                    "AttributesDataGrid" => new Thickness(0, 1, 0, 0),
                    _ => new Thickness(0, 1, 1, 0)
                };
                Assert.That(control.BorderThickness, Is.EqualTo(expectedThickness), name);
            }

            foreach (var name in new[] { "PreviewBorder", "FilesStatusBar", "MainStatusBar" })
            {
                var border = window.FindControl<Border>(name)!;
                Assert.That(((ISolidColorBrush)border.BorderBrush!).Color, Is.EqualTo(expectedColor), name);
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public void ControlsWithoutPanelContentClass_KeepTheirDefaultBorders()
    {
        // Arrange
        var window = CreateWindow();
        var dataGrid = new DataGrid();
        var treeView = new TreeView();
        window.Content = new StackPanel { Children = { dataGrid, treeView } };

        try
        {
            // Act
            window.Show();
            window.UpdateLayout();

            // Assert
            var expectedColor = Color.Parse("#7C6F64");
            Assert.That(((ISolidColorBrush)dataGrid.BorderBrush!).Color, Is.EqualTo(expectedColor));
            Assert.That(((ISolidColorBrush)treeView.BorderBrush!).Color, Is.EqualTo(expectedColor));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    [TestCase(false)]
    [TestCase(true)]
    public void AdjacentPanels_DrawSinglePixelSharedBorders(bool previewVisible)
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var service = Substitute.For<IMarkiratorService>();
        service.GetAllGalleries().Returns(Task.FromResult(Array.Empty<Gallery>()));
        service.GetAllTags().Returns(Task.FromResult(Array.Empty<string>()));
        var viewModel = new MainWindowViewModel(service, configuration);
        var window = CreateWindow();
        window.DataContext = viewModel;

        List<(string Before, string After, bool Vertical)> edges =
        [
            ("GalleriesToolbar", "FilesToolbar", true),
            ("GalleryTreeView", "FilesDataGrid", true),
            ("SetsToolbar", "FilesDataGrid", true),
            ("SetsTreeView", "FilesDataGrid", true),
            ("SetsTreeView", "FilesStatusBar", true),
            ("FilesToolbar", "AttributesToolbar", true),
            ("FilesDataGrid", "AttributesDataGrid", true),
            ("GalleriesToolbar", "GalleryTreeView", false),
            ("GalleryTreeView", "SetsToolbar", false),
            ("SetsToolbar", "SetsTreeView", false),
            ("FilesToolbar", "FilesDataGrid", false),
            ("FilesDataGrid", "FilesStatusBar", false),
            ("AttributesToolbar", "AttributesDataGrid", false),
            ("SetsTreeView", "MainStatusBar", false),
            ("FilesStatusBar", "MainStatusBar", false)
        ];

        if (previewVisible)
        {
            edges.AddRange(
            [
                ("FilesDataGrid", "PreviewToolbar", true),
                ("FilesDataGrid", "PreviewBorder", true),
                ("FilesStatusBar", "PreviewBorder", true),
                ("AttributesDataGrid", "PreviewToolbar", false),
                ("PreviewToolbar", "PreviewBorder", false),
                ("PreviewBorder", "MainStatusBar", false)
            ]);
        }
        else
        {
            edges.Add(("FilesStatusBar", "AttributesDataGrid", true));
            edges.Add(("AttributesDataGrid", "MainStatusBar", false));
        }

        try
        {
            window.Show();

            // Act
            viewModel.IsPreviewVisible = previewVisible;
            window.UpdateLayout();

            // Assert
            Assert.That(window.FindControl<Grid>("PreviewPanel")!.IsVisible, Is.EqualTo(previewVisible));

            foreach (var (beforeName, afterName, vertical) in edges)
            {
                var before = window.FindControl<Control>(beforeName)!;
                var after = window.FindControl<Control>(afterName)!;
                var beforeThickness = GetBorderThickness(before);
                var afterThickness = GetBorderThickness(after);
                double combinedThickness = vertical
                    ? beforeThickness.Right + afterThickness.Left
                    : beforeThickness.Bottom + afterThickness.Top;
                Assert.That(combinedThickness, Is.EqualTo(1), $"{beforeName} / {afterName}");

                var beforeOrigin = before.TranslatePoint(default, window)!.Value;
                var afterOrigin = after.TranslatePoint(default, window)!.Value;
                double end = vertical
                    ? beforeOrigin.X + before.Bounds.Width
                    : beforeOrigin.Y + before.Bounds.Height;
                double start = vertical ? afterOrigin.X : afterOrigin.Y;
                Assert.That(start, Is.EqualTo(end).Within(0.01), $"{beforeName} / {afterName}");
            }

            var content = window.FindControl<Grid>("ContentGrid")!;
            string[] leftEdgeNames = ["GalleriesToolbar", "GalleryTreeView", "SetsToolbar", "SetsTreeView"];
            string[] rightEdgeNames = previewVisible
                ? ["AttributesToolbar", "AttributesDataGrid", "PreviewToolbar", "PreviewBorder"]
                : ["AttributesToolbar", "AttributesDataGrid"];

            foreach (var name in leftEdgeNames)
            {
                var control = window.FindControl<Control>(name)!;
                Assert.That(GetBorderThickness(control).Left, Is.Zero, name);
                Assert.That(control.TranslatePoint(default, content)!.Value.X, Is.Zero, name);
            }

            foreach (var name in rightEdgeNames)
            {
                var control = window.FindControl<Control>(name)!;
                var origin = control.TranslatePoint(default, content)!.Value;
                Assert.That(GetBorderThickness(control).Right, Is.Zero, name);
                Assert.That(origin.X + control.Bounds.Width,
                    Is.EqualTo(content.Bounds.Width).Within(0.01), name);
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
    public void DataGridHeaderBottomBorders_MatchPanelBorders(bool darkTheme)
    {
        // Arrange
        var window = CreateWindow();
        window.RequestedThemeVariant = darkTheme ? ThemeVariant.Dark : ThemeVariant.Light;
        var gridTheme = new StyleInclude(new Uri("avares://Markirator.Tests/"))
        {
            Source = new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml")
        };
        ((Styles)gridTheme.Loaded!).Resources["SystemControlTransparentBrush"] = Brushes.Transparent;
        window.Styles.Add(gridTheme);
        var theme = (ControlTheme)((Styles)gridTheme.Loaded!).Resources[typeof(DataGrid)]!;
        window.FindControl<DataGrid>("FilesDataGrid")!.Theme = theme;
        window.FindControl<DataGrid>("AttributesDataGrid")!.Theme = theme;

        try
        {
            // Act
            window.Show();
            window.UpdateLayout();

            // Assert
            foreach (var name in new[] { "FilesDataGrid", "AttributesDataGrid" })
            {
                var grid = window.FindControl<DataGrid>(name)!;
                var headers = grid.GetVisualDescendants()
                    .OfType<DataGridColumnHeader>()
                    .ToArray();
                Assert.That(headers, Is.Not.Empty, name);

                foreach (var header in headers)
                {
                    Assert.That(((ISolidColorBrush)header.BorderBrush!).Color,
                        Is.EqualTo(((ISolidColorBrush)grid.BorderBrush!).Color), name);
                    Assert.That(header.BorderThickness.Bottom, Is.EqualTo(1), name);
                }

                var separator = grid.GetVisualDescendants()
                    .OfType<Avalonia.Controls.Shapes.Rectangle>()
                    .Single(control => control.Name == "PART_ColumnHeadersAndRowsSeparator");
                Assert.That(separator.IsVisible, Is.True, name);
                Assert.That(separator.Height, Is.EqualTo(1), name);
                Assert.That(separator.Opacity, Is.EqualTo(1), name);
                Assert.That(separator.Fill, Is.InstanceOf<ISolidColorBrush>(), name);
                var separatorBrush = (ISolidColorBrush)separator.Fill!;
                Assert.That(separatorBrush.Color, Is.EqualTo(Color.Parse("#504945")), name);
                Assert.That(separatorBrush.Opacity, Is.EqualTo(1), name);
            }
        }
        finally
        {
            window.Close();
        }
    }

    private static Thickness GetBorderThickness(Control control)
    {
        return control switch
        {
            Border border => border.BorderThickness,
            TemplatedControl templatedControl => templatedControl.BorderThickness,
            _ => throw new ArgumentException("Control does not have a border.", nameof(control))
        };
    }

    private static MainWindow CreateWindow()
    {
        var window = new MainWindow();
        window.Styles.Add(new FluentTheme());

        var loaderType = typeof(App.App).Assembly.GetType("CompiledAvaloniaXaml.!XamlLoader")!;
        var load = loaderType.GetMethod("TryLoad", [typeof(IServiceProvider), typeof(string)])!;
        var styles = (Styles)load.Invoke(null, [null, "avares://Markirator.App/AppTheme.axaml"])!;
        window.Styles.Add(styles);
        window.Resources["BaseFontFamily"] = FontFamily.Default;
        window.Resources["BoldFontFamily"] = FontFamily.Default;

        return window;
    }
}
