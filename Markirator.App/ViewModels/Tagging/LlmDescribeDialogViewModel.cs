using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.ViewModels.Dialogs;
using Markirator.Core;
using Markirator.Core.UseCases.Complex.GenerateDescriptionsLlm;
using Markirator.Core.UseCases.Qdrant.ReindexDescriptions;
using Markirator.Core.UseCases.Tools.Targets;
using Markirator.Core.VectorStore.Model;
using Microsoft.Extensions.Configuration;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.Tagging
{
    public partial class LlmDescribeDialogViewModel : ViewModelBase, IDialogCloseSource
    {
        private readonly IMarkiratorService _markiratorService;

        private Targets? _targets;
        private CancellationTokenSource? _cts;

        [ObservableProperty]
        private string _modelName;

        [ObservableProperty]
        private string _endpoint;

        [ObservableProperty]
        private bool _rewriteExisting;

        [ObservableProperty]
        private float _progress;

        [ObservableProperty]
        private bool _isRunning;

        [ObservableProperty]
        private int _processedFiles;

        [ObservableProperty]
        private int _totalFiles;

        [ObservableProperty]
        private bool _canClose;

        // --- Local Qdrant server ---

        [ObservableProperty]
        private string _qdrantStatus = "Checking...";

        [ObservableProperty]
        private bool _isQdrantRunning;

        [ObservableProperty]
        private bool _isQdrantStarting;

        // --- Embedding reindexing ---

        [ObservableProperty]
        private string _embeddingsStatus = "Checking...";

        [ObservableProperty]
        private long _outdatedDescriptions;

        [ObservableProperty]
        private bool _isReindexing;

        public bool DescribingCompleted { get; private set; }

        public GenerateDescriptionsLlm_Result? Result { get; private set; }

        public Exception? Error { get; private set; }

        public IAsyncRelayCommand StartCommand { get; }
        public IAsyncRelayCommand CancelCommand { get; }
        public IRelayCommand CloseCommand { get; }
        public IAsyncRelayCommand StartQdrantCommand { get; }
        public IAsyncRelayCommand ReindexCommand { get; }

        /// <summary>
        /// Show the start button only when the server is down: a running Qdrant needs no action
        /// </summary>
        public bool IsStartQdrantVisible => !IsQdrantRunning;

        /// <summary>
        /// A long operation is in progress: file description or reindexing; STOP interrupts either
        /// </summary>
        public bool IsBusy => IsRunning || IsReindexing;

        public bool CanEdit => !IsBusy && !IsQdrantStarting;

        /// <summary>
        /// Show the reindex button only when recalculation is needed: descriptions
        /// embedded using the old schema occupy a different vector space and degrade search results
        /// </summary>
        public bool IsReindexVisible => IsQdrantRunning && OutdatedDescriptions > 0;

        public event EventHandler? RequestClose;

        public LlmDescribeDialogViewModel(
            IMarkiratorService markiratorService,
            IConfiguration configuration)
        {
            _markiratorService = markiratorService;

            _modelName = configuration["Llm:DescriptionModelName"] ?? string.Empty;
            _endpoint = configuration["Llm:DescriptionModelUri"] ?? string.Empty;
            _rewriteExisting = false;
            _isRunning = false;
            _canClose = true;

            StartCommand = new AsyncRelayCommand(StartAsync, CanStart);
            CancelCommand = new AsyncRelayCommand(CancelAsync, CanCancel);
            CloseCommand = new RelayCommand(Close);
            StartQdrantCommand = new AsyncRelayCommand(StartQdrantAsync, CanStartQdrant);
            ReindexCommand = new AsyncRelayCommand(ReindexAsync, CanReindex);
        }

        public void SetFiles(Targets targets)
        {
            _targets = targets;
            StartCommand.NotifyCanExecuteChanged();
        }

        partial void OnIsRunningChanged(bool value)
        {
            StartCommand.NotifyCanExecuteChanged();
            CancelCommand.NotifyCanExecuteChanged();
            StartQdrantCommand.NotifyCanExecuteChanged();
            ReindexCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(CanEdit));
            CanClose = !IsBusy;
        }

        partial void OnIsQdrantRunningChanged(bool value)
        {
            OnPropertyChanged(nameof(IsStartQdrantVisible));
            OnPropertyChanged(nameof(IsReindexVisible));
            StartQdrantCommand.NotifyCanExecuteChanged();
            ReindexCommand.NotifyCanExecuteChanged();
        }

        partial void OnIsQdrantStartingChanged(bool value)
        {
            OnPropertyChanged(nameof(CanEdit));
            StartCommand.NotifyCanExecuteChanged();
            StartQdrantCommand.NotifyCanExecuteChanged();
            ReindexCommand.NotifyCanExecuteChanged();
        }

        partial void OnIsReindexingChanged(bool value)
        {
            StartCommand.NotifyCanExecuteChanged();
            StartQdrantCommand.NotifyCanExecuteChanged();
            ReindexCommand.NotifyCanExecuteChanged();
            CancelCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(CanEdit));
            CanClose = !IsBusy;
        }

        partial void OnOutdatedDescriptionsChanged(long value)
        {
            OnPropertyChanged(nameof(IsReindexVisible));
            ReindexCommand.NotifyCanExecuteChanged();
        }

        /// <summary>
        /// Descriptions are saved both as file attributes and in Qdrant: before processing starts,
        /// the user must see whether the server is running and be able to start it here
        /// </summary>
        public async Task RefreshQdrantStatusAsync()
        {
            try
            {
                var status = await _markiratorService.GetQdrantStatus();
                ApplyQdrantStatus(status);
            }
            catch (Exception ex)
            {
                IsQdrantRunning = false;
                QdrantStatus = $"Status unavailable: {ex.Message}";
            }
        }

        /// <summary>
        /// Number of descriptions embedded using the old schema. While any remain,
        /// search compares vectors from different spaces and produces poor results.
        /// </summary>
        public async Task RefreshEmbeddingsStatusAsync()
        {
            if (!IsQdrantRunning)
            {
                OutdatedDescriptions = 0;
                EmbeddingsStatus = "Qdrant is not running";
                return;
            }

            try
            {
                OutdatedDescriptions = await _markiratorService.CountOutdatedDescriptions();

                EmbeddingsStatus = OutdatedDescriptions > 0
                    ? $"{OutdatedDescriptions} description(s) use an outdated embedding schema"
                    : "Up to date";
            }
            catch (Exception ex)
            {
                OutdatedDescriptions = 0;
                EmbeddingsStatus = $"Status unavailable: {ex.Message}";
            }
        }

        private bool CanReindex()
        {
            return CanEdit
                && IsQdrantRunning
                && OutdatedDescriptions > 0;
        }

        private async Task ReindexAsync()
        {
            try
            {
                IsReindexing = true;

                var progress = new Progress<float>(value =>
                    EmbeddingsStatus = $"Reindexing... {value:F0}%");

                _cts = new CancellationTokenSource();

                var @params = new ReindexDescriptions_Params(progress);
                var result = await _markiratorService.ReindexDescriptions(@params, _cts.Token);

                OutdatedDescriptions = 0;

                EmbeddingsStatus = result.Failed > 0
                    ? $"Reindexed {result.Reindexed} of {result.Total}, {result.Failed} failed"
                    : $"Reindexed {result.Reindexed} of {result.Total}";
            }
            catch (OperationCanceledException)
            {
                EmbeddingsStatus = "Reindex cancelled";
            }
            catch (Exception ex)
            {
                EmbeddingsStatus = $"Reindex failed: {ex.Message}";
            }
            finally
            {
                IsReindexing = false;
                _cts?.Dispose();
                _cts = null;

                await RefreshEmbeddingsStatusAsync();
            }
        }

        private void ApplyQdrantStatus(QdrantServerStatus status)
        {
            IsQdrantRunning = status.IsRunning;

            QdrantStatus = status switch
            {
                { IsRunning: true } => $"Running at {status.Address}",
                { IsInstalled: false } => "Not installed - run Install-Models.ps1",
                _ => "Not running"
            };
        }

        private bool CanStartQdrant()
        {
            return CanEdit && !IsQdrantRunning;
        }

        private async Task StartQdrantAsync()
        {
            try
            {
                IsQdrantStarting = true;
                QdrantStatus = "Starting...";

                var result = await _markiratorService.StartQdrant();

                switch (result.Outcome)
                {
                    case QdrantStartOutcome.Started:
                    case QdrantStartOutcome.AlreadyRunning:
                        await RefreshQdrantStatusAsync();
                        await RefreshEmbeddingsStatusAsync();
                        break;

                    case QdrantStartOutcome.ExecutableNotFound:
                        IsQdrantRunning = false;
                        QdrantStatus = "qdrant.exe not found - run Install-Models.ps1";
                        break;

                    default:
                        IsQdrantRunning = false;
                        QdrantStatus = $"Failed to start: {result.Error}";
                        break;
                }
            }
            catch (Exception ex)
            {
                IsQdrantRunning = false;
                QdrantStatus = $"Failed to start: {ex.Message}";
            }
            finally
            {
                IsQdrantStarting = false;
            }
        }

        private bool CanStart()
        {
            return CanEdit && !string.IsNullOrWhiteSpace(ModelName);
        }

        private bool CanCancel() => IsRunning || IsReindexing;

        private async Task StartAsync()
        {
            try
            {
                DescribingCompleted = false;
                Result = null;
                Error = null;
                IsRunning = true;
                Progress = 0;
                ProcessedFiles = 0;

                var targets = _targets ?? new Targets(null, null, null);
                TotalFiles = await _markiratorService.CountTargets(targets);

                var progress = new Progress<float>(value =>
                {
                    Progress = value;
                    ProcessedFiles = (int)(value / 100f * TotalFiles);
                });

                _cts = new CancellationTokenSource();

                var @params = new GenerateDescriptionsLlm_Params(targets, RewriteExisting, progress);
                Result = await _markiratorService.GenerateDescriptionsLlm(@params, _cts.Token);

                Progress = 100;
                DescribingCompleted = true;
                RequestClose?.Invoke(this, EventArgs.Empty);
            }
            catch (OperationCanceledException)
            {
                // Stopped with the STOP button: descriptions generated before stopping remain in the database,
                // so refresh the gallery tree
                DescribingCompleted = true;
            }
            catch (Exception ex)
            {
                Error = ex;
                RequestClose?.Invoke(this, EventArgs.Empty);
            }
            finally
            {
                IsRunning = false;
                _cts?.Dispose();
                _cts = null;
            }
        }

        private Task CancelAsync()
        {
            _cts?.Cancel();
            return Task.CompletedTask;
        }

        private void Close() => RequestClose?.Invoke(this, EventArgs.Empty);
    }
}
