using Avalonia;
using Avalonia.Controls;
using Markirator.App.ViewModels;
using Markirator.App.ViewModels.Dialogs;
using System;
using System.ComponentModel;

namespace Markirator.App.Views;

/// <summary>Dialog content displayed inside the main window, without a native window.</summary>
public class OverlayDialog : UserControl, ICloseable
{
    private IDialogCloseSource? _closeSource;

    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<OverlayDialog, string?>(nameof(Title));
    public static readonly StyledProperty<string?> TitleSuffixProperty =
        AvaloniaProperty.Register<OverlayDialog, string?>(nameof(TitleSuffix));
    public static readonly StyledProperty<string?> HelpTextProperty =
        AvaloniaProperty.Register<OverlayDialog, string?>(nameof(HelpText));
    public static readonly StyledProperty<Control?> HeaderContentProperty =
        AvaloniaProperty.Register<OverlayDialog, Control?>(nameof(HeaderContent));
    public static readonly StyledProperty<Control?> HeaderActionsProperty =
        AvaloniaProperty.Register<OverlayDialog, Control?>(nameof(HeaderActions));
    public static readonly StyledProperty<double> DialogWidthProperty =
        AvaloniaProperty.Register<OverlayDialog, double>(nameof(DialogWidth), 560);
    public static readonly StyledProperty<double> DialogHeightProperty =
        AvaloniaProperty.Register<OverlayDialog, double>(nameof(DialogHeight), double.NaN);
    public static readonly StyledProperty<bool> CanDismissProperty =
        AvaloniaProperty.Register<OverlayDialog, bool>(nameof(CanDismiss), true);

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? TitleSuffix
    {
        get => GetValue(TitleSuffixProperty);
        set => SetValue(TitleSuffixProperty, value);
    }

    public string? HelpText
    {
        get => GetValue(HelpTextProperty);
        set => SetValue(HelpTextProperty, value);
    }

    public Control? HeaderContent
    {
        get => GetValue(HeaderContentProperty);
        set => SetValue(HeaderContentProperty, value);
    }

    public Control? HeaderActions
    {
        get => GetValue(HeaderActionsProperty);
        set => SetValue(HeaderActionsProperty, value);
    }

    public double DialogWidth
    {
        get => GetValue(DialogWidthProperty);
        set => SetValue(DialogWidthProperty, value);
    }

    public double DialogHeight
    {
        get => GetValue(DialogHeightProperty);
        set => SetValue(DialogHeightProperty, value);
    }

    public bool CanDismiss
    {
        get => GetValue(CanDismissProperty);
        set => SetValue(CanDismissProperty, value);
    }

    public event EventHandler? Closed;
    public event EventHandler<CancelEventArgs>? Closing;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        ConnectCloseRequests();
    }

    internal void ConnectCloseRequests()
    {
        DisconnectCloseRequests();
        _closeSource = DataContext as IDialogCloseSource;
        if (_closeSource != null)
            _closeSource.RequestClose += OnRequestClose;
    }

    private void DisconnectCloseRequests()
    {
        if (_closeSource != null)
            _closeSource.RequestClose -= OnRequestClose;
        _closeSource = null;
    }

    private void OnRequestClose(object? sender, EventArgs e) => Close();

    public void Dismiss()
    {
        if (CanDismiss)
            Close();
    }

    public void Close()
    {
        var args = new CancelEventArgs();
        OnClosing(args);
        if (!args.Cancel)
        {
            DisconnectCloseRequests();
            Closed?.Invoke(this, EventArgs.Empty);
        }
    }

    protected virtual void OnClosing(CancelEventArgs e) => Closing?.Invoke(this, e);
}
