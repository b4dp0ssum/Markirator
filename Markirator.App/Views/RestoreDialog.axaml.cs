using Avalonia.Markup.Xaml;
using Markirator.App.ViewModels.Files;
using Markirator.Core;
using Markirator.Core.UseCases.Complex.FindRestoreMatches;
using Markirator.Core.UseCases.Tools.Targets;
using System.ComponentModel;

namespace Markirator.App.Views;

public partial class RestoreDialog : OverlayDialog
{
    public RestoreDialog() => AvaloniaXamlLoader.Load(this);

    public RestoreDialog(IMarkiratorService service, Targets targets, RestoreScope[] scopes) : this()
    {
        DataContext = new RestoreDialogViewModel(service, targets, scopes, this);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (DataContext is RestoreDialogViewModel { IsBusy: true } vm)
        {
            vm.Stop();
            e.Cancel = true;
        }
        base.OnClosing(e);
    }
}
