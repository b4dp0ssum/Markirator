using Markirator.App.ViewModels.ImageGrouping;
using System.ComponentModel;

namespace Markirator.App.Views;

public partial class PerceptualGroupingDialog : OverlayDialog
{
    public PerceptualGroupingDialog() => InitializeComponent();

    public PerceptualGroupingDialog(PerceptualGroupingDialogViewModel viewModel) : this()
    {
        DataContext = viewModel;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (DataContext is PerceptualGroupingDialogViewModel { CanClose: false })
            e.Cancel = true;
        base.OnClosing(e);
    }
}
