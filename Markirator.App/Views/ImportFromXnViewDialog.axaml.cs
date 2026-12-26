using Markirator.App.ViewModels.Tagging;

namespace Markirator.App.Views;

public partial class ImportFromXnViewDialog : OverlayDialog
{
    public ImportFromXnViewDialog()
    {
        InitializeComponent();
    }

    public ImportFromXnViewDialog(ImportFromXnViewDialogViewModel viewModel) : this()
    {
        DataContext = viewModel;
    }
}
