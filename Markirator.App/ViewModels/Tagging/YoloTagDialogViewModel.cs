using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.Services;
using Markirator.App.ViewModels.Dialogs;
using Markirator.Core;
using Markirator.Core.Inference.YoloModels;
using Markirator.Core.UseCases.Complex.GenerateTagsYolo;
using Markirator.Core.UseCases.Complex.LoadModelYolo;
using Markirator.Core.UseCases.Tools.Targets;
using Microsoft.Extensions.Configuration;
using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.Tagging
{
    public partial class YoloTagDialogViewModel : ViewModelBase, IDialogCloseSource
    {
        private static readonly Logger _log = LogManager.GetCurrentClassLogger();

        private readonly IMarkiratorService _markiratorService;
        private readonly YoloTagSettings _settings;
        private readonly IPathPicker _pathPicker;

        // Populated externally through SetFiles after construction; there are no targets until then
        private Targets? _targets;
        private CancellationTokenSource? _cts;

        private string? _lastLoadedModelPath;
        private YoloTagMode? _lastLoadedMode;

        [ObservableProperty]
        private string _modelPath;

        [ObservableProperty]
        private YoloTagMode _mode;

        [ObservableProperty]
        private float _confidence;

        [ObservableProperty]
        private int _topK;

        [ObservableProperty]
        private float _progress;

        [ObservableProperty]
        private bool _isRunning;

        [ObservableProperty]
        private int _processedFiles;

        [ObservableProperty]
        private bool _canClose;

        public bool TaggingCompleted { get; private set; }

        public YoloTagMode[] AvailableModes { get; } =
            [YoloTagMode.Classification, YoloTagMode.ObjectDetection];

        public YoloTagDialogViewModel(
            IMarkiratorService markiratorService,
            IConfiguration configuration,
            IPathPicker? pathPicker = null)
        {
            _markiratorService = markiratorService;
            _pathPicker = pathPicker ?? new PathPicker();

            _settings = new YoloTagSettings();
            configuration.GetSection("YoloTag").Bind(_settings);

            _modelPath = AppPaths.ResolveAppRelative(_settings.ModelPath ?? string.Empty);
            _mode = _settings.Mode;
            _confidence = _settings.Confidence;
            _topK = _settings.TopK;
            _isRunning = false;
            _canClose = true;

            StartTaggingCommand = new AsyncRelayCommand(StartTaggingAsync, CanStartTagging);
            CancelCommand = new AsyncRelayCommand(CancelAsync, CanCancel);
            CloseCommand = new RelayCommand(Close);
            BrowseModelPathCommand = new AsyncRelayCommand(BrowseModelPathAsync);
        }

        public IAsyncRelayCommand StartTaggingCommand { get; }
        public IAsyncRelayCommand CancelCommand { get; }
        public IRelayCommand CloseCommand { get; }
        public IAsyncRelayCommand BrowseModelPathCommand { get; }

        public event EventHandler? RequestClose;
        public Exception? Error { get; private set; }

        public void SetFiles(Targets targets)
        {
            _targets = targets;
            (StartTaggingCommand as IRelayCommand)?.NotifyCanExecuteChanged();
        }

        partial void OnModelPathChanged(string value)
        {
            (StartTaggingCommand as IRelayCommand)?.NotifyCanExecuteChanged();
        }

        partial void OnIsRunningChanged(bool value)
        {
            (StartTaggingCommand as IRelayCommand)?.NotifyCanExecuteChanged();
            (CancelCommand as IRelayCommand)?.NotifyCanExecuteChanged();
            CanClose = !value;
        }

        private bool CanStartTagging() => !IsRunning && !string.IsNullOrEmpty(ModelPath);

        private bool CanCancel() => IsRunning;

        private async Task BrowseModelPathAsync()
        {
            var path = await _pathPicker.PickFileAsync("Select YOLO ONNX model", "ONNX Model", ["*.onnx"]);
            if (path != null)
                ModelPath = path;
        }

        private async Task StartTaggingAsync()
        {
            if (string.IsNullOrEmpty(ModelPath))
                return;

            try
            {
                TaggingCompleted = false;
                Error = null;
                IsRunning = true;

                bool needReload = _lastLoadedModelPath != ModelPath || _lastLoadedMode != Mode;
                if (needReload)
                {
                    Progress = 0;

                    await _markiratorService.LoadModelYolo(new LoadModelYolo_Params(ModelPath, Mode));

                    _lastLoadedModelPath = ModelPath;
                    _lastLoadedMode = Mode;
                }

                Progress = 0;
                ProcessedFiles = 0;

                var targets = _targets ?? new Targets(null, null, null);
                var total = await _markiratorService.CountTargets(targets);

                var progress = new Progress<float>(value =>
                {
                    Progress = value;
                    ProcessedFiles = (int)(value / 100f * total);
                });

                _cts = new CancellationTokenSource();
                var @params = new GenerateTagsYolo_Params(targets, Confidence, TopK, progress);
                await _markiratorService.GenerateTagsYolo(@params, _cts.Token);

                Progress = 100;
                TaggingCompleted = true;
                RequestClose?.Invoke(this, EventArgs.Empty);
            }
            catch (OperationCanceledException)
            {
                // Stopped with the STOP button: keep the dialog open and do not show an error.
                // Files tagged before stopping remain in the database: refresh the gallery tree
                TaggingCompleted = true;
            }
            catch (Exception ex)
            {
                _log.Error(ex, "YOLO tagging failed");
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
