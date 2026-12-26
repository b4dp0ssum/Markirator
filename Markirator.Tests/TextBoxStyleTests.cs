using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.NUnit;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Markirator.App.Views;

namespace Markirator.Tests;

[TestFixture]
public class TextBoxStyleTests
{
    [TestCase(typeof(GalleryEditorDialog), 3)]
    [TestCase(typeof(ImportToXnViewDialog), 2)]
    [TestCase(typeof(ImportFromXnViewDialog), 2)]
    [TestCase(typeof(AttributeEditorDialog), 2)]
    [TestCase(typeof(FileSearchDialog), 2)]
    [TestCase(typeof(SetEditorDialog), 1)]
    [TestCase(typeof(SettingsDialog), 22)]
    [TestCase(typeof(AutoTagDialog), 2)]
    [TestCase(typeof(YoloTagDialog), 1)]
    [TestCase(typeof(ClipGroupingDialog), 1)]
    public void DialogSingleLineInputs_HideScrollbarsWithoutDisablingTextScrolling(
        Type dialogType,
        int expectedInputCount)
    {
        // Arrange
        var dialog = (OverlayDialog)Activator.CreateInstance(dialogType)!;
        var inputs = dialog.GetLogicalDescendants()
            .OfType<TextBox>()
            .Where(input => !input.AcceptsReturn)
            .ToArray();

        foreach (var input in inputs)
        {
            input.Styles.Add(CreateStyle());
        }

        // Act
        foreach (var input in inputs)
        {
            input.ApplyStyling();
        }

        // Assert
        Assert.That(inputs, Has.Length.EqualTo(expectedInputCount));
        foreach (var input in inputs)
        {
            Assert.That(ScrollViewer.GetHorizontalScrollBarVisibility(input),
                Is.EqualTo(ScrollBarVisibility.Hidden));
            Assert.That(ScrollViewer.GetVerticalScrollBarVisibility(input),
                Is.EqualTo(ScrollBarVisibility.Hidden));
        }
    }

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void TextBox_HidesScrollbarsForSingleLineInputsOrExplicitClass(
        bool acceptsReturn,
        bool singleLineClass)
    {
        // Arrange
        var textBox = new TextBox { AcceptsReturn = acceptsReturn };
        var horizontalVisibility = ScrollViewer.GetHorizontalScrollBarVisibility(textBox);
        var verticalVisibility = ScrollViewer.GetVerticalScrollBarVisibility(textBox);

        if (singleLineClass)
        {
            textBox.Classes.Add("single-line");
        }

        textBox.Styles.Add(CreateStyle());

        // Act
        textBox.ApplyStyling();

        // Assert
        var hideScrollbars = !acceptsReturn || singleLineClass;
        Assert.That(ScrollViewer.GetHorizontalScrollBarVisibility(textBox),
            Is.EqualTo(hideScrollbars ? ScrollBarVisibility.Hidden : horizontalVisibility));
        Assert.That(ScrollViewer.GetVerticalScrollBarVisibility(textBox),
            Is.EqualTo(hideScrollbars ? ScrollBarVisibility.Hidden : verticalVisibility));
    }

    [Test]
    public void AcceptsReturnChanged_RestoresMultilineScrollbarVisibility()
    {
        // Arrange
        var textBox = new TextBox();
        var multilineTextBox = new TextBox { AcceptsReturn = true };
        var horizontalVisibility = ScrollViewer.GetHorizontalScrollBarVisibility(multilineTextBox);
        var verticalVisibility = ScrollViewer.GetVerticalScrollBarVisibility(multilineTextBox);
        textBox.Styles.Add(CreateStyle());
        textBox.ApplyStyling();

        // Act
        textBox.AcceptsReturn = true;

        // Assert
        Assert.That(ScrollViewer.GetHorizontalScrollBarVisibility(textBox),
            Is.EqualTo(horizontalVisibility));
        Assert.That(ScrollViewer.GetVerticalScrollBarVisibility(textBox),
            Is.EqualTo(verticalVisibility));

        // Act
        textBox.AcceptsReturn = false;

        // Assert
        Assert.That(ScrollViewer.GetHorizontalScrollBarVisibility(textBox),
            Is.EqualTo(ScrollBarVisibility.Hidden));
        Assert.That(ScrollViewer.GetVerticalScrollBarVisibility(textBox),
            Is.EqualTo(ScrollBarVisibility.Hidden));
    }

