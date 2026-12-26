using Avalonia;
using Avalonia.Controls;
using System.Windows.Input;

namespace Markirator.App.Views.Controls;

public partial class DialogActions : UserControl
{
    public static readonly StyledProperty<object?> LeadingContentProperty =
        AvaloniaProperty.Register<DialogActions, object?>(nameof(LeadingContent));
    public static readonly StyledProperty<ICommand?> PrimaryCommandProperty =
        AvaloniaProperty.Register<DialogActions, ICommand?>(nameof(PrimaryCommand));
    public static readonly StyledProperty<string> PrimaryLabelProperty =
        AvaloniaProperty.Register<DialogActions, string>(nameof(PrimaryLabel), "SAVE");
    public static readonly StyledProperty<string> PrimaryIconProperty =
        AvaloniaProperty.Register<DialogActions, string>(nameof(PrimaryIcon), "\uF00C");
    public static readonly StyledProperty<bool> CanExecutePrimaryProperty =
        AvaloniaProperty.Register<DialogActions, bool>(nameof(CanExecutePrimary), true);
    public static readonly StyledProperty<ICommand?> CloseCommandProperty =
        AvaloniaProperty.Register<DialogActions, ICommand?>(nameof(CloseCommand));
    public static readonly StyledProperty<string> CloseLabelProperty =
        AvaloniaProperty.Register<DialogActions, string>(nameof(CloseLabel), "CANCEL");
    public static readonly StyledProperty<bool> CanCloseProperty =
        AvaloniaProperty.Register<DialogActions, bool>(nameof(CanClose), true);

    public object? LeadingContent { get => GetValue(LeadingContentProperty); set => SetValue(LeadingContentProperty, value); }
    public ICommand? PrimaryCommand { get => GetValue(PrimaryCommandProperty); set => SetValue(PrimaryCommandProperty, value); }
    public string PrimaryLabel { get => GetValue(PrimaryLabelProperty); set => SetValue(PrimaryLabelProperty, value); }
    public string PrimaryIcon { get => GetValue(PrimaryIconProperty); set => SetValue(PrimaryIconProperty, value); }
    public bool CanExecutePrimary { get => GetValue(CanExecutePrimaryProperty); set => SetValue(CanExecutePrimaryProperty, value); }
    public ICommand? CloseCommand { get => GetValue(CloseCommandProperty); set => SetValue(CloseCommandProperty, value); }
    public string CloseLabel { get => GetValue(CloseLabelProperty); set => SetValue(CloseLabelProperty, value); }
    public bool CanClose { get => GetValue(CanCloseProperty); set => SetValue(CanCloseProperty, value); }

    public DialogActions() => InitializeComponent();
}
