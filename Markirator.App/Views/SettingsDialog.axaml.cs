using Markirator.App.ViewModels.Settings;

namespace Markirator.App.Views
{
    public partial class SettingsDialog : OverlayDialog
    {
        public SettingsDialog()
        {
            InitializeComponent();
        }

        public SettingsDialog(SettingsDialogViewModel viewModel) : this()
        {
            DataContext = viewModel;
        }
    }
}
