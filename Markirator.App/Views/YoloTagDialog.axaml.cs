using Markirator.App.ViewModels.Tagging;

namespace Markirator.App.Views
{
    public partial class YoloTagDialog : OverlayDialog
    {
        public YoloTagDialog()
        {
            InitializeComponent();
        }

        public YoloTagDialog(YoloTagDialogViewModel viewModel) : this()
        {
            DataContext = viewModel;
        }
    }
}
