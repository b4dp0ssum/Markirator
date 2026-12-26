using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless.NUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Path = Avalonia.Controls.Shapes.Path;

namespace Markirator.Tests;

[TestFixture]
public class DisabledControlStyleTests
{
    private const string DisabledForeground = "#686868";
    private const string DisabledBorder = "#454545";

    [AvaloniaTest]
    [TestCase(typeof(TextBox))]
    [TestCase(typeof(ComboBox))]
    [TestCase(typeof(AutoCompleteBox))]
    [TestCase(typeof(NumericUpDown))]
    public void DisabledInput_UsesSharedBrushesWithoutDimmingWholeControl(Type controlType)
    {
        // Arrange
        var control = (TemplatedControl)Activator.CreateInstance(controlType)!;
        var root = CreateRoot(control);
        control.ApplyStyling();

        // Act
        root.IsEnabled = false;

        // Assert
        AssertBrush(control.Background, "#282828");
        AssertBrush(control.Foreground, DisabledForeground);
        AssertBrush(control.BorderBrush, DisabledBorder);
        Assert.That(control.Opacity, Is.EqualTo(1));
    }

    [AvaloniaTest]
    [TestCase(typeof(TextBox), "PART_BorderElement")]
    [TestCase(typeof(ComboBox), "Background")]
    public void DisabledInput_TemplateSurfaceUsesSharedBackgroundAndBorder(Type controlType, string borderName)
    {
        // Arrange
        var control = (TemplatedControl)Activator.CreateInstance(controlType)!;
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var border = control.GetVisualDescendants().OfType<Border>().Single(x => x.Name == borderName);

        // Act
        root.IsEnabled = false;

        // Assert
        AssertBrush(border.Background, "#282828");
        AssertBrush(border.BorderBrush, DisabledBorder);
    }

    [AvaloniaTest]
    [TestCase(typeof(TextBox), "PART_BorderElement")]
    [TestCase(typeof(ComboBox), "Background")]
    public void DisabledHoveredInput_DoesNotKeepInteractiveAccents(Type controlType, string borderName)
    {
        // Arrange
        var control = (TemplatedControl)Activator.CreateInstance(controlType)!;
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var border = control.GetVisualDescendants().OfType<Border>().Single(x => x.Name == borderName);
        ((IPseudoClasses)control.Classes).Set(":pointerover", true);
        ((IPseudoClasses)control.Classes).Set(":focus", true);

        // Act
        root.IsEnabled = false;

        // Assert
        AssertBrush(control.Foreground, DisabledForeground);
        AssertBrush(border.Background, "#282828");
        AssertBrush(border.BorderBrush, DisabledBorder);
    }

    [AvaloniaTest]
    public void DisabledAutoCompleteBox_UsesSharedTextBoxSurface()
    {
        // Arrange
        var control = new AutoCompleteBox();
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var textBox = control.GetVisualDescendants().OfType<TextBox>().Single();
        var border = textBox.GetVisualDescendants().OfType<Border>()
            .Single(x => x.Name == "PART_BorderElement");

        // Act
        root.IsEnabled = false;

        // Assert
        AssertBrush(textBox.Foreground, DisabledForeground);
        AssertBrush(border.Background, "#282828");
        AssertBrush(border.BorderBrush, DisabledBorder);
        Assert.That(textBox.Opacity, Is.EqualTo(1));
    }

    [AvaloniaTest]
    public void DisabledComboBox_MutesTemplatedSelectionAndDropDownGlyph()
    {
        // Arrange
        var control = new ComboBox
        {
            ItemsSource = new[] { "Option" },
            SelectedIndex = 0,
            ItemTemplate = new FuncDataTemplate<string>((value, _) => new TextBlock { Text = value })
        };
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var text = control.GetVisualDescendants().OfType<TextBlock>().Single(x => x.Text == "Option");
        var glyph = control.GetVisualDescendants().OfType<PathIcon>().Single(x => x.Name == "DropDownGlyph");

        // Act
        root.IsEnabled = false;

        // Assert
        AssertBrush(text.Foreground, DisabledForeground);
        AssertBrush(glyph.Foreground, DisabledForeground);
        Assert.That(text.Opacity, Is.EqualTo(1));
    }

