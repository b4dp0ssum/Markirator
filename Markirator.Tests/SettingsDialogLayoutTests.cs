using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.NUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.ViewModels.Settings;
using Markirator.App.Views;
using Microsoft.Extensions.Configuration;

namespace Markirator.Tests;

[TestFixture]
public class SettingsDialogLayoutTests
{
    [AvaloniaTest]
    public void OpenSettings_TabStripFillsContentWidthWithoutTopInset()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var viewModel = new SettingsDialogViewModel(configuration);
        var dialog = new SettingsDialog(viewModel);
        var state = new DialogOverlayViewModel();
        var root = new Border { Child = new DialogOverlayHost { DataContext = state } };
        root.Styles.Add(new FluentTheme());
        root.Styles.Add(new StyleInclude(new Uri("avares://Markirator.Tests/"))
        {
            Source = new Uri("avares://Markirator.App/AppTheme.axaml")
        });
        root.Resources["BaseFontFamily"] = FontFamily.Default;
        root.Resources["BoldFontFamily"] = FontFamily.Default;
        var window = new Window { Content = root, Width = 1000, Height = 700 };
        _ = state.ShowAsync(dialog);
        window.Show();

        try
        {
            // Act
            window.UpdateLayout();
            var form = (Grid)dialog.Content!;
            var tabs = form.Children.OfType<TabControl>().Single();
            var presenter = tabs.GetVisualDescendants().OfType<ItemsPresenter>().Single();
            var strip = (Border)presenter.GetVisualParent()!;
            var content = (Grid)tabs.SelectedContent!;
            var errors = form.Children.OfType<Grid>().Single();

            // Assert
            Assert.That(form.Margin, Is.EqualTo(new Thickness(0, 0, 0, 16)));
            Assert.That(strip.TranslatePoint(default, dialog), Is.EqualTo(default(Point)));
            Assert.That(strip.Bounds.Width, Is.EqualTo(dialog.Bounds.Width));
            Assert.That(content.Margin, Is.EqualTo(new Thickness(16, 4, 16, 0)));
            Assert.That(errors.IsVisible, Is.False);

            // Act
            viewModel.ErrorMessage = "Settings could not be saved.";
            window.UpdateLayout();

            // Assert
            Assert.That(errors.IsEffectivelyVisible, Is.True);
            Assert.That(errors.Margin, Is.EqualTo(new Thickness(16, 6, 16, 0)));
            Assert.That(strip.TranslatePoint(default, dialog), Is.EqualTo(default(Point)));
            Assert.That(strip.Bounds.Width, Is.EqualTo(dialog.Bounds.Width));
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }
}
