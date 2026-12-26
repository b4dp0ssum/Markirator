using Avalonia.Markup.Xaml;
using Markirator.App.ViewModels.Sets;

namespace Markirator.App.Views;

public partial class SetEditorDialog : OverlayDialog
{
    public SetEditorDialog() => AvaloniaXamlLoader.Load(this);

    public SetEditorDialog(string title, string name = "") : this() =>
        DataContext = new SetEditorDialogViewModel(this, title, name);
}
