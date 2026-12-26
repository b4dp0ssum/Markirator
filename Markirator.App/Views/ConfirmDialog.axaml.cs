using Avalonia.Markup.Xaml;
using Markirator.App.ViewModels.Dialogs;

namespace Markirator.App.Views;

public partial class ConfirmDialog : OverlayDialog
{
    public ConfirmDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public ConfirmDialog(string message) : this()
    {
        DataContext = new ConfirmDialogViewModel(this, message);
    }
}
