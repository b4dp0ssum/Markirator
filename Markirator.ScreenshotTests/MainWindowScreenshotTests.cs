using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Markirator.ScreenshotTests;

[TestFixture]
[Category("Screenshots")]
[NonParallelizable]
public sealed class MainWindowScreenshotTests
{
    [AvaloniaTest]
    [TestCase(true, false, "main-window.png")]
    [TestCase(false, false, "main-window-no-preview.png")]
    [TestCase(true, true, "main-window-gallery-menu.png")]
    public async Task DemoGallery_SavesMainWindowScreenshot(
        bool previewVisible,
        bool galleryMenuVisible,
        string fileName)
    {
        // Arrange
        using var demo = new DemoGallery();
        var viewModel = demo.ViewModel;
        var window = ScreenshotWindow.Create(viewModel);
        MenuFlyout? galleryMenu = null;

        try
        {
            // Act
            await ScreenshotWindow.ShowAsync(window, previewVisible);
            var tree = window.FindControl<TreeView>("GalleryTreeView")!;
            var galleryItem = (TreeViewItem)tree.ContainerFromIndex(0)!;

            if (galleryMenuVisible)
            {
                galleryMenu = (MenuFlyout)galleryItem.ContextFlyout!;
                var position = galleryItem.TranslatePoint(new Avalonia.Point(210, 12), window)!.Value;
                window.MouseMove(position);
                window.MouseDown(position, MouseButton.Right);
                window.MouseUp(position, MouseButton.Right);
                ScreenshotWindow.Render(window);
            }

            using var frame = window.CaptureRenderedFrame();

            // Assert
            Assert.That(viewModel.Dialogs.IsOpen, Is.False, "Demo data must load without error dialogs.");
            Assert.That(viewModel.Files, Has.Count.EqualTo(18));
            Assert.That(viewModel.Attributes, Has.Count.EqualTo(8));
            Assert.That(viewModel.Sets, Has.Count.EqualTo(3));
            Assert.That(viewModel.IsPreviewLoading, Is.False);
            Assert.That(viewModel.PreviewImage is not null, Is.EqualTo(previewVisible));
            Assert.That(window.FindControl<Grid>("ContentGrid")!.ColumnDefinitions[0].ActualWidth,
                Is.EqualTo(ScreenshotWindow.GalleriesPanelWidth));
            Assert.That(window.FindControl<Grid>("FilesPanel")!.Bounds.Width, Is.EqualTo(ScreenshotWindow.FilesPanelWidth));
            Assert.That(window.FindControl<Grid>("AttributesPreviewPanel")!.Bounds.Width,
                Is.EqualTo(ScreenshotWindow.AttributesPreviewPanelWidth));

            AssertNestedBranchVisible(tree, "Photo Library", "Landscapes", "Mountains", "Alps");
            AssertNestedBranchVisible(
                window.FindControl<TreeView>("SetsTreeView")!,
                "Portfolio",
                "Landscapes",
                "Mountains",
                "Alps");

            var coverageColors = tree.GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(text => text.Text == "●" && text.IsEffectivelyVisible)
                .Select(text => text.Foreground)
                .OfType<ISolidColorBrush>()
                .Select(brush => brush.Color)
                .ToArray();
            Assert.That(coverageColors, Does.Contain(Color.Parse("#4CAF50")), "Include fully tagged folders.");
            Assert.That(coverageColors, Does.Contain(Color.Parse("#FFA726")), "Include partially tagged folders.");

            if (galleryMenuVisible)
            {
                Assert.That(galleryMenu!.IsOpen, Is.True, "Right-click must open the gallery context menu.");
                var menuText = window.GetVisualDescendants()
                    .OfType<TextBlock>()
                    .Select(text => text.Text)
                    .ToArray();
                Assert.That(menuText, Does.Contain("Reindex"));
                Assert.That(menuText, Does.Contain("Auto-tag (WD14)"));
                Assert.That(menuText, Does.Contain("Delete gallery"));
            }

            Assert.That(frame, Is.Not.Null, "Screenshot tests require Skia, not headless drawing.");
            Assert.That(frame!.PixelSize, Is.EqualTo(new PixelSize(ScreenshotWindow.Width, ScreenshotWindow.Height)));

            ScreenshotCapture.Save(frame, fileName);
        }
        finally
        {
            galleryMenu?.Hide();
            window.Close();
        }
    }

    private static void AssertNestedBranchVisible(TreeView tree, params string[] names)
    {
        var labels = tree.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(text => text.IsEffectivelyVisible)
            .ToArray();
        double previousX = -1;

        foreach (var name in names)
        {
            var label = labels.Single(text => text.Text == name);
            var origin = label.TranslatePoint(default, tree)!.Value;

            Assert.That(new Rect(tree.Bounds.Size).Contains(new Rect(origin, label.Bounds.Size)), Is.True,
                $"{name} must fit in the tree without scrolling.");
            Assert.That(origin.X, Is.GreaterThan(previousX), $"{name} must show the next nesting level.");

            previousX = origin.X;
        }
    }
}
