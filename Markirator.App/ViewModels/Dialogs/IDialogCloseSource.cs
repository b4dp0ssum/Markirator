using System;

namespace Markirator.App.ViewModels.Dialogs;

public interface IDialogCloseSource
{
    event EventHandler? RequestClose;
}
