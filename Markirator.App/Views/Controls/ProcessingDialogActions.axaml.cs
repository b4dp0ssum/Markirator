using Avalonia;
using Avalonia.Controls;
using System.Windows.Input;

namespace Markirator.App.Views.Controls;

public partial class ProcessingDialogActions : UserControl
{
    public static readonly StyledProperty<ICommand?> PrimaryCommandProperty =
        DialogActions.PrimaryCommandProperty.AddOwner<ProcessingDialogActions>();
    public static readonly StyledProperty<string> PrimaryLabelProperty =
        AvaloniaProperty.Register<ProcessingDialogActions, string>(nameof(PrimaryLabel), "START");
    public static readonly StyledProperty<string> PrimaryIconProperty =
        AvaloniaProperty.Register<ProcessingDialogActions, string>(nameof(PrimaryIcon), "\uF04B");
    public static readonly StyledProperty<ICommand?> CloseCommandProperty =
        DialogActions.CloseCommandProperty.AddOwner<ProcessingDialogActions>();
    public static readonly StyledProperty<bool> CanCloseProperty =
        DialogActions.CanCloseProperty.AddOwner<ProcessingDialogActions>();
    public static readonly StyledProperty<ICommand?> StopCommandProperty =
        AvaloniaProperty.Register<ProcessingDialogActions, ICommand?>(nameof(StopCommand));
    public static readonly StyledProperty<string> StopIconProperty =
        AvaloniaProperty.Register<ProcessingDialogActions, string>(nameof(StopIcon), "\uF04D");
    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<ProcessingDialogActions, double>(nameof(Progress));
    public static readonly StyledProperty<bool> ShowProgressProperty =
        AvaloniaProperty.Register<ProcessingDialogActions, bool>(nameof(ShowProgress));
    public static readonly StyledProperty<bool> ShowStopProperty =
        AvaloniaProperty.Register<ProcessingDialogActions, bool>(nameof(ShowStop));

    public ICommand? PrimaryCommand { get => GetValue(PrimaryCommandProperty); set => SetValue(PrimaryCommandProperty, value); }
    public string PrimaryLabel { get => GetValue(PrimaryLabelProperty); set => SetValue(PrimaryLabelProperty, value); }
    public string PrimaryIcon { get => GetValue(PrimaryIconProperty); set => SetValue(PrimaryIconProperty, value); }
    public ICommand? CloseCommand { get => GetValue(CloseCommandProperty); set => SetValue(CloseCommandProperty, value); }
    public bool CanClose { get => GetValue(CanCloseProperty); set => SetValue(CanCloseProperty, value); }
    public ICommand? StopCommand { get => GetValue(StopCommandProperty); set => SetValue(StopCommandProperty, value); }
    public string StopIcon { get => GetValue(StopIconProperty); set => SetValue(StopIconProperty, value); }
    public double Progress { get => GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }
    public bool ShowProgress { get => GetValue(ShowProgressProperty); set => SetValue(ShowProgressProperty, value); }
    public bool ShowStop { get => GetValue(ShowStopProperty); set => SetValue(ShowStopProperty, value); }

    public ProcessingDialogActions() => InitializeComponent();
}
