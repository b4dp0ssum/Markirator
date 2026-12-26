using Markirator.App.ViewModels.Tagging;

namespace Markirator.App.Views
{
    public partial class LlmDescribeDialog : OverlayDialog
    {
        public LlmDescribeDialog()
        {
            InitializeComponent();
        }

        public LlmDescribeDialog(LlmDescribeDialogViewModel viewModel) : this()
        {
            DataContext = viewModel;
        }
    }
}
