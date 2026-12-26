using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.Views;
using Markirator.Core.UseCases.Files.CopyFiles;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.MainWindow;

public partial class MainWindowViewModel
{
    private bool CanCopySelectedFiles() => !IsIndexing && HasSelectedFiles;

    [RelayCommand(CanExecute = nameof(CanCopySelectedFiles))]
    private async Task CopySelectedFilesAsync()
    {
        if (!CanCopySelectedFiles() || MainWindow is not { } window)
            return;

        // Keep the selection made before opening the picker, even if the grid changes.
        var paths = _selectedFiles.Select(x => x.FilePath).ToArray();
        var version = _filesRequestVersion;
        var reportProgress = true;
        try
        {
            var folders = await window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Copy selected files to folder",
                AllowMultiple = false
            });
            if (folders.Count == 0 || IsIndexing)
                return;
            var destination = folders[0].TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(destination))
                throw new InvalidOperationException("Select a local destination folder.");

            var progress = new Progress<float>(value =>
            {
                if (!reportProgress || !IsIndexing)
                    return;
                IsIndexIndeterminate = false;
                IndexProgress = value;
            });
            var result = await RunBusyAsync("Copying files...", token =>
                _markiratorService.CopyFiles(new CopyFiles_Params(paths, destination, progress), token));
            reportProgress = false;
            var summary = $"Copied {result.CopiedCount} file(s). Failed: {result.Errors.Length}.";
            if (version == _filesRequestVersion)
                SearchStatus = summary;
            if (result.Errors.Length > 0)
                await ShowDialogAsync(new ErrorDialog(summary, string.Join(Environment.NewLine, result.Errors),
                    isWarning: true, warningTitle: "Copy files"));
        }
        catch (OperationCanceledException)
        {
            if (version == _filesRequestVersion)
                SearchStatus = "Copying cancelled. Completed copies have been kept.";
        }
        catch (Exception ex)
        {
            await ShowErrorDialogAsync(ex);
        }
        finally
        {
            reportProgress = false;
        }
    }
}
