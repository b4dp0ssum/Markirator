using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.ImageGrouping;
using Markirator.App.Views;
using Markirator.Core.Reports;
using Markirator.Core.UseCases.Complex.GroupImagesClip;
using Markirator.Core.UseCases.Complex.GroupImagesPerceptualHash;
using Markirator.Core.UseCases.Tools.ImageGrouping;
using System;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.MainWindow;

public partial class MainWindowViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasImageGroups))]
    [NotifyPropertyChangedFor(nameof(IsScoreVisible))]
    private ImageGroup[] _imageGroups = [];

    public bool HasImageGroups => ImageGroups.Length > 0;

    private void ClearImageGroups()
    {
        if (HasImageGroups)
            FilesView.SortDescriptions.Clear();

        ImageGroups = [];
    }

    [RelayCommand(CanExecute = nameof(CanExecuteForGallery))]
    private async Task GroupImagesClipAsync(GalleryNodeViewModel? node)
    {
        if (node is null)
            return;
        var version = _filesRequestVersion;
        try
        {
            var vm = new ClipGroupingDialogViewModel(_markiratorService, _configuration, node, _pathPicker);
            var dialog = new ClipGroupingDialog(vm);
            await ShowDialogAsync(dialog);
            if (vm.Result is not { } result || version != _filesRequestVersion)
                return;

            ApplyClipGroups(result);
            await ShowGroupingErrorsAsync(result.Errors);
        }
        catch (Exception ex)
        {
            await ShowErrorDialogAsync(ex);
        }
    }

    // Kept separate from dialog orchestration so navigation/state can be tested without a window.
    internal void ApplyClipGroups(GroupImagesClip_Result result)
    {
        ApplyImageGroups(result.Groups, "CLIP",
            $"Groups: {result.GroupCount}, ungrouped: {result.UngroupedCount}. " +
            $"Encoded: {result.Encoded}, cached: {result.Cached}, skipped: {result.Skipped}, failed: {result.Errors.Length}.");
    }

    [RelayCommand(CanExecute = nameof(CanExecuteForGallery))]
    private async Task GroupImagesPerceptualHashAsync(GalleryNodeViewModel? node)
    {
        if (node is null)
            return;
        var version = _filesRequestVersion;
        try
        {
            var vm = new PerceptualGroupingDialogViewModel(_markiratorService, _configuration, node);
            await ShowDialogAsync(new PerceptualGroupingDialog(vm));
            if (vm.Result is not { } result || version != _filesRequestVersion)
                return;
            ApplyPerceptualHashGroups(result);
            await ShowGroupingErrorsAsync(result.Errors);
        }
        catch (Exception ex)
        {
            await ShowErrorDialogAsync(ex);
        }
    }

    internal void ApplyPerceptualHashGroups(GroupImagesPerceptualHash_Result result) =>
        ApplyImageGroups(result.Groups, "pHash",
            $"Copy groups: {result.GroupCount}, unmatched: {result.UngroupedCount}. " +
            $"Hashed: {result.Hashed}, cached: {result.Cached}, skipped: {result.Skipped}, failed: {result.Errors.Length}.");

    private void ApplyImageGroups(ImageGroup[] groups, string kind, string summary)
    {
        ++_filesRequestVersion;
        IsSearching = false;
        AppliedSearch = null;
        ClearImageGroups();
        ImageGroups = groups;

        var files = groups
            .OrderBy(group => group.IsUngrouped)
            .SelectMany((group, index) => group.Files.Select(file => new FileInfoViewModel(file, group, groupOrder: index)))
            .ToArray();
        var status = files.Length > 0
            ? $"{kind}: {summary} Total: {files.Length} image(s)."
            : $"{kind}: no images could be grouped. {summary}";

        // Replace the previous user-defined sorting as well so all groups appear together.
        using (FilesView.DeferRefresh())
        {
            FilesView.SortDescriptions.Clear();
            if (HasImageGroups)
            {
                FilesView.SortDescriptions.Add(DataGridSortDescription.FromPath(
                    nameof(FileInfoViewModel.GroupOrder), ListSortDirection.Ascending));
                FilesView.SortDescriptions.Add(DataGridSortDescription.FromPath(
                    nameof(FileInfoViewModel.Name), ListSortDirection.Ascending));
            }
        }

        RunDetached(ShowResults(files, status, preserveGroups: true), nameof(ApplyImageGroups));
    }

    private async Task ShowGroupingErrorsAsync(string[] errors)
    {
        if (errors.Length == 0)
            return;
        var report = new Report(errors.Select(x => new ReportRecord(ReportLevel.Error, x)).ToList());
        await ShowDialogAsync(new ErrorDialog(report));
    }
}
