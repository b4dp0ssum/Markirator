using CommunityToolkit.Mvvm.Input;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Galleries;
using Markirator.App.Views;
using Markirator.Core.UseCases.Tools.Targets;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.MainWindow;

public partial class MainWindowViewModel
{
    [RelayCommand(CanExecute = nameof(CanExecuteWhileIdle))]
    private Task RestoreAsync(GalleryNodeViewModel? node) =>
        node == null ? Task.CompletedTask : ShowRestoreAsync(new Targets(
            node.IsGallery ? [node.Id] : null, node.IsGallery ? null : [node.Id], null));

    private bool CanRestoreFiles(FileInfoViewModel? file) => !IsIndexing && (file != null || HasSelectedFiles);

    [RelayCommand(CanExecute = nameof(CanRestoreFiles))]
    private Task RestoreFilesAsync(FileInfoViewModel? file)
    {
        // Right-click outside the current selection must operate on the clicked file.
        var ids = file != null && !_selectedFiles.Any(x => x.Id == file.Id)
            ? new[] { file.Id }
            : _selectedFiles.Select(x => x.Id).ToArray();
        return ids.Length == 0 ? Task.CompletedTask : ShowRestoreAsync(new Targets(null, null, ids));
    }

    private async Task ShowRestoreAsync(Targets targets)
    {
        try
        {
            var scopes = await _markiratorService.GetRestoreScopes();
            var dialog = new RestoreDialog(_markiratorService, targets, scopes);
            await ShowDialogAsync(dialog);
        }
        catch (Exception ex)
        {
            await ShowErrorDialogAsync(ex);
        }
        finally
        {
            await LoadAttributesForSelectedFile();
            await RefreshAttributeCountsAsync();
            await RefreshTagsAsync();
        }
    }
}
