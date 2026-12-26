using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.Views;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.Dialogs;

public partial class DialogOverlayViewModel : ViewModelBase
{
    private readonly List<OverlayDialog> _dialogs = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpen))]
    private OverlayDialog? _activeDialog;

    public bool IsOpen => ActiveDialog != null;

    public Task ShowAsync(OverlayDialog dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        if (_dialogs.Contains(dialog))
            throw new InvalidOperationException("The dialog is already open.");

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.ConnectCloseRequests();
        dialog.Closed += OnClosed;
        _dialogs.Add(dialog);
        ActiveDialog = dialog;
        return completion.Task;

        void OnClosed(object? sender, EventArgs e)
        {
            dialog.Closed -= OnClosed;
            _dialogs.Remove(dialog);
            ActiveDialog = _dialogs.Count == 0 ? null : _dialogs[^1];
            completion.TrySetResult();
        }
    }

    [RelayCommand]
    private void Dismiss() => ActiveDialog?.Dismiss();
}
