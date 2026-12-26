using Avalonia.Markup.Xaml;
using Markirator.App.ViewModels.Sets;
using System.Collections.Generic;

namespace Markirator.App.Views;

public partial class SelectSetDialog : OverlayDialog
{
    public SelectSetDialog() => AvaloniaXamlLoader.Load(this);

    public SelectSetDialog(IEnumerable<SetNodeViewModel> roots) : this() =>
        DataContext = new SelectSetDialogViewModel(this, roots);
}