    [AvaloniaTest]
    [TestCase(false)]
    [TestCase(true)]
    public void NumericSpinner_DisabledArrowsAreMutedWithoutDoubleDimming(bool disableControl)
    {
        // Arrange
        var control = new NumericUpDown { Minimum = 0, Maximum = 10, Value = 0 };
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var spinner = control.GetVisualDescendants().OfType<ButtonSpinner>().Single();
        var textBox = control.GetVisualDescendants().OfType<TextBox>().Single();
        var innerBorder = textBox.GetVisualDescendants().OfType<Border>()
            .Single(x => x.Name == "PART_BorderElement");
        var decrease = spinner.GetVisualDescendants().OfType<RepeatButton>()
            .Single(x => x.Name == "PART_DecreaseButton");
        var glyph = decrease.GetVisualDescendants().OfType<PathIcon>().Single();

        // Act
        root.IsEnabled = !disableControl;

        // Assert
        Assert.That(decrease.IsEffectivelyEnabled, Is.False);
        AssertBrush(glyph.Foreground, DisabledForeground);
        Assert.That(glyph.Opacity, Is.EqualTo(1));
        Assert.That(textBox.Opacity, Is.EqualTo(1));
        Assert.That(innerBorder.BorderThickness, Is.EqualTo(new Avalonia.Thickness(0)));

        if (disableControl)
        {
            AssertBrush(spinner.Background, "#282828");
            AssertBrush(spinner.BorderBrush, DisabledBorder);
            AssertBrush(textBox.Foreground, DisabledForeground);
            AssertBrush(innerBorder.Background, "#00FFFFFF");
        }
    }

    [AvaloniaTest]
    [TestCase(false)]
    [TestCase(true)]
    [TestCase(null)]
    public void DisabledCheckBox_UsesMutedBoxAndGlyphInEveryState(bool? isChecked)
    {
        // Arrange
        var control = new CheckBox { Content = "Option", IsThreeState = true, IsChecked = isChecked };
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var box = control.GetVisualDescendants().OfType<Border>().Single(x => x.Name == "NormalRectangle");
        var glyph = control.GetVisualDescendants().OfType<Path>().Single(x => x.Name == "CheckGlyph");

        // Act
        root.IsEnabled = false;

        // Assert
        AssertBrush(box.Background, "#282828");
        AssertBrush(box.BorderBrush, DisabledBorder);
        AssertBrush(glyph.Fill, DisabledForeground);
        Assert.That(control.Opacity, Is.EqualTo(1));
    }

    [AvaloniaTest]
    [TestCase(typeof(Button), "bt-text")]
    [TestCase(typeof(Button), "emoji")]
    [TestCase(typeof(Button), "")]
    [TestCase(typeof(ToggleButton), "bt-text")]
    [TestCase(typeof(ToggleButton), "emoji")]
    [TestCase(typeof(ToggleButton), "")]
    public void DisabledHoveredButton_MutesLabelsAndIcons(Type controlType, string textClass)
    {
        // Arrange
        var text = new TextBlock { Text = "Action" };

        if (textClass.Length > 0)
        {
            text.Classes.Add(textClass);
        }

        var control = (Button)Activator.CreateInstance(controlType)!;
        control.Content = text;
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var presenter = control.GetVisualDescendants().OfType<ContentPresenter>().Single();
        ((IPseudoClasses)control.Classes).Set(":pointerover", true);

        // Act
        root.IsEnabled = false;

        // Assert
        AssertBrush(presenter.Foreground, DisabledForeground);
        AssertBrush(presenter.BorderBrush, DisabledBorder);
        AssertBrush(text.Foreground, DisabledForeground);
        Assert.That(control.Opacity, Is.EqualTo(1));
        Assert.That(presenter.Opacity, Is.EqualTo(1));
        Assert.That(text.Opacity, Is.EqualTo(1));
    }

    [AvaloniaTest]
    [TestCase(typeof(Button))]
    [TestCase(typeof(ToggleButton))]
    public void ReenabledIconButton_RestoresEnabledColor(Type controlType)
    {
        // Arrange
        var text = new TextBlock { Text = "+", Classes = { "emoji" } };
        var control = (Button)Activator.CreateInstance(controlType)!;
        control.Content = text;
        var root = CreateRoot(control);
        ApplyTemplates(control);
        root.IsEnabled = false;
        AssertBrush(text.Foreground, DisabledForeground);

        // Act
        root.IsEnabled = true;

        // Assert
        AssertBrush(text.Foreground, "#A89984");
    }

