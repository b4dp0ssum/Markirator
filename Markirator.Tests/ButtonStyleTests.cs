using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.NUnit;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;

namespace Markirator.Tests;

[TestFixture]
public class ButtonStyleTests
{
    [AvaloniaTest]
    [TestCase("", true)]
    [TestCase(":pointerover", true)]
    [TestCase(":pressed", true)]
    [TestCase("", false)]
    public void HelpButton_HasNoBorderInEveryState(string state, bool isEnabled)
    {
        // Arrange
        var helpButton = new Button { Content = "?", Classes = { "help" } };
        var regularButton = new Button { Content = "Save" };
        var root = new ThemeVariantScope
        {
            Child = new StackPanel { Children = { helpButton, regularButton } },
            RequestedThemeVariant = ThemeVariant.Dark
        };
        root.Styles.Add(new FluentTheme());

        var loaderType = typeof(App.App).Assembly.GetType("CompiledAvaloniaXaml.!XamlLoader")!;
        var load = loaderType.GetMethod("TryLoad", [typeof(IServiceProvider), typeof(string)])!;
        var styles = (Styles)load.Invoke(null, [null, "avares://Markirator.App/AppTheme.axaml"])!;
        root.Styles.Add(styles);
        helpButton.ApplyStyling();
        helpButton.ApplyTemplate();
        regularButton.ApplyStyling();

        // Act
        ((IPseudoClasses)helpButton.Classes).Set(":pointerover", state.Length > 0);
        ((IPseudoClasses)helpButton.Classes).Set(":pressed", state == ":pressed");
        helpButton.IsEnabled = isEnabled;
        var presenter = helpButton.GetVisualDescendants().OfType<ContentPresenter>().Single();

        // Assert
        Assert.That(helpButton.BorderThickness, Is.EqualTo(new Thickness(0)));
        Assert.That(presenter.BorderThickness, Is.EqualTo(new Thickness(0)));
        Assert.That(regularButton.BorderThickness, Is.EqualTo(new Thickness(1)));
    }
}
