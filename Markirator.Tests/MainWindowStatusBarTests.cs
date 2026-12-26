using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Markirator.App.ViewModels.MainWindow;
using Markirator.App.Views;
using Markirator.Core;
using Markirator.Core.GalleryManagement.Model;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public sealed class MainWindowStatusBarTests
{
    [AvaloniaTest]
    [TestCase("")]
    [TestCase("Searching...")]
    public void SearchSummary_IsCenteredInFilesStatusBarAndMatchesIdleStatusText(string searchStatus)
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var viewModel = CreateViewModel(configuration);
        viewModel.SearchStatus = searchStatus;
        viewModel.IsSearching = !string.IsNullOrEmpty(searchStatus);

        var window = new MainWindow { DataContext = viewModel };
        window.Styles.Add(new FluentTheme());

        var loaderType = typeof(App.App).Assembly.GetType("CompiledAvaloniaXaml.!XamlLoader")!;
        var load = loaderType.GetMethod("TryLoad", [typeof(IServiceProvider), typeof(string)])!;
        var styles = (Styles)load.Invoke(null, [null, "avares://Markirator.App/AppTheme.axaml"])!;
        window.Styles.Add(styles);
        window.Resources["BaseFontFamily"] = FontFamily.Default;
        window.Resources["BoldFontFamily"] = FontFamily.Default;

        var summary = window.FindControl<TextBlock>("SearchSummaryText")!;
        var idle = window.FindControl<TextBlock>("IdleStatusText")!;
        var filesStatusBar = window.FindControl<Border>("FilesStatusBar")!;
        var status = window.FindControl<TextBlock>("FilesSearchStatusText")!;
        var count = window.FindControl<TextBlock>("FilesCountStatusText")!;
        var progress = window.FindControl<ProgressBar>("SearchProgressBar")!;

        try
        {
            // Act
            window.Show();
            window.UpdateLayout();
            var statusBarContent = (Grid)summary.Parent!;
            var visibleStatus = viewModel.IsSearching ? status : count;

            // Assert
            Assert.That(summary.Text, Is.EqualTo(viewModel.SearchSummary));
            Assert.That(ToolTip.GetTip(summary), Is.EqualTo(viewModel.SearchSummary));
            Assert.That(statusBarContent.Parent, Is.SameAs(filesStatusBar));
            Assert.That(Grid.GetColumn(summary), Is.Zero);
            Assert.That(summary.VerticalAlignment, Is.EqualTo(Avalonia.Layout.VerticalAlignment.Center));
            Assert.That(summary.Bounds.Center.Y, Is.EqualTo(statusBarContent.Bounds.Height / 2).Within(1));
            Assert.That(summary.Foreground, Is.EqualTo(idle.Foreground));
            Assert.That(summary.Opacity, Is.EqualTo(idle.Opacity));
            Assert.That(summary.Bounds.Width, Is.GreaterThan(0));
            Assert.That(summary.Bounds.Right, Is.LessThanOrEqualTo(visibleStatus.Bounds.Left));
            Assert.That(visibleStatus.IsVisible, Is.True);
            Assert.That(Grid.GetColumn(visibleStatus), Is.EqualTo(1));
            Assert.That(Grid.GetColumn(progress), Is.EqualTo(2));
            Assert.That(progress.IsVisible, Is.EqualTo(viewModel.IsSearching));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public void MainStatusBar_SpansWindowBelowAllPanels()
    {
        // Arrange
        var window = new MainWindow();
        var root = window.FindControl<Grid>("RootGrid")!;
        var content = window.FindControl<Border>("ContentBorder")!;
        var statusBar = window.FindControl<Border>("MainStatusBar")!;
        var overlay = window.FindControl<DialogOverlayHost>("DialogOverlayHost")!;

        try
        {
            // Act
            window.Show();
            window.UpdateLayout();

            // Assert
            Assert.That(statusBar.Parent, Is.SameAs(root));
            Assert.That(Grid.GetRow(statusBar), Is.EqualTo(1));
            Assert.That(statusBar.Bounds.Width, Is.EqualTo(root.Bounds.Width));
            Assert.That(statusBar.Bounds.Top, Is.EqualTo(content.Bounds.Bottom));
            Assert.That(statusBar.Bounds.Bottom, Is.EqualTo(root.Bounds.Height));
            Assert.That(window.FindControl<Border>("GalleriesStatusBar"), Is.Null);
            Assert.That(window.FindControl<Border>("FilesStatusBar"), Is.Not.Null);
            Assert.That(Grid.GetRowSpan(overlay), Is.EqualTo(root.RowDefinitions.Count));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public void IndexingState_UpdatesGlobalStatusProgressAndStopButton()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var viewModel = CreateViewModel(configuration);
        var window = new MainWindow { DataContext = viewModel };
        var status = window.FindControl<TextBlock>("OperationStatusText")!;
        var idle = window.FindControl<TextBlock>("IdleStatusText")!;
        var progress = window.FindControl<ProgressBar>("IndexingProgressBar")!;
        var stop = window.FindControl<Button>("CancelIndexingButton")!;

        try
        {
            // Act
            viewModel.IndexStatus = "Indexing gallery...";
            viewModel.IndexProgress = 42;
            viewModel.IsIndexIndeterminate = true;
            viewModel.IsIndexing = true;

            // Assert
            Assert.That(status.Text, Is.EqualTo(viewModel.IndexStatus));
            Assert.That(status.IsVisible, Is.True);
            Assert.That(idle.IsVisible, Is.False);
            Assert.That(progress.IsVisible, Is.True);
            Assert.That(progress.Value, Is.EqualTo(42));
            Assert.That(progress.IsIndeterminate, Is.True);
            Assert.That(stop.IsVisible, Is.True);
            Assert.That(stop.Command, Is.SameAs(viewModel.CancelIndexingCommand));

            // Act
            viewModel.IsIndexIndeterminate = false;
            viewModel.IsIndexing = false;

            // Assert
            Assert.That(status.IsVisible, Is.False);
            Assert.That(idle.IsVisible, Is.True);
            Assert.That(idle.Text, Is.EqualTo("Ready"));
            Assert.That(progress.IsVisible, Is.False);
            Assert.That(progress.IsIndeterminate, Is.False);
            Assert.That(stop.IsVisible, Is.False);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public async Task OpenDialog_DisablesGlobalStatusBarUntilClosed()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var viewModel = CreateViewModel(configuration);
        var window = new MainWindow { DataContext = viewModel };
        var statusBar = window.FindControl<Border>("MainStatusBar")!;
        var dialog = new ConfirmDialog();

        try
        {
            // Act
            var completion = viewModel.Dialogs.ShowAsync(dialog);

            // Assert
            Assert.That(statusBar.IsEnabled, Is.False);

            // Act
            dialog.Close();
            await completion;

            // Assert
            Assert.That(statusBar.IsEnabled, Is.True);
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    private static MainWindowViewModel CreateViewModel(IConfigurationRoot configuration)
    {
        var service = Substitute.For<IMarkiratorService>();
        service.GetAllGalleries().Returns(Task.FromResult(Array.Empty<Gallery>()));
        service.GetAllTags().Returns(Task.FromResult(Array.Empty<string>()));

        return new MainWindowViewModel(service, configuration);
    }
}