    [AvaloniaTest]
    public void DisabledSlider_MutesBothTrackSegmentsAndThumb()
    {
        // Arrange
        var control = new Slider { Value = 50 };
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var thumb = control.GetVisualDescendants().OfType<Thumb>().Single();
        var decrease = control.GetVisualDescendants().OfType<RepeatButton>()
            .Single(x => x.Name == "PART_DecreaseButton");
        var increase = control.GetVisualDescendants().OfType<RepeatButton>()
            .Single(x => x.Name == "PART_IncreaseButton");

        // Act
        root.IsEnabled = false;

        // Assert
        AssertBrush(thumb.Background, DisabledForeground);
        AssertBrush(decrease.Background, DisabledForeground);
        AssertBrush(increase.Background, DisabledBorder);
        Assert.That(thumb.Opacity, Is.EqualTo(1));
        Assert.That(decrease.Opacity, Is.EqualTo(1));
    }

    [AvaloniaTest]
    [TestCase(false)]
    [TestCase(true)]
    public void DisabledToggleButton_MutesCheckedAndUncheckedContent(bool isChecked)
    {
        // Arrange
        var text = new TextBlock { Text = "Action", Classes = { "bt-text" } };
        var control = new ToggleButton { Content = text, IsChecked = isChecked, Classes = { "small" } };
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var presenter = control.GetVisualDescendants()
            .OfType<ContentPresenter>().Single();
        presenter.UpdateChild();
        text.ApplyStyling();

        // Act
        root.IsEnabled = false;

        // Assert
        AssertBrush(presenter.Foreground, DisabledForeground);
        AssertBrush(presenter.BorderBrush, isChecked ? DisabledForeground : DisabledBorder);
        AssertBrush(text.Foreground, DisabledForeground);
        Assert.That(control.Opacity, Is.EqualTo(1));
        Assert.That(presenter.Opacity, Is.EqualTo(1));
        Assert.That(text.Opacity, Is.EqualTo(1));
    }

    [AvaloniaTest]
    [TestCase(typeof(TextBox))]
    [TestCase(typeof(ComboBox))]
    [TestCase(typeof(AutoCompleteBox))]
    [TestCase(typeof(NumericUpDown))]
    public void ReenabledInput_RestoresEnabledBrushes(Type controlType)
    {
        // Arrange
        var control = (TemplatedControl)Activator.CreateInstance(controlType)!;
        var root = CreateRoot(control);
        control.ApplyStyling();
        root.IsEnabled = false;

        // Act
        root.IsEnabled = true;

        // Assert
        AssertBrush(control.Background, "#1D2021");
        AssertBrush(control.Foreground, "#A89984");
        AssertBrush(control.BorderBrush, "#7C6F64");
    }

    private static ThemeVariantScope CreateRoot(Control control)
    {
        var root = new ThemeVariantScope { Child = control, RequestedThemeVariant = ThemeVariant.Dark };
        root.Styles.Add(new FluentTheme());

        var loaderType = typeof(App.App).Assembly.GetType("CompiledAvaloniaXaml.!XamlLoader")!;
        var load = loaderType.GetMethod("TryLoad", [typeof(IServiceProvider), typeof(string)])!;
        var styles = (Styles)load.Invoke(null, [null, "avares://Markirator.App/AppTheme.axaml"])!;
        root.Styles.Add(styles);

        return root;
    }

    private static void AssertBrush(IBrush? brush, string expectedColor)
    {
        Assert.That(brush, Is.InstanceOf<ISolidColorBrush>());
        Assert.That(((ISolidColorBrush)brush!).Color, Is.EqualTo(Color.Parse(expectedColor)));
        Assert.That(brush.Opacity, Is.EqualTo(1));
    }

    private static void ApplyTemplates(Control control)
    {
        control.ApplyStyling();

        if (control is TemplatedControl templated)
        {
            templated.ApplyTemplate();
        }

        if (control is ContentPresenter presenter)
        {
            presenter.UpdateChild();
        }

        foreach (var child in control.GetVisualChildren().OfType<Control>().ToArray())
        {
            ApplyTemplates(child);
        }
    }
}
