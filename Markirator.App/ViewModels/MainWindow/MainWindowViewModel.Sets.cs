using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.Sets;
using Markirator.App.Views;
using Markirator.Core.UseCases.Sets.AddFilesToSet;
using Markirator.Core.UseCases.Sets.CreateSet;
using Markirator.Core.UseCases.Sets.DeleteSet;
using Markirator.Core.UseCases.Sets.DuplicateSet;
using Markirator.Core.UseCases.Sets.GetSetFiles;
using Markirator.Core.UseCases.Sets.GetSets;
using Markirator.Core.UseCases.Sets.MoveSet;
using Markirator.Core.UseCases.Sets.RemoveFilesFromSet;
using Markirator.Core.UseCases.Sets.RenameSet;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.MainWindow;

public partial class MainWindowViewModel
{
    private long _setsRequestVersion;

    [ObservableProperty]
    private ObservableCollection<SetNodeViewModel> _sets = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddRootSetCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddFilesToSetCommand))]
    private Guid? _setsGalleryId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSetOpen))]
    [NotifyCanExecuteChangedFor(nameof(RemoveFilesFromSetCommand))]
    [NotifyCanExecuteChangedFor(nameof(FilterByTagsCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenFileSearchCommand))]
    [NotifyCanExecuteChangedFor(nameof(SearchByDescriptionCommand))]
    private SetNodeViewModel? _selectedSet;

    public bool IsSetOpen => SelectedSet != null && !IsSearchMode;

    [ObservableProperty]
    private bool _isRootSetDropTarget;

    public bool CanDragSet(SetNodeViewModel? set) =>
        CanUseSet(set) && Sets.SelectMany(x => x.DescendantsAndSelf()).Any(x => x.Id == set!.Id);

    public bool CanMoveSet(SetNodeViewModel? set, SetNodeViewModel? parent)
    {
        if (!CanDragSet(set) || (parent != null && !CanDragSet(parent)))
            return false;
        var current = Sets.SelectMany(x => x.DescendantsAndSelf()).Single(x => x.Id == set!.Id);
        return current.ParentId != parent?.Id
            && (parent == null || !current.DescendantsAndSelf().Any(x => x.Id == parent.Id));
    }

    public bool PreviewSetMove(SetNodeViewModel? set, SetNodeViewModel? parent)
    {
        ClearSetDropTarget();
        if (!CanMoveSet(set, parent))
            return false;
        if (parent == null)
            IsRootSetDropTarget = true;
        else
            parent.IsDropTarget = true;
        return true;
    }

    public void ClearSetDropTarget()
    {
        IsRootSetDropTarget = false;
        foreach (var node in Sets.SelectMany(x => x.DescendantsAndSelf()))
            node.IsDropTarget = false;
    }

    public async Task MoveSetAsync(SetNodeViewModel set, SetNodeViewModel? parent)
    {
        ClearSetDropTarget();
        if (!CanMoveSet(set, parent))
            return;
        try
        {
            await RunBusyAsync("Moving set...",
                token => _markiratorService.MoveSet(new MoveSet_Params(set.GalleryId, set.Id, parent?.Id), token));
            if (SetsGalleryId == set.GalleryId)
                await RefreshSetsAsync(revealId: set.Id);
        }
        catch (OperationCanceledException)
        {
            // The repository transaction leaves the original hierarchy intact.
        }
        catch (InvalidOperationException ex)
        {
            await ShowDialogAsync(new ErrorDialog(ex.Message, string.Empty, isWarning: true, warningTitle: "Sets"));
        }
        catch (Exception ex)
        {
            await ShowErrorDialogAsync(ex);
        }
    }

    public void ActivateSetNode(SetNodeViewModel node)
    {
        if (SelectedSet == node && (IsSearchMode || IsSearching))
        {
            SearchQuery = string.Empty;
            RunDetached(LoadSetFilesAsync(), nameof(LoadSetFilesAsync));
        }
    }

    public void ActivateGalleryNode(GalleryNodeViewModel node)
    {
        if (SelectedGallery == node && SelectedSet != null)
        {
            SelectedSet = null;
            SearchQuery = string.Empty;
            LoadFilesForSelectedDirectoryNode();
        }
    }

    partial void OnSelectedSetChanged(SetNodeViewModel? value)
    {
        ++_filesRequestVersion;
        if (value == null)
            return;
        SearchQuery = string.Empty;
        RunDetached(LoadSetFilesAsync(), nameof(LoadSetFilesAsync));
    }

    private void UpdateSetsGallery()
    {
        var id = SelectedGallery is { } node ? FindRootGallery(node)?.Id : null;
        if (id == SetsGalleryId)
            return;
        ++_setsRequestVersion;
        ClearSetDropTarget();
        SetsGalleryId = id;
        Sets.Clear();
        if (id.HasValue)
            RunDetached(RefreshSetsAsync(), nameof(RefreshSetsAsync));
    }

    internal async Task RefreshSetsAsync(Guid? selectId = null, Guid? revealId = null)
    {
        if (SetsGalleryId is not { } galleryId)
            return;
        var version = ++_setsRequestVersion;
        try
        {
            var sets = await _markiratorService.GetSets(new GetSets_Params(galleryId));
            if (version != _setsRequestVersion || SetsGalleryId != galleryId)
                return;
            var selectedId = selectId ?? SelectedSet?.Id;
            var expanded = Sets.SelectMany(x => x.DescendantsAndSelf()).ToDictionary(x => x.Id, x => x.IsExpanded);
            var roots = SetNodeViewModel.BuildTree(sets);
            foreach (var node in roots.SelectMany(x => x.DescendantsAndSelf()))
            {
                if (expanded.TryGetValue(node.Id, out var value))
                    node.IsExpanded = value;
                if (revealId.HasValue && node.Children.SelectMany(x => x.DescendantsAndSelf()).Any(x => x.Id == revealId))
                    node.IsExpanded = true;
            }
            var hadSelection = SelectedSet != null;
            // Replace the collection in one notification: do not lose the selected ID on Clear().
            Sets = new ObservableCollection<SetNodeViewModel>(roots);
            SelectedSet = roots.SelectMany(x => x.DescendantsAndSelf()).FirstOrDefault(x => x.Id == selectedId);
            if (hadSelection && SelectedSet == null)
                LoadFilesForSelectedDirectoryNode();
        }
        catch (Exception ex)
        {
            if (version == _setsRequestVersion)
                await ShowErrorDialogAsync(ex);
        }
    }

    internal async Task LoadSetFilesAsync()
    {
        var version = ++_filesRequestVersion;
        var set = SelectedSet;
        ClearImageGroups();
        IsSearching = false;
        IsSearchMode = false;
        AppliedSearch = null;
        SearchStatus = string.Empty;
        Files.Clear();
        Attributes.Clear();
        SelectedFile = null;
        UpdateSelectedFiles([]);
        UpdateSelectedAttributes([]);
        if (set == null || set.GalleryId != SetsGalleryId || !set.IsLeaf)
            return;
        try
        {
            var files = await _markiratorService.GetSetFiles(new GetSetFiles_Params(set.GalleryId, set.Id));
            if (version != _filesRequestVersion)
                return;
            foreach (var file in files)
                Files.Add(new FileInfoViewModel(file));
            await RefreshAttributeCountsAsync();
        }
        catch (Exception ex)
        {
            if (version == _filesRequestVersion)
                await ShowErrorDialogAsync(ex);
        }
    }

    private bool CanAddRootSet() => !IsIndexing && SetsGalleryId.HasValue;
    private bool CanUseSet(SetNodeViewModel? set) => !IsIndexing && set != null && set.GalleryId == SetsGalleryId;
    private bool CanAddFilesToSet() => !IsIndexing && SetsGalleryId.HasValue && HasSelectedFiles && _selectedFiles.All(x => x.IsIndexed);
    private bool CanRemoveFilesFromSet() => !IsIndexing && IsSetOpen && HasSelectedFiles;

    [RelayCommand(CanExecute = nameof(CanAddRootSet))]
    private Task AddRootSetAsync() => CreateSetAsync(null);

    [RelayCommand(CanExecute = nameof(CanUseSet))]
    private Task AddChildSetAsync(SetNodeViewModel? set) => CreateSetAsync(set);

    private async Task CreateSetAsync(SetNodeViewModel? parent)
    {
        if (SetsGalleryId is not { } galleryId || (parent != null && !CanUseSet(parent)))
            return;
        try
        {
            if (parent != null)
            {
                var files = await _markiratorService.GetSetFiles(new GetSetFiles_Params(galleryId, parent.Id));
                if (files.Length > 0)
                {
                    await ShowDialogAsync(new ErrorDialog(
                        "Remove all files from this set before creating a nested set.", string.Empty, isWarning: true, warningTitle: "Sets"));
                    return;
                }
            }
            var dialog = new SetEditorDialog(parent == null ? "Create root set" : "Create nested set");
            await ShowDialogAsync(dialog);
            if (dialog.DataContext is not SetEditorDialogViewModel { IsConfirmed: true } vm || IsIndexing || SetsGalleryId != galleryId)
                return;
            var created = await _markiratorService.CreateSet(new CreateSet_Params(galleryId, parent?.Id, vm.Name));
            if (SetsGalleryId == galleryId)
                await RefreshSetsAsync(created.Id);
        }
        catch (Exception ex)
        {
            await ShowErrorDialogAsync(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanUseSet))]
    private async Task RenameSetAsync(SetNodeViewModel? set)
    {
        if (!CanUseSet(set))
            return;
        try
        {
            var dialog = new SetEditorDialog("Rename set", set!.Name);
            await ShowDialogAsync(dialog);
            if (dialog.DataContext is not SetEditorDialogViewModel { IsConfirmed: true } vm || !CanUseSet(set))
                return;
            await _markiratorService.RenameSet(new RenameSet_Params(set.GalleryId, set.Id, vm.Name));
            if (CanUseSet(set))
                await RefreshSetsAsync();
        }
        catch (Exception ex)
        {
            await ShowErrorDialogAsync(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanUseSet))]
    private async Task DeleteSetAsync(SetNodeViewModel? set)
    {
        if (!CanUseSet(set))
            return;
        try
        {
            var dialog = new ConfirmDialog($"Delete set \"{set!.FullPath}\" and all nested sets? Files will not be deleted.");
            await ShowDialogAsync(dialog);
            if (dialog.DataContext is not ConfirmDialogViewModel { IsConfirmed: true } || !CanUseSet(set))
                return;
            await _markiratorService.DeleteSet(new DeleteSet_Params(set.GalleryId, set.Id));
            if (CanUseSet(set))
                await RefreshSetsAsync();
        }
        catch (Exception ex)
        {
            await ShowErrorDialogAsync(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanUseSet))]
    private async Task DuplicateSetAsync(SetNodeViewModel? set)
    {
        if (!CanUseSet(set))
            return;
        try
        {
            var request = new DuplicateSet_Params(set!.GalleryId, set.Id);
            var copy = await RunBusyAsync(
                "Duplicating set...",
                token => _markiratorService.DuplicateSet(request, token));
            if (CanUseSet(set))
                await RefreshSetsAsync(copy.Id);
        }
        catch (OperationCanceledException)
        {
            // The repository transaction rolls back the incomplete copy.
        }
        catch (Exception ex)
        {
            await ShowErrorDialogAsync(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanAddFilesToSet))]
    private async Task AddFilesToSetAsync()
    {
        if (!CanAddFilesToSet() || SetsGalleryId is not { } galleryId)
            return;
        var ids = _selectedFiles.Select(x => x.Id).ToArray();
        try
        {
            // Read fresh leaves; the tree may have been changed by another operation.
            var sets = await _markiratorService.GetSets(new GetSets_Params(galleryId));
            if (SetsGalleryId != galleryId)
                return;
            if (sets.Length == 0)
            {
                await ShowDialogAsync(new ErrorDialog("Create a set in the current gallery first.", string.Empty, isWarning: true, warningTitle: "Sets"));
                return;
            }
            var dialog = new SelectSetDialog(SetNodeViewModel.BuildTree(sets));
            await ShowDialogAsync(dialog);
            if (dialog.DataContext is not SelectSetDialogViewModel { IsConfirmed: true, SelectedSet: { } target }
                || SetsGalleryId != galleryId)
                return;
            await AddFilesToSetAndRefreshAsync(new AddFilesToSet_Params(galleryId, target.Id, ids));
        }
        catch (Exception ex)
        {
            await ShowErrorDialogAsync(ex);
        }
    }

    // Keep batch execution separate from the picker so it can also be tested without a window.
    internal async Task AddFilesToSetAndRefreshAsync(AddFilesToSet_Params request)
    {
        if (IsIndexing || SetsGalleryId != request.GalleryId)
            return;
        try
        {
            await RunBusyAsync(
                "Adding files to set...",
                token => _markiratorService.AddFilesToSet(request, token));
        }
        catch (OperationCanceledException)
        {
            // The repository transaction rolls back the incomplete batch.
            return;
        }
        if (SetsGalleryId == request.GalleryId && SelectedSet?.Id == request.SetId && IsSetOpen)
            await LoadSetFilesAsync();
    }

    [RelayCommand(CanExecute = nameof(CanRemoveFilesFromSet))]
    private async Task RemoveFilesFromSetAsync()
    {
        if (!CanRemoveFilesFromSet() || SelectedSet is not { } set)
            return;
        var ids = _selectedFiles.Select(x => x.Id).ToArray();
        try
        {
            var dialog = new ConfirmDialog($"Are you sure you want to remove {ids.Length} file(s) from set \"{set.Name}\"?");
            await ShowDialogAsync(dialog);
            if (dialog.DataContext is not ConfirmDialogViewModel { IsConfirmed: true } || IsIndexing)
                return;
            await _markiratorService.RemoveFilesFromSet(new RemoveFilesFromSet_Params(set.GalleryId, set.Id, ids));
            if (SelectedSet?.Id == set.Id && IsSetOpen)
                await LoadSetFilesAsync();
        }
        catch (Exception ex)
        {
            await ShowErrorDialogAsync(ex);
        }
    }
}
