using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Linq;

namespace Markirator.App.ViewModels.Sets;

public partial class SelectSetDialogViewModel : ViewModelBase
{
    private readonly ICloseable _window;
    public SetNodeViewModel[] Sets { get; }
    public bool IsConfirmed { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    private SetNodeViewModel? _selectedSet;

    public SelectSetDialogViewModel(ICloseable window, IEnumerable<SetNodeViewModel> roots)
    {
        _window = window;
        Sets = roots.SelectMany(x => x.DescendantsAndSelf()).Where(x => x.IsLeaf)
            .OrderBy(x => x.FullPath, System.StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private bool CanAdd() => SelectedSet != null;

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void Add()
    {
        IsConfirmed = true;
        _window.Close();
    }

    [RelayCommand]
    private void Cancel() => _window.Close();
}
