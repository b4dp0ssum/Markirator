using Markirator.App.ViewModels.Tagging;

namespace Markirator.App.Views
{
    public partial class ImportToXnViewDialog : OverlayDialog
    {
        public ImportToXnViewDialog()
        {
            InitializeComponent();
        }

        public ImportToXnViewDialog(ImportToXnViewDialogViewModel viewModel) : this()
        {
            DataContext = viewModel;
        }
    }
}
