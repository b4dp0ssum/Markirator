using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.ViewModels.Dialogs;
using Markirator.Core;
using Markirator.Core.UseCases.Complex.ImportFromXnView;
using Markirator.Core.UseCases.Tools.Targets;
using Microsoft.Extensions.Configuration;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.Tagging;

public partial class ImportFromXnViewDialogViewModel : ViewModelBase, IDialogCloseSource
{
    private readonly IMarkiratorService _service;
    private readonly Targets _targets;
    private CancellationTokenSource? _cts;

    [ObservableProperty] private string _dbFolder;
    [ObservableProperty] private string _imagesCatalogPath;
    [ObservableProperty] private XnViewImportStrategy _strategy;
    [ObservableProperty] private bool _isRunning;

    public string TargetDescription { get; }
    public XnViewImportStrategy[] Strategies { get; } = Enum.GetValues<XnViewImportStrategy>();
    public bool CanClose => !IsRunning;
    public string StrategyDescription => Strategy == XnViewImportStrategy.AddOnly
        ? "Add missing categories; preserve existing attributes and ratings."
        : "Synchronize XnView_Tag categories and UserRate with XnView, including removed categories. Other attributes are preserved.";

    public event EventHandler? RequestClose;
    public Func<Exception, Task>? ShowError { get; set; }
    public ImportFromXnView_Result? Result { get; private set; }

    public IAsyncRelayCommand StartCommand { get; }
    public IRelayCommand CancelCommand { get; }
    public IRelayCommand CloseCommand { get; }

    public ImportFromXnViewDialogViewModel(
        IMarkiratorService service,
        IConfiguration configuration,
        Targets targets,
        string targetDescription)
    {
        _service = service;
        _targets = targets;
        TargetDescription = targetDescription;
        var section = configuration.GetSection("XnViewSettings");
        _dbFolder = section["DbFolder"] ?? string.Empty;
        _imagesCatalogPath = section["ImagesCatalogPath"] ?? string.Empty;

        StartCommand = new AsyncRelayCommand(StartAsync, () => !IsRunning);
        CancelCommand = new RelayCommand(() => _cts?.Cancel(), () => IsRunning);
        CloseCommand = new RelayCommand(() => RequestClose?.Invoke(this, EventArgs.Empty), () => CanClose);
    }

    partial void OnStrategyChanged(XnViewImportStrategy value)
    {
        OnPropertyChanged(nameof(StrategyDescription));
    }

    partial void OnIsRunningChanged(bool value)
    {
        OnPropertyChanged(nameof(CanClose));
        StartCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
        CloseCommand.NotifyCanExecuteChanged();
    }

    private async Task StartAsync()
    {
        Result = null;
        Exception? error = null;
        try
        {
            _cts = new CancellationTokenSource();
            IsRunning = true;
            var input = new ImportFromXnView_Params(
                _targets,
                DbFolder: string.IsNullOrWhiteSpace(DbFolder) ? null : DbFolder,
                ImagesCatalogPath: string.IsNullOrWhiteSpace(ImagesCatalogPath) ? null : ImagesCatalogPath,
                Strategy: Strategy);

            Result = await _service.ImportFromXnView(input, _cts.Token);
        }
        catch (OperationCanceledException) when (_cts?.IsCancellationRequested == true)
        {
        }
        catch (Exception ex)
        {
            error = ex;
        }
        finally
        {
            IsRunning = false;
            _cts?.Dispose();
            _cts = null;
        }

        if (Result is not null)
            RequestClose?.Invoke(this, EventArgs.Empty);
        else if (error is not null && ShowError is not null)
            await ShowError(error);
    }
}
