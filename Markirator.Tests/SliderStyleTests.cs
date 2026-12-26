using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.NUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;

namespace Markirator.Tests;

[TestFixture]
public class SliderStyleTests
{
    [AvaloniaTest]
    [TestCase(Orientation.Horizontal, TickPlacement.None)]
    [TestCase(Orientation.Vertical, TickPlacement.None)]
    [TestCase(Orientation.Horizontal, TickPlacement.TopLeft)]
    [TestCase(Orientation.Vertical, TickPlacement.TopLeft)]
    [TestCase(Orientation.Horizontal, TickPlacement.BottomRight)]
    [TestCase(Orientation.Vertical, TickPlacement.BottomRight)]
    [TestCase(Orientation.Horizontal, TickPlacement.Outside)]
    [TestCase(Orientation.Vertical, TickPlacement.Outside)]
    public void SliderWithTickPlacement_HidesTickBars(
        Orientation orientation,
        TickPlacement tickPlacement)
    {
        // Arrange
        var slider = new Slider
        {
            Minimum = 0.05,
            Maximum = 0.95,
            Value = 0.25,
            Orientation = orientation,
            TickPlacement = tickPlacement
        };
        var root = CreateRoot(slider);

        // Act
        ApplyTemplates(slider);

        // Assert
        var tickBars = slider.GetVisualDescendants().OfType<TickBar>().ToArray();
        Assert.That(tickBars, Has.Length.EqualTo(2));
        Assert.That(tickBars.All(x => !x.IsVisible), Is.True);
    }

    [AvaloniaTest]
    [TestCase(Orientation.Horizontal, "", "#D65D0E", "#504945")]
    [TestCase(Orientation.Vertical, "", "#D65D0E", "#504945")]
    [TestCase(Orientation.Horizontal, ":pointerover", "#FE8019", "#BDAE93")]
    [TestCase(Orientation.Vertical, ":pointerover", "#FE8019", "#BDAE93")]
    [TestCase(Orientation.Horizontal, ":pressed", "#FE8019", "#BDAE93")]
    [TestCase(Orientation.Vertical, ":pressed", "#FE8019", "#BDAE93")]
    public void EnabledSlider_UsesApplicationPaletteInEveryState(
        Orientation orientation,
        string state,
        string thumbColor,
        string trackColor)
    {
        // Arrange
        var slider = new Slider { Value = 50, Orientation = orientation };
        var root = CreateRoot(slider);
        ApplyTemplates(slider);

        // Act
        SetState(slider, state);

        // Assert
        AssertSliderBrushes(slider, thumbColor, "#D65D0E", trackColor);
    }

    [AvaloniaTest]
    [TestCase(Orientation.Horizontal, "")]
    [TestCase(Orientation.Vertical, "")]
    [TestCase(Orientation.Horizontal, ":pointerover")]
    [TestCase(Orientation.Vertical, ":pointerover")]
    [TestCase(Orientation.Horizontal, ":pressed")]
    [TestCase(Orientation.Vertical, ":pressed")]
    public void DisabledSlider_UsesMutedPaletteAndRestoresAccentWhenReenabled(
        Orientation orientation,
        string state)
    {
        // Arrange
        var slider = new Slider { Value = 50, Orientation = orientation };
        var root = CreateRoot(slider);
        ApplyTemplates(slider);
        SetState(slider, state);

        // Act
        root.IsEnabled = false;

        // Assert
        AssertSliderBrushes(slider, "#686868", "#686868", "#454545");

        // Act
        root.IsEnabled = true;

        // Assert
        var thumbColor = state.Length == 0 ? "#D65D0E" : "#FE8019";
        var trackColor = state.Length == 0 ? "#504945" : "#BDAE93";
        AssertSliderBrushes(slider, thumbColor, "#D65D0E", trackColor);
    }

    private static void SetState(Slider slider, string state)
    {
        ((IPseudoClasses)slider.Classes).Set(":pointerover", state.Length > 0);
        ((IPseudoClasses)slider.Classes).Set(":pressed", state == ":pressed");
    }

    private static void AssertSliderBrushes(
        Slider slider,
        string thumbColor,
        string decreaseColor,
        string increaseColor)
    {
        var thumb = slider.GetVisualDescendants().OfType<Thumb>().Single();
        var surface = thumb.GetVisualDescendants().OfType<Border>().Single();
        var decrease = slider.GetVisualDescendants().OfType<RepeatButton>()
            .Single(x => x.Name == "PART_DecreaseButton");
        var increase = slider.GetVisualDescendants().OfType<RepeatButton>()
            .Single(x => x.Name == "PART_IncreaseButton");

        AssertBrush(thumb.Background, thumbColor);
        AssertBrush(surface.Background, thumbColor);
        AssertBrush(decrease.Background, decreaseColor);
        AssertBrush(increase.Background, increaseColor);
        Assert.That(thumb.Opacity, Is.EqualTo(1));
    }

    private static void AssertBrush(IBrush? brush, string expectedColor)
    {
        Assert.That(brush, Is.InstanceOf<ISolidColorBrush>());
        Assert.That(((ISolidColorBrush)brush!).Color, Is.EqualTo(Color.Parse(expectedColor)));
        Assert.That(brush.Opacity, Is.EqualTo(1));
    }

    private static ThemeVariantScope CreateRoot(Slider slider)
    {
        var root = new ThemeVariantScope { Child = slider, RequestedThemeVariant = ThemeVariant.Dark };
        root.Styles.Add(new FluentTheme());

        var loaderType = typeof(App.App).Assembly.GetType("CompiledAvaloniaXaml.!XamlLoader")!;
        var load = loaderType.GetMethod("TryLoad", [typeof(IServiceProvider), typeof(string)])!;
        var styles = (Styles)load.Invoke(null, [null, "avares://Markirator.App/AppTheme.axaml"])!;
        root.Styles.Add(styles);

        return root;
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
