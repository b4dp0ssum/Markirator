using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Styling;

namespace Markirator.Tests;

[TestFixture]
public class ScrollBarStyleTests
{
    [TestCase(typeof(TreeView))]
    [TestCase(typeof(DataGrid))]
    [TestCase(typeof(ScrollViewer))]
    [TestCase(typeof(TextBox))]
    [TestCase(typeof(ListBox))]
    [TestCase(typeof(ComboBox))]
    public void ScrollableControl_DisablesAutoHideWithoutForcingScrollbarVisibility(Type controlType)
    {
        // Arrange
        var control = (Control)Activator.CreateInstance(controlType)!;
        var horizontalVisibility = ScrollViewer.GetHorizontalScrollBarVisibility(control);
        var verticalVisibility = ScrollViewer.GetVerticalScrollBarVisibility(control);
        control.Styles.Add(CreateStyle());

        // Act
        control.ApplyStyling();

        // Assert
        Assert.That(ScrollViewer.GetAllowAutoHide(control), Is.False);
        Assert.That(ScrollViewer.GetHorizontalScrollBarVisibility(control), Is.EqualTo(horizontalVisibility));
        Assert.That(ScrollViewer.GetVerticalScrollBarVisibility(control), Is.EqualTo(verticalVisibility));
    }

    [Test]
    public void StandaloneScrollbar_DisablesAutoHide()
    {
        // Arrange
        var scrollbar = new ScrollBar();
        scrollbar.Styles.Add(CreateStyle());

        // Act
        scrollbar.ApplyStyling();

        // Assert
        Assert.That(scrollbar.AllowAutoHide, Is.False);
    }

    private static Styles CreateStyle()
    {
        // Load the compiled styles directly: no application or platform services are needed.
        var loaderType = typeof(App.App).Assembly.GetType("CompiledAvaloniaXaml.!XamlLoader")!;
        var load = loaderType.GetMethod("TryLoad", [typeof(IServiceProvider), typeof(string)])!;

        return (Styles)load.Invoke(null, [null, "avares://Markirator.App/Themes/ScrollBar.axaml"])!;
    }
}
