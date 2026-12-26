using Avalonia.Markup.Xaml;
using Markirator.App.ViewModels.Galleries;

namespace Markirator.App.Views;

public partial class ReindexDialog : OverlayDialog
{
    public ReindexDialog()
    {
        AvaloniaXamlLoader.Load(this);
        DataContext = new ReindexDialogViewModel(this);
    }
}
