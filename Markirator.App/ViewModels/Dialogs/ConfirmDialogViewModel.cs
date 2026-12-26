using CommunityToolkit.Mvvm.Input;

namespace Markirator.App.ViewModels.Dialogs;

public partial class ConfirmDialogViewModel : ViewModelBase
{
    private readonly ICloseable _window;

    public string Message { get; }
    public bool IsConfirmed { get; private set; }

    public IRelayCommand ConfirmCommand { get; }
    public IRelayCommand CancelCommand { get; }

    public ConfirmDialogViewModel(ICloseable window, string message)
    {
        _window = window;
        Message = message;
        ConfirmCommand = new RelayCommand(() => { IsConfirmed = true; _window.Close(); });
        CancelCommand = new RelayCommand(() => _window.Close());
    }
}
