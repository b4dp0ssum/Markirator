using CommunityToolkit.Mvvm.Input;
using Markirator.Core.Reports;

namespace Markirator.App.ViewModels.Dialogs;

public partial class ErrorDialogViewModel : ViewModelBase
{
    private readonly ICloseable _window;

    public string Message { get; }
    public string Details { get; }
    public string Title { get; }
    public bool IsReport { get; }
    public bool ShowDetails { get; }
    public double DialogWidth { get; }
    public double DialogHeight { get; }
    public int MessageRowSpan { get; }
    public double MessageMaxHeight { get; }

    public IRelayCommand CloseCommand { get; }

    public ErrorDialogViewModel(ICloseable window, string message, string details, bool isWarning = false, string? warningTitle = null)
    {
        _window = window;
        Message = message;
        Details = details;
        Title = isWarning ? warningTitle ?? "Qdrant unavailable" : "Error";
        ShowDetails = !isWarning;
        DialogWidth = isWarning ? 480 : 680;
        DialogHeight = isWarning ? 300 : 480;
        MessageRowSpan = isWarning ? 3 : 1;
        MessageMaxHeight = isWarning ? double.PositiveInfinity : 180;
        CloseCommand = new RelayCommand(() => _window.Close());
    }

    public ErrorDialogViewModel(ICloseable window, Report report)
        : this(window, report.Print(), details: string.Empty)
    {
        Title = "Processing Results";
        IsReport = true;
        ShowDetails = false;
        MessageRowSpan = 3;
        MessageMaxHeight = double.PositiveInfinity;
    }
}
