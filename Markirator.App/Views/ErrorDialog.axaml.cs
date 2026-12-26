using Avalonia.Markup.Xaml;
using Markirator.App.ViewModels.Dialogs;
using Markirator.Core.Reports;

namespace Markirator.App.Views;

public partial class ErrorDialog : OverlayDialog
{
    public ErrorDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public ErrorDialog(string message, string details, bool isWarning = false, string? warningTitle = null) : this()
    {
        DataContext = new ErrorDialogViewModel(this, message, details, isWarning, warningTitle);
    }

    public ErrorDialog(Report report) : this()
    {
        DataContext = new ErrorDialogViewModel(this, report);
    }
}
