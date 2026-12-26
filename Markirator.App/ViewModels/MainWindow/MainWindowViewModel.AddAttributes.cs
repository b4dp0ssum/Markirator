using CommunityToolkit.Mvvm.Input;
using Markirator.App.ViewModels.Files;
using Markirator.App.Views;
using Markirator.Core.UseCases.FileAttributes.AddFileAttributes;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.MainWindow;

public partial class MainWindowViewModel
{
    private bool CanAddSelectedFilesAttributes() =>
        !IsIndexing && HasSelectedFiles && _selectedFiles.All(x => x.IsIndexed);

    [RelayCommand(CanExecute = nameof(CanAddSelectedFilesAttributes))]
    private async Task AddSelectedFilesAttributesAsync()
    {
        if (!CanAddSelectedFilesAttributes() || MainWindow == null)
            return;

        // Apply to the selection captured before opening the dialog, not a later grid selection.
        var fileIds = _selectedFiles.Select(x => x.Id).Distinct().ToArray();
        var version = _filesRequestVersion;
        try
        {
            var vm = new AddAttributesDialogViewModel(fileIds.Length);
            await ShowDialogAsync(new AddAttributesDialog(vm));
            if (!vm.IsConfirmed || IsIndexing)
                return;

            var count = await RunBusyAsync("Adding attributes...", token =>
                _markiratorService.AddFileAttributes(new AddFileAttributes_Params(fileIds, vm.Result), token));
            await LoadAttributesForSelectedFile();
            await RefreshAttributeCountsAsync();
            await RefreshTagsAsync();
            if (version == _filesRequestVersion)
                SearchStatus = $"Added {count} attribute(s) to {fileIds.Length} selected file(s).";
        }
        catch (OperationCanceledException)
        {
            if (version == _filesRequestVersion)
                SearchStatus = "Adding attributes cancelled. No changes were saved.";
        }
        catch (Exception ex)
        {
            await ShowErrorDialogAsync(ex);
        }
    }
}
