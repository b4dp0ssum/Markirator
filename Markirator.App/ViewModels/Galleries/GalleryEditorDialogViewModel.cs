using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.Services;
using System;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.Galleries;

public partial class GalleryEditorDialogViewModel : ViewModelBase
{
    private readonly ICloseable _closeable;
    private readonly IPathPicker _pathPicker;

    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _rootPath = string.Empty;
    [ObservableProperty] private string _regex = string.Empty;

    public Guid? Id { get; }

    public bool IsConfirmed { get; private set; }

    public GalleryEditorDialogViewModel(
        ICloseable closeable,
        Guid? id,
        string? name,
        string? regex,
        string? rootPath,
        IPathPicker? pathPicker = null)
    {
        _closeable = closeable;
        _pathPicker = pathPicker ?? new PathPicker();

        this.Id = id;
        this.Name = name ?? string.Empty;
        this.RootPath = rootPath ?? string.Empty;
        this.Regex = regex ?? string.Empty;
    }

    [RelayCommand]
    private async Task BrowseFolder()
    {
        var path = await _pathPicker.PickFolderAsync("Select gallery root folder");
        if (path != null)
            RootPath = path;
    }

    [RelayCommand]
    private void Ok()
    {
        IsConfirmed = true;
        _closeable.Close();
    }

    [RelayCommand]
    private void Cancel()
    {
        IsConfirmed = false;
        _closeable.Close();
    }
}
