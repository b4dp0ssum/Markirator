using Avalonia.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Tagging;
using Markirator.App.Views;
using Markirator.Core.UseCases.FileAttributes.CreateOrUpdateFileAttribute;
using Markirator.Core.UseCases.FileAttributes.DeleteFileAttributesByIds;
using Markirator.Core.UseCases.FileAttributes.GetFileAttributes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.MainWindow;

public partial class MainWindowViewModel
{
    [ObservableProperty]
    private bool _isApplyingManualTag;

    public bool CanApplyManualTag => !IsApplyingManualTag && !IsIndexing && !IsSearching
        && !Dialogs.IsOpen && SelectedFile is { IsIndexed: true } file
        && ManualTaggingNavigation.IsImage(file);

    public TaggingHotkey? FindTaggingHotkey(Key key, KeyModifiers modifiers)
    {
        return TaggingHotkey.Presets.Concat(TaggingHotkey.Load(_configuration))
            .FirstOrDefault(h => TaggingHotkey.TryParse(h.Gesture, out var gesture)
                && TaggingHotkey.SameGesture(gesture!, new KeyGesture(key, modifiers)));
    }

    // Take row order from the grid view, including user-defined sorting.
    public async Task ApplyManualTagAsync(TaggingHotkey hotkey, IReadOnlyList<FileInfoViewModel> orderedFiles)
    {
        if (!CanApplyManualTag || string.IsNullOrWhiteSpace(hotkey.Name) || string.IsNullOrWhiteSpace(hotkey.Value))
            return;

        var file = SelectedFile!;
        var gallery = SelectedGallery;
        var next = ManualTaggingNavigation.FindNext(orderedFiles, file);
        IsApplyingManualTag = true;
        try
        {
            var attributes = await _markiratorService.GetFileAttributes(new GetFileAttributes_Params(file.Id));
            var isRating = string.Equals(hotkey.Name, "UserRate", StringComparison.OrdinalIgnoreCase);
            var existing = attributes.Where(a => string.Equals(a.Name, hotkey.Name, StringComparison.OrdinalIgnoreCase)
                && (isRating || string.Equals(a.Value, hotkey.Value, StringComparison.OrdinalIgnoreCase))).ToArray();
            await _markiratorService.CreateOrUpdateFileAttribute(new CreateOrUpdateFileAttribute_Params(
                existing.FirstOrDefault()?.Id, file.Id, hotkey.Name, hotkey.Value));

            // The rating is unique; for other attributes, preserve other values with the same name.
            if (existing.Length > 1)
                await _markiratorService.DeleteFileAttributesByIds(new DeleteFileAttributesByIds_Params(
                    existing.Skip(1).Select(a => a.Id).ToArray()));

            file.AttributeCount = attributes.Length - existing.Length + 1;
            // The user may have selected another file or directory while saving.
            if (SelectedFile == file && SelectedGallery == gallery)
            {
                if (next != null && Files.Contains(next))
                    SelectedFile = next;
                else
                    await LoadAttributesForSelectedFile();
            }
            await RefreshTagsAsync();
        }
        catch (Exception ex)
        {
            _log.Error(ex, "Failed to apply manual tag to {FilePath}", file.FilePath);
            await ShowErrorDialogAsync(ex);
        }
        finally
        {
            IsApplyingManualTag = false;
        }
    }

    [RelayCommand]
    private async Task OpenTaggingHotkeysAsync()
    {
        try
        {
            var vm = new TaggingHotkeysDialogViewModel(_configuration);
            var dialog = new TaggingHotkeysDialog(vm);
            await ShowDialogAsync(dialog);
        }
        catch (Exception ex)
        {
            await ShowErrorDialogAsync(ex);
        }
    }
}
