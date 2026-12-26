using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.Core.UseCases.Complex.ReindexPath;

namespace Markirator.App.ViewModels.Galleries;

public partial class ReindexDialogViewModel(ICloseable window) : ViewModelBase
{
    public ReindexStrategy[] Strategies { get; } = [ReindexStrategy.Soft, ReindexStrategy.Hard];
    public bool IsConfirmed { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Description))]
    private ReindexStrategy _strategy = ReindexStrategy.Soft;

    public string Description => Strategy == ReindexStrategy.Soft
        ? "Add new files. Keep outdated file records, directories and attributes so Restore can use them."
        : "Add new files and delete outdated records, their attributes and descriptions. Deleted records will no longer be available to Restore. Run Restore after Soft reindexing first if needed.";

    [RelayCommand]
    private void Confirm()
    {
        IsConfirmed = true;
        window.Close();
    }

    [RelayCommand]
    private void Cancel() => window.Close();
}
