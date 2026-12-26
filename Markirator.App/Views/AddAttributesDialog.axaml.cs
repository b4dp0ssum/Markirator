using Markirator.App.ViewModels.Files;

namespace Markirator.App.Views;

public partial class AddAttributesDialog : OverlayDialog
{
    public AddAttributesDialog()
    {
        InitializeComponent();
    }

    public AddAttributesDialog(AddAttributesDialogViewModel viewModel) : this()
    {
        DataContext = viewModel;
    }
}
