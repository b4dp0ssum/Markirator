using CommunityToolkit.Mvvm.Input;
using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.Tagging;
using Markirator.App.Views;
using Markirator.Core.UseCases.Tools.Targets;
using System;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.MainWindow;

public partial class MainWindowViewModel
{
    [RelayCommand(CanExecute = nameof(CanExecuteForGallery))]
    private async Task ImportFromXnViewAsync(GalleryNodeViewModel? galleryNode)
    {
        if (galleryNode is null)
            return;

        try
        {
            var targets = new Targets(
                GalleryIds: galleryNode.IsGallery ? [galleryNode.Id] : null,
                DirectoryInfoIds: galleryNode.IsGallery ? null : [galleryNode.Id],
                FileInfoIds: null);
            var description = galleryNode.IsGallery
                ? $"Gallery: {galleryNode.Name}"
                : $"Directory: {galleryNode.Name}";
            var viewModel = new ImportFromXnViewDialogViewModel(
                _markiratorService,
                _configuration,
                targets,
                description)
            {
                ShowError = ShowErrorDialogAsync
            };

            await ShowDialogAsync(new ImportFromXnViewDialog(viewModel));

            if (viewModel.Result is null)
                return;

            await LoadAttributesForSelectedFile();
            await RefreshAttributeCountsAsync();
            await RefreshTagsAsync();
            await ShowDialogAsync(new ErrorDialog(viewModel.Result.Report));
        }
        catch (Exception ex)
        {
            await ShowErrorDialogAsync(ex);
        }
    }
}
