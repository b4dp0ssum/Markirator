using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Markirator.App.Behaviors;

namespace Markirator.Tests;

[TestFixture]
public class TreeViewScrollBehaviorTests
{
    [TestCase(0, 0, 40, 0)]
    [TestCase(40, 0, 40, 0)]
    [TestCase(200, 0, 40, 0)]
    [TestCase(0, 0, 600, 532)]
    [TestCase(200, 0, 600, 532)]
    [TestCase(200, 300, 40, 40)]
    public void BringIntoView_PreservesHorizontalOffsetAndScrollsVertically(
        double horizontalOffset,
        double verticalOffset,
        double targetTop,
        double expectedVerticalOffset)
    {
        // Arrange
        var (presenter, content, target) = CreateScrollableContent(targetTop);
        TreeViewScrollBehavior.SetPreserveHorizontalOffset(content, true);
        presenter.Offset = new Vector(horizontalOffset, verticalOffset);
        presenter.Arrange(new Rect(0, 0, 200, 100));

        // Act
        target.BringIntoView();

        // Assert
        Assert.That(presenter.Offset.X, Is.EqualTo(horizontalOffset));
        Assert.That(presenter.Offset.Y, Is.EqualTo(expectedVerticalOffset));
    }

    [Test]
    public void DisabledBehavior_RestoresDefaultHorizontalBringIntoView()
    {
        // Arrange
        var (presenter, content, target) = CreateScrollableContent(targetTop: 40);
        TreeViewScrollBehavior.SetPreserveHorizontalOffset(content, true);
        TreeViewScrollBehavior.SetPreserveHorizontalOffset(content, false);

        // Act
        target.BringIntoView();

        // Assert
        Assert.That(presenter.Offset.X, Is.EqualTo(80));
    }

    [Test]
    public void ManualHorizontalScrolling_RemainsAvailable()
    {
        // Arrange
        var (presenter, content, _) = CreateScrollableContent(targetTop: 40);
        TreeViewScrollBehavior.SetPreserveHorizontalOffset(content, true);

        // Act
        presenter.Offset = new Vector(150, 0);
        presenter.Arrange(new Rect(0, 0, 200, 100));

        // Assert
        Assert.That(presenter.Offset.X, Is.EqualTo(150));
    }

    [Test]
    public void TreeViewTemplate_EnablesBehaviorOnRootItemsPresenter()
    {
        // Arrange
        var tree = new TreeView();
        var loaderType = typeof(App.App).Assembly.GetType("CompiledAvaloniaXaml.!XamlLoader")!;
        var load = loaderType.GetMethod("TryLoad", [typeof(IServiceProvider), typeof(string)])!;
        var styles = (Styles)load.Invoke(null, [null, "avares://Markirator.App/Themes/TreeView.axaml"])!;
        tree.Styles.Add(styles);

        // Act
        tree.ApplyStyling();
        tree.ApplyTemplate();
        var scrollViewer = tree.GetVisualDescendants().OfType<ScrollViewer>().Single();
        var itemsPresenter = (ItemsPresenter)scrollViewer.Content!;

        // Assert
        Assert.That(TreeViewScrollBehavior.GetPreserveHorizontalOffset(itemsPresenter), Is.True);
    }

    private static (ScrollContentPresenter Presenter, Canvas Content, TreeViewItem Target) CreateScrollableContent(
        double targetTop)
    {
        // A real TreeViewItem replaces the requested rectangle with PART_Header's indented bounds.
        var target = new TreeViewItem
        {
            Width = 680,
            Height = 32,
            Template = new FuncControlTemplate<TreeViewItem>((_, scope) =>
            {
                var header = new Border
                {
                    Name = "PART_Header",
                    Width = 600,
                    Height = 32,
                    Margin = new Thickness(80, 0, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                scope.Register("PART_Header", header);

                return header;
            })
        };
        target.ApplyTemplate();
        Canvas.SetTop(target, targetTop);
        var content = new Canvas { Width = 800, Height = 900, Children = { target } };
        var presenter = new ScrollContentPresenter
        {
            Content = content,
            CanHorizontallyScroll = true,
            CanVerticallyScroll = true
        };
        presenter.UpdateChild();
        presenter.Measure(new Size(200, 100));
        presenter.Arrange(new Rect(0, 0, 200, 100));

        return (presenter, content, target);
    }
}
