using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Search;
using Markirator.App.Views;
using Markirator.Core.UseCases.Complex.FilterFilesByTags;
using Markirator.Core.UseCases.Complex.SearchByDescription;
using Markirator.Core.UseCases.Complex.SearchByFace;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.MainWindow;

public partial class MainWindowViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SearchSummary))]
    [NotifyPropertyChangedFor(nameof(IsScoreVisible))]
    private FileSearchParameters? _appliedSearch;

    public string SearchSummary
    {
        get
        {
            return AppliedSearch?.Summary
                ?? (IsSearchMode ? "Temporary image groups" : "No search or filter applied");
        }
    }

    public bool CanClearSearch => IsSearchMode || IsSearching;

    private bool CanOpenFileSearch()
    {
        return SelectedGallery != null
            && SelectedSet == null
            && !IsSearching;
    }

    internal FileSearchDialogViewModel CreateFileSearchDialogViewModel()
    {
        var current = AppliedSearch ?? new FileSearchParameters(
            FileSearchType.Description,
            ScoreThreshold: SearchScoreThreshold);

        return new FileSearchDialogViewModel(
            current,
            canFilterByTags: SelectedGallery != null && SelectedSet == null,
            scope: SelectedGallery?.Path ?? string.Empty,
            allTags: AllTags,
            pathPicker: _pathPicker);
    }

    [RelayCommand(CanExecute = nameof(CanOpenFileSearch))]
    private async Task OpenFileSearchAsync()
    {
        if (!CanOpenFileSearch())
            return;

        var version = _filesRequestVersion;
        var vm = CreateFileSearchDialogViewModel();
        await ShowDialogAsync(new FileSearchDialog(vm));
        if (vm.Result == null || version != _filesRequestVersion)
            return;

        await ApplyFileSearchAsync(vm.Result);
    }

    internal async Task ApplyFileSearchAsync(FileSearchParameters parameters)
    {
        var gallery = SelectedGallery;
        if (gallery == null
            || SelectedSet != null
            || IsSearching
            || (parameters.Type != FileSearchType.Face && string.IsNullOrWhiteSpace(parameters.Query))
            || (parameters.Type == FileSearchType.Face && string.IsNullOrWhiteSpace(parameters.ImagePath)))
            return;

        parameters = parameters with { Scope = gallery.Path };
        var version = ++_filesRequestVersion;
        var previousStatus = SearchStatus;
        IsSearching = true;
        SearchStatus = parameters.Type switch
        {
            FileSearchType.Tags => "Filtering by tags...",
            FileSearchType.Face => "Searching by face...",
            _ => "Searching..."
        };

        try
        {
            FileInfoViewModel[] results;
            string status;
            if (parameters.Type == FileSearchType.Tags)
            {
                var files = await _markiratorService.FilterFilesByTags(new FilterFilesByTags_Params(
                    [],
                    parameters.Query,
                    GalleryId: gallery.IsGallery ? gallery.Id : null,
                    DirectoryId: gallery.IsGallery ? null : gallery.Id,
                    IncludeSubdirectories: parameters.IncludeSubdirectories));
                results = files.Select(file => new FileInfoViewModel(file)).ToArray();
                status = $"{files.Length} file(s) matching tags: {parameters.Query}";
            }
            else
            {
                var galleryId = gallery.IsGallery ? gallery.Id : (Guid?)null;
                var directoryId = gallery.IsGallery ? null : (Guid?)gallery.Id;
                var hits = parameters.Type == FileSearchType.Face
                    ? await _markiratorService.SearchByFace(new SearchByFace_Params(
                        parameters.ImagePath,
                        parameters.ScoreThreshold,
                        GalleryId: galleryId,
                        DirectoryId: directoryId,
                        IncludeSubdirectories: parameters.IncludeSubdirectories))
                    : await _markiratorService.SearchByDescription(new SearchByDescription_Params(
                        parameters.Query,
                        parameters.ScoreThreshold,
                        GalleryId: galleryId,
                        DirectoryId: directoryId,
                        IncludeSubdirectories: parameters.IncludeSubdirectories));
                results = hits
                    .Select(hit => new FileInfoViewModel(
                        hit.FileInfo ?? Core.GalleryManagement.Model.FileInfo.Build(Guid.Empty, Guid.Empty, hit.FilePath),
                        hit.Score,
                        hit.Description))
                    .ToArray();
                var subject = parameters.Type == FileSearchType.Face
                    ? Path.GetFileName(parameters.ImagePath)
                    : $"\"{parameters.Query}\"";
                status = $"{hits.Length} result(s) for {subject}";
            }

            if (version != _filesRequestVersion)
                return;

            AppliedSearch = parameters;
            SearchQuery = parameters.Query;
            SearchScoreThreshold = parameters.ScoreThreshold;
            await ShowResults(results, status);
        }
        catch (Exception ex)
        {
            if (version != _filesRequestVersion)
                return;

            SearchStatus = previousStatus;
            await ShowErrorDialogAsync(ex);
        }
        finally
        {
            if (version == _filesRequestVersion)
                IsSearching = false;
        }
    }
}
