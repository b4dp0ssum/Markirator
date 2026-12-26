using Avalonia.Markup.Xaml;
using Markirator.App.Services;
using Markirator.App.ViewModels.Galleries;
using System;

namespace Markirator.App.Views;

public partial class GalleryEditorDialog : OverlayDialog
{
    public GalleryEditorDialog() : this(null, null, null, null)
    {
    }

    public GalleryEditorDialog(
        Guid? id = null,
        string? name = null,
        string? regex = null,
        string? rootPath = null,
        IPathPicker? pathPicker = null)
    {
        AvaloniaXamlLoader.Load(this);

        DataContext = new GalleryEditorDialogViewModel(
            this,
            id,
            name,
            regex,
            rootPath,
            pathPicker);
    }
}
