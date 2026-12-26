using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Markirator.App.ViewModels.Sets;

public partial class SetEditorDialogViewModel : ViewModelBase
{
    private readonly ICloseable _window;
    public string Title { get; }
    public bool IsConfirmed { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _name;

    public SetEditorDialogViewModel(ICloseable window, string title, string name = "")
    {
        _window = window;
        Title = title;
        _name = name;
    }

    private bool CanSave() => !string.IsNullOrWhiteSpace(Name);

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        IsConfirmed = true;
        _window.Close();
    }

    [RelayCommand]
    private void Cancel() => _window.Close();
}
