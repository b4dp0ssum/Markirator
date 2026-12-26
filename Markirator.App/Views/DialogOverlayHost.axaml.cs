using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Markirator.App.Views;

public partial class DialogOverlayHost : UserControl
{
    public static FuncValueConverter<string?, string?> TitleConverter { get; } =
        new(title => title?.ToUpperInvariant());

    public static FuncValueConverter<double, ScrollBarVisibility> ContentScrollingConverter { get; } =
        new(height => double.IsNaN(height) ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled);

    private readonly Dictionary<OverlayDialog, IInputElement?> _focusBeforeDialog = [];
    private OverlayDialog? _previousDialog;

    public DialogOverlayHost()
    {
        InitializeComponent();
        DialogContent.PropertyChanged += (_, e) =>
        {
            if (e.Property == ContentControl.ContentProperty)
                UpdateFocus(DialogContent.Content as OverlayDialog);
        };
    }

    private void UpdateFocus(OverlayDialog? dialog)
    {
        var focusManager = TopLevel.GetTopLevel(this)?.FocusManager;
        var focused = focusManager?.GetFocusedElement();
        IInputElement? restore = null;
        // A known dialog is being uncovered; a new one is being pushed onto the stack.
        if ((dialog == null || _focusBeforeDialog.ContainsKey(dialog))
            && _previousDialog is { } previous
            && _focusBeforeDialog.TryGetValue(previous, out var saved))
        {
            restore = saved;
        }
        if (dialog != null && _focusBeforeDialog.TryAdd(dialog, focused))
            dialog.Closed += OnDialogClosed;
        _previousDialog = dialog;

        Dispatcher.UIThread.Post(() =>
        {
            if (DialogContent.Content != dialog)
                return;
            if (restore is Control { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } control)
                control.Focus();
            else if (dialog != null)
                (dialog.GetVisualDescendants().OfType<Control>()
                    .FirstOrDefault(c => c.Focusable && c.IsEffectivelyVisible && c.IsEffectivelyEnabled)
                    ?? DialogContent).Focus();
        }, DispatcherPriority.Loaded);
    }

    private void OnDialogClosed(object? sender, EventArgs e)
    {
        if (sender is not OverlayDialog dialog)
            return;
        dialog.Closed -= OnDialogClosed;
        if (!_focusBeforeDialog.Remove(dialog, out var saved))
            return;

        // The parent can finish processing while a nested message is still open.
        // In that case the child must restore focus outside the closed parent.
        foreach (var child in _focusBeforeDialog.Keys.ToArray())
        {
            if (_focusBeforeDialog[child] is Avalonia.Visual focused
                && focused.GetSelfAndVisualAncestors().Contains(dialog))
                _focusBeforeDialog[child] = saved;
        }
    }
}
