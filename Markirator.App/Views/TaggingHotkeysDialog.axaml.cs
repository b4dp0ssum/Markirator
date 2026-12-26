using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Markirator.App.ViewModels.Tagging;
using System.ComponentModel;

namespace Markirator.App.Views;

public partial class TaggingHotkeysDialog : OverlayDialog
{
    public TaggingHotkeysDialog()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnShortcutKeyDown, RoutingStrategies.Tunnel);
    }

    public TaggingHotkeysDialog(TaggingHotkeysDialogViewModel viewModel) : this()
    {
        DataContext = viewModel;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (DataContext is TaggingHotkeysDialogViewModel { IsSaving: true, IsConfirmed: false })
            e.Cancel = true;
        base.OnClosing(e);
    }

    private void OnShortcutKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Source is not Visual source
            || source.FindAncestorOfType<TextBox>(includeSelf: true) is not
            { IsReadOnly: true, DataContext: TaggingHotkeyRowViewModel row })
            return;

        if (e.Key == Key.Tab && (e.KeyModifiers == KeyModifiers.None || e.KeyModifiers == KeyModifiers.Shift))
            return;
        e.Handled = true;
        var text = new KeyGesture(e.Key, e.KeyModifiers).ToString();
        if (TaggingHotkey.TryParse(text, out var gesture))
            row.Gesture = gesture!.ToString();
    }
}
