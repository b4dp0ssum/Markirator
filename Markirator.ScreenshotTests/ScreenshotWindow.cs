using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Markirator.App.ViewModels.MainWindow;
using Markirator.App.Views;
using PropertyChangedEventArgs = System.ComponentModel.PropertyChangedEventArgs;

namespace Markirator.ScreenshotTests;

internal static class ScreenshotWindow
{
    public const int Width = 1000;
    public const int Height = 620;
    public const int GalleriesPanelWidth = 240;
    public const int FilesPanelWidth = 340;
    public const int AttributesPreviewPanelWidth = Width - GalleriesPanelWidth - FilesPanelWidth;

    public static MainWindow Create(MainWindowViewModel viewModel, int height = Height)
    {
        var window = new MainWindow
        {
            DataContext = viewModel,
            Width = Width,
            Height = height
        };
        // Match user-resized horizontal splitters independently of production defaults.
        window.FindControl<Grid>("ContentGrid")!.ColumnDefinitions[0].Width = new GridLength(GalleriesPanelWidth);
        window.FindControl<Grid>("RightPanel")!.ColumnDefinitions[0].Width = new GridLength(FilesPanelWidth);

        // Match a user-resized splitter: keep all eight attributes visible in the compact frame.
        window.FindControl<Grid>("AttributesPreviewPanel")!.RowDefinitions[0].Height = new GridLength(286);

        return window;
    }

    public static async Task ShowAsync(MainWindow window, bool previewVisible = true)
    {
        window.Show();
        var tree = window.FindControl<TreeView>("GalleryTreeView")!;
        tree.ExpandSubTree((TreeViewItem)tree.ContainerFromIndex(0)!);
        var viewModel = (MainWindowViewModel)window.DataContext!;

        if (previewVisible)
            await LoadPreviewAsync(viewModel);

        Render(window);
    }

    public static void Render(MainWindow window)
    {
        // Layout and compositor commits can enqueue more work. A single tick may
        // still contain the previous frame, before the overlay or its table appeared.
        for (int frame = 0; frame < 10; frame++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            if (frame > 0 && !Dispatcher.UIThread.HasJobsWithPriority(DispatcherPriority.SystemIdle))
                break;
        }

        Dispatcher.UIThread.RunJobs();
    }

    private static async Task LoadPreviewAsync(MainWindowViewModel viewModel)
    {
        var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnPropertyChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(MainWindowViewModel.IsPreviewLoading) && !viewModel.IsPreviewLoading)
                loaded.TrySetResult();
        }

        viewModel.PropertyChanged += OnPropertyChanged;
        try
        {
            viewModel.IsPreviewVisible = true;
            await loaded.Task.WaitAsync(TimeSpan.FromSeconds(15));
        }
        finally
        {
            viewModel.PropertyChanged -= OnPropertyChanged;
        }
    }
}
