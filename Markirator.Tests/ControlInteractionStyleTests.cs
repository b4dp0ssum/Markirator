using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.NUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Path = Avalonia.Controls.Shapes.Path;

namespace Markirator.Tests;

[TestFixture]
public class ControlInteractionStyleTests
{
    [AvaloniaTest]
    [TestCase(typeof(TextBox), true, false)]
    [TestCase(typeof(TextBox), false, true)]
    [TestCase(typeof(TextBox), true, true)]
    [TestCase(typeof(ComboBox), true, false)]
    [TestCase(typeof(ComboBox), false, true)]
    [TestCase(typeof(ComboBox), true, true)]
    [TestCase(typeof(AutoCompleteBox), true, false)]
    [TestCase(typeof(AutoCompleteBox), false, true)]
    [TestCase(typeof(AutoCompleteBox), true, true)]
    [TestCase(typeof(NumericUpDown), true, false)]
    [TestCase(typeof(NumericUpDown), false, true)]
    [TestCase(typeof(NumericUpDown), true, true)]
    public void InteractiveInput_UsesMutedTextAndBorder(
        Type controlType,
        bool pointerOver,
        bool focused)
    {
        // Arrange
        var control = (TemplatedControl)Activator.CreateInstance(controlType)!;
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var input = control is TextBox or ComboBox
            ? control
            : control.GetVisualDescendants().OfType<TextBox>().Single();
        var borderName = control is ComboBox ? "Background" : "PART_BorderElement";
        var border = input.GetVisualDescendants()
            .OfType<Border>()
            .Single(x => x.Name == borderName);

        // Act
        SetState(control, ":pointerover", pointerOver);
        SetState(control, ":focus-within", focused);
        SetState(input, ":pointerover", pointerOver);
        SetState(input, ":focus", focused);

        // Assert
        AssertBrush(input.Foreground, "#BDAE93");

        if (control is NumericUpDown)
        {
            var spinner = control.GetVisualDescendants().OfType<ButtonSpinner>().Single();
            AssertBrush(spinner.BorderBrush, "#BDAE93");
        }
        else
        {
            AssertBrush(border.BorderBrush, "#BDAE93");
            AssertBrush(border.Background, "#1D2021");
        }

        if (input is TextBox textBox)
        {
            AssertBrush(textBox.CaretBrush, "#BDAE93");
        }

        if (control is ComboBox)
        {
            var glyph = control.GetVisualDescendants()
                .OfType<PathIcon>()
                .Single(x => x.Name == "DropDownGlyph");
            AssertBrush(glyph.Foreground, "#BDAE93");
        }
    }

    [AvaloniaTest]
    public void OpenComboBox_UsesMutedTextBorderAndGlyph()
    {
        // Arrange
        var control = new ComboBox { ItemsSource = new[] { "Option" }, SelectedIndex = 0 };
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var border = control.GetVisualDescendants().OfType<Border>().Single(x => x.Name == "Background");
        var glyph = control.GetVisualDescendants().OfType<PathIcon>().Single(x => x.Name == "DropDownGlyph");

        // Act
        control.IsDropDownOpen = true;

        // Assert
        AssertBrush(control.Foreground, "#BDAE93");
        AssertBrush(border.BorderBrush, "#BDAE93");
        AssertBrush(glyph.Foreground, "#BDAE93");
    }

    [AvaloniaTest]
    [TestCase(typeof(Button))]
    [TestCase(typeof(ToggleButton))]
    public void HoveredButton_UsesOrangeBorderAndExplicitLabel(Type controlType)
    {
        // Arrange
        var control = (Button)Activator.CreateInstance(controlType)!;
        var text = new TextBlock { Text = "Action", Classes = { "bt-text" } };
        control.Content = text;
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var presenter = control.GetVisualDescendants().OfType<ContentPresenter>().Single();

        // Act
        SetState(control, ":pointerover", true);

        // Assert
        AssertBrush(presenter.Foreground, "#D65D0E");
        AssertBrush(presenter.BorderBrush, "#D65D0E");
        AssertBrush(text.Foreground, "#D65D0E");
    }

    [AvaloniaTest]
    [TestCase(false)]
    [TestCase(true)]
    public void HoveredCheckBox_UsesMutedBorderUnlessChecked(bool isChecked)
    {
        // Arrange
        var control = new CheckBox { Content = "Option", IsChecked = isChecked };
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var border = control.GetVisualDescendants().OfType<Border>().Single(x => x.Name == "NormalRectangle");
        var glyph = control.GetVisualDescendants().OfType<Path>().Single(x => x.Name == "CheckGlyph");

        // Act
        SetState(control, ":pointerover", true);

        // Assert
        AssertBrush(border.BorderBrush, isChecked ? "#D65D0E" : "#BDAE93");

        if (isChecked)
        {
            AssertBrush(glyph.Fill, "#D65D0E");
        }
    }

    [AvaloniaTest]
    [TestCase(false, "#BDAE93")]
    [TestCase(true, "#D5C4A1")]
    public void InteractiveNumericArrow_UsesMutedText(bool pressed, string expectedColor)
    {
        // Arrange
        var control = new NumericUpDown { Minimum = 0, Maximum = 10, Value = 5 };
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var arrow = control.GetVisualDescendants()
            .OfType<RepeatButton>()
            .Single(x => x.Name == "PART_IncreaseButton");
        var glyph = arrow.GetVisualDescendants().OfType<PathIcon>().Single();

        // Act
        SetState(arrow, ":pointerover", true);
        SetState(arrow, ":pressed", pressed);

        // Assert
        AssertBrush(glyph.Foreground, expectedColor);
    }

    [AvaloniaTest]
    [TestCase(false)]
    [TestCase(true)]
    public void CheckedToggleButton_PreservesSelectionAccent(bool pointerOver)
    {
        // Arrange
        var text = new TextBlock { Text = "Action", Classes = { "bt-text" } };
        var control = new ToggleButton { Content = text, IsChecked = true };
        var root = CreateRoot(control);
        ApplyTemplates(control);
        var presenter = control.GetVisualDescendants().OfType<ContentPresenter>().Single();

        // Act
        SetState(control, ":pointerover", pointerOver);

        // Assert
        AssertBrush(presenter.Foreground, "#D65D0E");
        AssertBrush(text.Foreground, "#D65D0E");
    }

    private static void SetState(Control control, string state, bool value)
    {
        ((IPseudoClasses)control.Classes).Set(state, value);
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