    [TestCase(typeof(SettingsDialog), 2)]
    [TestCase(typeof(ErrorDialog), 2)]
    public void DialogMultilineInputs_PreserveScrollbarVisibility(
        Type dialogType,
        int expectedInputCount)
    {
        // Arrange
        var dialog = (OverlayDialog)Activator.CreateInstance(dialogType)!;
        var inputs = dialog.GetLogicalDescendants()
            .OfType<TextBox>()
            .Where(input => input.AcceptsReturn)
            .ToArray();
        var originalVisibility = inputs
            .Select(input => (
                Horizontal: ScrollViewer.GetHorizontalScrollBarVisibility(input),
                Vertical: ScrollViewer.GetVerticalScrollBarVisibility(input)))
            .ToArray();

        foreach (var input in inputs)
        {
            input.Styles.Add(CreateStyle());
        }

        // Act
        foreach (var input in inputs)
        {
            input.ApplyStyling();
        }

        // Assert
        Assert.That(inputs, Has.Length.EqualTo(expectedInputCount));
        for (var index = 0; index < inputs.Length; index++)
        {
            Assert.That(ScrollViewer.GetHorizontalScrollBarVisibility(inputs[index]),
                Is.EqualTo(originalVisibility[index].Horizontal));
            Assert.That(ScrollViewer.GetVerticalScrollBarVisibility(inputs[index]),
                Is.EqualTo(originalVisibility[index].Vertical));
        }
    }

    [AvaloniaTest]
    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void RenderedTextBox_KeepsScrollingWithCorrectScrollbarVisibility(
        bool acceptsReturn,
        bool isReadOnly)
    {
        // Arrange
        var textBox = new TextBox
        {
            Text = string.Join("\n", Enumerable.Repeat(new string('W', 100), acceptsReturn ? 20 : 1)),
            AcceptsReturn = acceptsReturn,
            IsReadOnly = isReadOnly,
            FontFamily = FontFamily.Default,
            TextWrapping = acceptsReturn ? TextWrapping.Wrap : TextWrapping.NoWrap,
            Width = 180,
            Height = acceptsReturn ? 56 : 32
        };
        var root = new ThemeVariantScope
        {
            Child = textBox,
            RequestedThemeVariant = ThemeVariant.Dark
        };
        root.Styles.Add(new FluentTheme());
        root.Styles.Add(CreateStyle("avares://Markirator.App/AppTheme.axaml"));
        var window = new Window { Content = root, Width = 240, Height = 120 };

        try
        {
            window.Show();
            window.UpdateLayout();
            var scrollViewer = textBox.GetVisualDescendants()
                .OfType<ScrollViewer>()
                .Single(viewer => viewer.Name == "PART_ScrollViewer");

            // Act
            scrollViewer.Offset = acceptsReturn ? new Vector(0, 40) : new Vector(40, 0);
            window.UpdateLayout();

            // Assert
            var scrollBars = scrollViewer.GetVisualDescendants()
                .OfType<ScrollBar>()
                .ToArray();
            Assert.That(scrollBars, Has.Length.EqualTo(2));
            Assert.That(scrollBars.Count(scrollBar => scrollBar.IsVisible),
                Is.EqualTo(acceptsReturn ? 1 : 0));
            Assert.That(scrollViewer.HorizontalScrollBarVisibility,
                Is.EqualTo(acceptsReturn ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Hidden));
            Assert.That(scrollViewer.VerticalScrollBarVisibility,
                Is.EqualTo(acceptsReturn ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden));
            Assert.That(acceptsReturn ? scrollViewer.Offset.Y : scrollViewer.Offset.X,
                Is.GreaterThan(0));
        }
        finally
        {
            window.Close();
        }
    }

    private static Styles CreateStyle(string uri = "avares://Markirator.App/Themes/TextBox.axaml")
    {
        var loaderType = typeof(App.App).Assembly.GetType("CompiledAvaloniaXaml.!XamlLoader")!;
        var load = loaderType.GetMethod("TryLoad", [typeof(IServiceProvider), typeof(string)])!;

        return (Styles)load.Invoke(null, [null, uri])!;
    }
}
