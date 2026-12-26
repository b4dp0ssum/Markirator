using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.ViewModels.Dialogs;
using Markirator.Core;
using Markirator.Core.UseCases.Complex.ImportToXnView;
using Markirator.Core.UseCases.Tools.Targets;
using Microsoft.Extensions.Configuration;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.Tagging
{
    public partial class ImportToXnViewDialogViewModel : ViewModelBase, IDialogCloseSource
    {
        private readonly IMarkiratorService _markiratorService;
        private Targets _targets;
        private CancellationTokenSource? _cts;

        [ObservableProperty] private string _targetDescription;
        [ObservableProperty] private string _dbFolder;
        [ObservableProperty] private string _imagesCatalogPath;
        [ObservableProperty] private bool _isRunning;
        [ObservableProperty] private bool _canClose;

        public event EventHandler? RequestClose;
        public Func<Exception, Task>? ShowError { get; set; }
        public ImportToXnView_Result? Result { get; private set; }

        public IAsyncRelayCommand StartCommand { get; }
        public IRelayCommand CancelCommand { get; }
        public IRelayCommand CloseCommand { get; }

        // CTOR
        public ImportToXnViewDialogViewModel(
            IMarkiratorService markiratorService,
            IConfiguration configuration,
            Targets targets,
            string targetDescription)
        {
            _markiratorService = markiratorService;
            _targets = targets;
            _targetDescription = targetDescription;
            _canClose = true;

            var section = configuration.GetSection("XnViewSettings");
            _dbFolder = section["DbFolder"] ?? string.Empty;
            _imagesCatalogPath = section["ImagesCatalogPath"] ?? string.Empty;

            StartCommand = new AsyncRelayCommand(StartAsync, () => !IsRunning);
            CancelCommand = new RelayCommand(Cancel, () => IsRunning);
            CloseCommand = new RelayCommand(Close, () => CanClose);
        }

        partial void OnIsRunningChanged(bool value)
        {
            (StartCommand as IRelayCommand)?.NotifyCanExecuteChanged();
            (CancelCommand as IRelayCommand)?.NotifyCanExecuteChanged();
            CanClose = !value;
        }

        partial void OnCanCloseChanged(bool value) =>
            (CloseCommand as IRelayCommand)?.NotifyCanExecuteChanged();

        private async Task StartAsync()
        {
            bool success = false;
            Exception? capturedEx = null;

            try
            {
                IsRunning = true;

                _cts = new CancellationTokenSource();

                var @params = new ImportToXnView_Params(
                    _targets,
                    string.IsNullOrWhiteSpace(DbFolder) ? null : DbFolder,
                    string.IsNullOrWhiteSpace(ImagesCatalogPath) ? null : ImagesCatalogPath);

                Result = await _markiratorService.ImportToXnView(@params, _cts.Token);

                success = true;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                capturedEx = ex;
            }
            finally
            {
                IsRunning = false;
                _cts?.Dispose();
                _cts = null;
            }

            if (success)
                RequestClose?.Invoke(this, EventArgs.Empty);
            else if (capturedEx != null && ShowError != null)
                await ShowError(capturedEx);
        }

        private void Cancel() => _cts?.Cancel();

        private void Close() => RequestClose?.Invoke(this, EventArgs.Empty);
    }
}
