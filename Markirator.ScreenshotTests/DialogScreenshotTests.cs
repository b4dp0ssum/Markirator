using Avalonia;
using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using Markirator.App.Views;
using Markirator.App.Views.Controls;
using NSubstitute;
using SixLabors.ImageSharp.PixelFormats;
using Rectangle = SixLabors.ImageSharp.Rectangle;

namespace Markirator.ScreenshotTests;

[TestFixture]
[Category("Screenshots")]
[NonParallelizable]
public sealed class DialogScreenshotTests
{
    public static IEnumerable<TestCaseData> Scenarios()
    {
        return DialogScreenshotCases.All
            .Select(scenario => new TestCaseData(scenario.Name).SetArgDisplayNames(scenario.Name));
    }

    [Test]
    public void ApplicationDialogs_AllHaveScreenshotScenarios()
    {
        // Arrange
        var dialogTypes = typeof(MainWindow).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(OverlayDialog)))
            .ToArray();

        // Act
        var coveredTypes = DialogScreenshotCases.All
            .Select(scenario => scenario.DialogType)
            .Distinct()
            .ToArray();

        // Assert
        Assert.That(coveredTypes, Is.EquivalentTo(dialogTypes),
            "Add a screenshot scenario whenever a new application dialog is introduced.");
        Assert.That(DialogScreenshotCases.All.Select(scenario => scenario.Name), Is.Unique);
    }

    [AvaloniaTest]
    public void SettingsTabs_AllHaveScreenshotScenarios()
    {
        // Arrange
        using var gallery = new DemoGallery();
        using var demo = new DemoDialogs(gallery);
        var dialog = demo.CreateSettings();
        var tabs = dialog.GetLogicalDescendants()
            .OfType<TabItem>()
            .Select(tab => (string)tab.Header!)
            .ToArray();

        // Act
        var coveredTabs = DialogScreenshotCases.All
            .Where(scenario => scenario.DialogType == typeof(SettingsDialog))
            .Select(scenario => scenario.SettingsTab)
            .ToArray();

        // Assert
        Assert.That(coveredTabs, Is.EquivalentTo(tabs),
            "Each settings tab needs its own screenshot.");
    }

    [AvaloniaTest]
    [TestCaseSource(nameof(Scenarios))]
    public async Task DemoDialog_SavesScreenshot(string scenarioName)
    {
        // Arrange
        using var gallery = new DemoGallery();
        using var demo = new DemoDialogs(gallery);
        var scenario = DialogScreenshotCases.All.Single(candidate => candidate.Name == scenarioName);
        var dialog = scenario.Create(demo);
        // A taller host accommodates Restore and the longest Settings tab.
        // Only the dialog card is saved, so small dialogs still produce compact PNGs.
        var window = ScreenshotWindow.Create(gallery.ViewModel, height: 900);
        Task? closed = null;

        try
        {
            // Act
            await ScreenshotWindow.ShowAsync(window);
            closed = gallery.ViewModel.Dialogs.ShowAsync(dialog);
            ScreenshotWindow.Render(window);

            if (scenario.SettingsTab is { } tabHeader)
            {
                var tabs = dialog.GetVisualDescendants().OfType<TabControl>().Single();
                tabs.SelectedItem = tabs.Items.OfType<TabItem>().Single(tab => Equals(tab.Header, tabHeader));
                ScreenshotWindow.Render(window);
            }

            var host = window.FindControl<DialogOverlayHost>("DialogOverlayHost")!;
            host.FindControl<ContentControl>("DialogContent")!.Focus();
            foreach (var grid in dialog.GetVisualDescendants().OfType<DataGrid>())
            {
                var firstRow = grid.CollectionView?.Cast<object>().FirstOrDefault();
                if (firstRow != null && grid.Columns.Count > 0)
                    grid.ScrollIntoView(firstRow, grid.Columns[0]);
            }

            ScreenshotWindow.Render(window);
            var card = host.FindControl<Border>("DialogCard")!;
            var origin = card.TranslatePoint(default, window)!.Value;
            var bounds = new Rect(origin, card.Bounds.Size);
            var visibleControls = dialog.GetVisualDescendants()
                .OfType<Control>()
                .Where(control => control.IsEffectivelyVisible)
                .ToArray();
            using var frame = window.CaptureRenderedFrame();

            // Assert
            Assert.That(dialog.GetType(), Is.EqualTo(scenario.DialogType));
            Assert.That(dialog.DataContext, Is.Not.Null);
            Assert.That(gallery.ViewModel.Dialogs.ActiveDialog, Is.SameAs(dialog));
            Assert.That(closed.IsCompleted, Is.False);
            Assert.That(dialog.IsEffectivelyVisible, Is.True);
            Assert.That(window.FindControl<Border>("ContentBorder")!.IsEffectivelyEnabled, Is.False);
            Assert.That(card.Bounds.Width, Is.EqualTo(dialog.DialogWidth).Within(1));
            Assert.That(bounds.Width, Is.GreaterThan(0));
            Assert.That(bounds.Height, Is.GreaterThan(0));
            Assert.That(new Rect(window.ClientSize).Contains(bounds), Is.True, "The complete dialog must fit in the frame.");
            var title = host.FindControl<TextBlock>("HeaderTitle")!;
            var suffix = host.FindControl<TextBlock>("HeaderTitleSuffix")!;
            if (suffix.IsEffectivelyVisible)
            {
                Assert.That(suffix.Bounds.Center.Y, Is.EqualTo(title.Bounds.Center.Y).Within(0.5),
                    "Additional header text must be vertically centered with the title.");
            }
            var panelTitle = window.FindControl<TextBlock>("FilesHeaderText")!;
            Assert.That(title.IsEffectivelyVisible, Is.True, "The title must be visible.");
            Assert.That(title.Text, Is.EqualTo(dialog.Title?.ToUpperInvariant()));
            Assert.That(title.FontSize, Is.EqualTo(panelTitle.FontSize));
            Assert.That(title.FontFamily, Is.EqualTo(panelTitle.FontFamily));
            Assert.That(title.Foreground, Is.EqualTo(panelTitle.Foreground));
            Assert.That(title.Opacity, Is.EqualTo(panelTitle.Opacity));
            Assert.That(visibleControls.Any(control => HasText(control, scenario.ExpectedText)), Is.True,
                $"The visible dialog must contain '{scenario.ExpectedText}'.");
            var actionsContainer = dialog.HeaderActions!;
            Assert.That(actionsContainer.DataContext, Is.SameAs(dialog.DataContext));
            Assert.That(host.FindControl<ContentControl>("HeaderActions")!.Content, Is.SameAs(actionsContainer));
            Assert.That(visibleControls.OfType<DialogActions>(), Is.Empty, "No actions should remain in the dialog body.");
            var actionsOrigin = actionsContainer.TranslatePoint(default, window)!.Value;
            Assert.That(bounds.Contains(new Rect(actionsOrigin, actionsContainer.Bounds.Size)), Is.True,
                "Dialog action buttons must fit inside the captured card.");
            var headerBounds = new Rect(
                host.FindControl<ContentControl>("HeaderActions")!.TranslatePoint(default, window)!.Value,
                host.FindControl<ContentControl>("HeaderActions")!.Bounds.Size);
            var actionButtons = actionsContainer.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => button.IsEffectivelyVisible)
                .ToArray();
            Assert.That(actionButtons, Is.Not.Empty);
            foreach (var button in actionButtons)
            {
                var buttonOrigin = button.TranslatePoint(default, window)!.Value;
                Assert.That(bounds.Contains(new Rect(buttonOrigin, button.Bounds.Size)), Is.True);

                Assert.That(headerBounds.Contains(new Rect(buttonOrigin, button.Bounds.Size)), Is.True,
                    $"{scenario.Name}: every action button must fit inside the header.");
                Assert.That(button.Classes, Does.Contain("icon-action"));
                Assert.That(button.Command, Is.Not.Null, $"{scenario.Name}: header commands must remain bound.");
                Assert.That(button.BorderThickness, Is.EqualTo(new Thickness(0)));
                Assert.That(button.Content, Is.TypeOf<TextBlock>());
                Assert.That(((TextBlock)button.Content!).Text, Is.Not.Empty);
                Assert.That(ToolTip.GetTip(button), Is.EqualTo(AutomationProperties.GetName(button)));
            }

            Assert.That(demo.Service.ReceivedCalls(), Is.Empty, "Screenshots must not invoke application operations.");
            Assert.That(demo.PathPicker.ReceivedCalls(), Is.Empty, "Native pickers must not be opened.");
            Assert.That(File.Exists(demo.SettingsPath), Is.False, "Screenshots must not save settings.");
            Assert.That(frame, Is.Not.Null);
            Assert.That(frame!.PixelSize, Is.EqualTo(new PixelSize(ScreenshotWindow.Width, 900)));

            if (scenario.IsProcessing)
            {
                var actions = (ProcessingDialogActions)dialog.HeaderActions!;
                Assert.That(actions.ShowStop, Is.True);
                Assert.That(dialog.CanDismiss, Is.False);
            }

            var crop = new Rectangle(
                (int)Math.Floor(bounds.X * window.RenderScaling),
                (int)Math.Floor(bounds.Y * window.RenderScaling),
                (int)Math.Ceiling(bounds.Width * window.RenderScaling),
                (int)Math.Ceiling(bounds.Height * window.RenderScaling));
            var outline = (ISolidColorBrush)host.FindControl<Border>("DialogFrame")!.BorderBrush!;
            var outlineColor = new Rgba32(outline.Color.R, outline.Color.G, outline.Color.B, outline.Color.A);
            ScreenshotCapture.Save(
                frame,
                Path.Combine("dialogs", $"{scenario.Name}.png"),
                crop,
                outlineColor);
        }
        finally
        {
            try
            {
                DemoDialogs.ResetProcessing(dialog);
                dialog.Close();

                if (closed != null)
                    await closed.WaitAsync(TimeSpan.FromSeconds(5));
            }
            finally
            {
                window.Close();
            }
        }
    }

    private static bool HasText(Control control, string expectedText)
    {
        return control switch
        {
            TextBlock text => text.Text?.Contains(expectedText, StringComparison.Ordinal) == true,
            TextBox text => text.Text?.Contains(expectedText, StringComparison.Ordinal) == true,
            ComboBox comboBox => comboBox.PlaceholderText == expectedText,
            _ => false
        };
    }
}
