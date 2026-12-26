using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.Services;
using Markirator.App.ViewModels.Dialogs;
using Markirator.Core;
using Markirator.Core.UseCases.Complex.GenerateTagsWD;
using Markirator.Core.UseCases.Complex.LoadModelWD;
using Markirator.Core.UseCases.Tools.Targets;
using Microsoft.Extensions.Configuration;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.Tagging
{
    public partial class AutoTagDialogViewModel : ViewModelBase, IDialogCloseSource
    {
        private readonly IMarkiratorService _markiratorService;
        private readonly AutoTagSettings _settings;
        private readonly IPathPicker _pathPicker;

        // Populated externally through SetFiles after construction; there are no targets until then
        private Targets? _targets;
        private CancellationTokenSource? _cts;

        // Track the most recently loaded model parameters
        private string? _lastLoadedModelPath;
        private string? _lastLoadedTagsPath;
        private float? _lastLoadedThreshold;
        private int? _lastLoadedTopK;

        [ObservableProperty] private string _modelPath;
        [ObservableProperty] private string _tagsPath;
        [ObservableProperty] private float _threshold;
        [ObservableProperty] private int _topK;
        [ObservableProperty] private bool _rewriteExisting;
        [ObservableProperty] private float _progress;
        [ObservableProperty] private bool _isRunning;
        [ObservableProperty] private int _processedFiles;
        [ObservableProperty] private bool _canClose;

        public bool TaggingCompleted { get; private set; }

        public IAsyncRelayCommand StartTaggingCommand { get; }
        public IAsyncRelayCommand CancelCommand { get; }
        public IRelayCommand CloseCommand { get; }
        public IAsyncRelayCommand BrowseModelPathCommand { get; }
        public IAsyncRelayCommand BrowseTagsPathCommand { get; }

        public event EventHandler? RequestClose;
        public Exception? Error { get; private set; }

        public AutoTagDialogViewModel(
            IMarkiratorService markiratorService,
            IConfiguration configuration,
            IPathPicker? pathPicker = null)
        {
            _markiratorService = markiratorService;
            _pathPicker = pathPicker ?? new PathPicker();

            // Load settings from configuration
            _settings = new AutoTagSettings();
            configuration.GetSection("AutoTag").Bind(_settings);

            _modelPath = AppPaths.ResolveAppRelative(_settings.ModelPath ?? string.Empty);
            _tagsPath = AppPaths.ResolveAppRelative(_settings.TagsPath ?? string.Empty);
            _threshold = _settings.Threshold;
            _topK = _settings.TopK;
            _rewriteExisting = false;
            _isRunning = false;
            _canClose = true;

            StartTaggingCommand = new AsyncRelayCommand(StartTaggingAsync, CanStartTagging);
            CancelCommand = new AsyncRelayCommand(CancelAsync, CanCancel);
            CloseCommand = new RelayCommand(Close);
            BrowseModelPathCommand = new AsyncRelayCommand(BrowseModelPathAsync);
            BrowseTagsPathCommand = new AsyncRelayCommand(BrowseTagsPathAsync);
        }

        /// <summary>
        /// Sets the files to process
        /// </summary>
        public void SetFiles(Targets targets)
        {
            _targets = targets;
            (StartTaggingCommand as IRelayCommand)?.NotifyCanExecuteChanged();
        }

        partial void OnIsRunningChanged(bool value)
        {
            (StartTaggingCommand as IRelayCommand)?.NotifyCanExecuteChanged();
            (CancelCommand as IRelayCommand)?.NotifyCanExecuteChanged();
            CanClose = !value;
        }

        private bool CanStartTagging()
        {
            return !IsRunning &&
                !string.IsNullOrEmpty(ModelPath) &&
                !string.IsNullOrEmpty(TagsPath);
        }

        private bool CanCancel() => IsRunning;

        private async Task BrowseModelPathAsync()
        {
            var path = await _pathPicker.PickFileAsync("Select ONNX model file", "ONNX Model", ["*.onnx"]);
            if (path != null)
                ModelPath = path;
        }

        private async Task BrowseTagsPathAsync()
        {
            var path = await _pathPicker.PickFileAsync("Select tags file", "CSV/TXT Files", ["*.csv", "*.txt"]);
            if (path != null)
                TagsPath = path;
        }

        private async Task StartTaggingAsync()
        {
            if (string.IsNullOrEmpty(ModelPath) || string.IsNullOrEmpty(TagsPath))
                return;

            try
            {
                TaggingCompleted = false;
                Error = null;
                IsRunning = true;

                // Check whether the model needs to be reloaded
                bool needReload = _lastLoadedModelPath != ModelPath ||
                                  _lastLoadedTagsPath != TagsPath ||
                                  _lastLoadedThreshold != Threshold ||
                                  _lastLoadedTopK != TopK;

                if (needReload)
                {
                    Progress = 0;

                    var loadModelParams = new LoadModelWD_Params(ModelPath, TagsPath);
                    await _markiratorService.LoadModelWD(loadModelParams);

                    _lastLoadedModelPath = ModelPath;
                    _lastLoadedTagsPath = TagsPath;
                    _lastLoadedThreshold = Threshold;
                    _lastLoadedTopK = TopK;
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

                var @params = new GenerateTagsWD_Params(targets,
                    RewriteExisting,
                    Threshold,
                    TopK,
                    progress);

                await _markiratorService.GenerateTagsWD(@params, _cts.Token);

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
