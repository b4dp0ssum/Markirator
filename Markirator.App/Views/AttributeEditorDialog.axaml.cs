using Avalonia.Markup.Xaml;
using Markirator.App.ViewModels.Files;
using System;

namespace Markirator.App.Views;

public partial class AttributeEditorDialog : OverlayDialog
{
    public AttributeEditorDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public AttributeEditorDialog(
        Guid fileId,
        Guid? attributeId = null,
        string? name = null,
        string? value = null) : this()
    {
        DataContext = new AttributeEditorDialogViewModel(
            this,
            fileId,
            attributeId,
            name,
            value);
    }
}
