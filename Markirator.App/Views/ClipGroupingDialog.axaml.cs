using Markirator.App.ViewModels.ImageGrouping;
using System.ComponentModel;

namespace Markirator.App.Views;

public partial class ClipGroupingDialog : OverlayDialog
{
    public ClipGroupingDialog() => InitializeComponent();

    public ClipGroupingDialog(ClipGroupingDialogViewModel viewModel) : this()
    {
        DataContext = viewModel;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (DataContext is ClipGroupingDialogViewModel { CanClose: false })
            e.Cancel = true;
        base.OnClosing(e);
    }
}
