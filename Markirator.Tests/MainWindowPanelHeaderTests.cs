using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Markirator.App.Views;

namespace Markirator.Tests;

[TestFixture]
public sealed class MainWindowPanelHeaderTests
{
    [AvaloniaTest]
    public void PanelHeaders_AreInsideToolbarsAboveContent()
    {
        // Arrange
        var window = CreateWindow();
        string[] panels = ["Galleries", "Sets", "Files", "Attributes", "Preview"];

        try
        {
            // Act
            window.Show();
            window.UpdateLayout();

            // Assert
            foreach (var name in panels)
            {
                var panel = window.FindControl<Grid>($"{name}Panel")!;
                var toolbar = window.FindControl<Border>($"{name}Toolbar")!;
                var header = window.FindControl<TextBlock>($"{name}HeaderText")!;

                Assert.That(header.GetVisualAncestors(), Does.Contain(toolbar), name);
                Assert.That(toolbar.Parent, Is.SameAs(panel), name);
                Assert.That(Grid.GetRow(toolbar), Is.Zero, name);
                Assert.That(panel.RowDefinitions.Count, Is.EqualTo(name == "Files" ? 3 : 2), name);
                Assert.That(header.Bounds.Height, Is.GreaterThan(0), name);
                Assert.That(toolbar.Bounds.Height, Is.GreaterThan(header.Bounds.Height), name);
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public void NarrowToolbars_KeepActionsBesideHeadersAndPreserveSetDropTarget()
    {
        // Arrange
        var window = CreateWindow();
        (string Name, string Action, double Width)[] panels =
        [
            ("Galleries", "GalleriesToolbarPanel", 150),
            ("Files", "FileSearchButton", 242),
            ("Attributes", "AttributesToolbarPanel", 150)
        ];

        try
        {
            window.Show();

            // Act
            foreach (var (name, _, width) in panels)
            {
                var toolbar = window.FindControl<Border>($"{name}Toolbar")!;
                toolbar.Measure(new Size(width, double.PositiveInfinity));
                toolbar.Arrange(new Rect(0, 0, width, toolbar.DesiredSize.Height));
            }

            // Assert
            foreach (var (name, actionName, width) in panels)
            {
                var toolbar = window.FindControl<Border>($"{name}Toolbar")!;
                var header = window.FindControl<TextBlock>($"{name}HeaderText")!;
                var actions = window.FindControl<Control>(actionName)!;
                var headerPosition = header.TranslatePoint(default, toolbar)!.Value;
                var actionsPosition = actions.TranslatePoint(default, toolbar)!.Value;

                Assert.That(headerPosition.X + header.Bounds.Width,
                    Is.LessThanOrEqualTo(actionsPosition.X), name);
                Assert.That(actionsPosition.X + actions.Bounds.Width,
                    Is.LessThanOrEqualTo(width), name);
            }

            var dropTarget = window.FindControl<Border>("SetsRootDropTarget")!;
            var setsToolbar = window.FindControl<Border>("SetsToolbar")!;
            Assert.That(DragDrop.GetAllowDrop(dropTarget), Is.True);
            Assert.That(dropTarget.GetVisualAncestors(), Does.Contain(setsToolbar));
        }
        finally
        {
            window.Close();
        }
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
