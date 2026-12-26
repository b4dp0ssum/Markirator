using Markirator.App.ViewModels.Tagging;

namespace Markirator.App.Views
{
    public partial class AutoTagDialog : OverlayDialog
    {
        public AutoTagDialog()
        {
            InitializeComponent();
        }

        public AutoTagDialog(AutoTagDialogViewModel viewModel) : this()
        {
            DataContext = viewModel;
        }
    }
}
