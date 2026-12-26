using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.Services;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.ViewModels.Galleries;
using Markirator.Core;
using Markirator.Core.UseCases.Complex.GroupImagesClip;
using Microsoft.Extensions.Configuration;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.ImageGrouping;

public partial class ClipGroupingDialogViewModel : ViewModelBase, IDialogCloseSource
{
    private readonly IMarkiratorService _service;
    private readonly IPathPicker _pathPicker;
    private readonly Guid? _galleryId;
    private readonly Guid? _directoryId;
    private CancellationTokenSource? _cts;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private string _modelPath;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private int _groupCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFixedGroupCountVisible))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private bool _automatic;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private int _minimumGroupSize;

    [ObservableProperty] private bool _recompute;
    [ObservableProperty] private float _progress;
    [ObservableProperty] private string _status = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanClose))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    [NotifyCanExecuteChangedFor(nameof(BrowseModelCommand))]
    [NotifyCanExecuteChangedFor(nameof(CloseCommand))]
    private bool _isRunning;

    public bool CanClose => !IsRunning;
    public bool IsFixedGroupCountVisible => !Automatic;
    public string Scope { get; }
    public GroupImagesClip_Result? Result { get; private set; }
    public event EventHandler? RequestClose;

    public ClipGroupingDialogViewModel(IMarkiratorService service, IConfiguration configuration, GalleryNodeViewModel node,
        IPathPicker? pathPicker = null)
    {
        _service = service;
        _pathPicker = pathPicker ?? new PathPicker();
        _galleryId = node.IsGallery ? node.Id : null;
        _directoryId = node.IsGallery ? null : node.Id;
        Scope = $"{node.Name} (including subdirectories)";

        _modelPath = AppPaths.ResolveAppRelative(
            configuration["ClipGrouping:ModelPath"] ?? @"models\clip-vit-base-patch32\vision_model.onnx");

        _groupCount = int.TryParse(configuration["ClipGrouping:GroupCount"], out var count)
            ? Math.Clamp(count, 1, 200) : 10;

        _automatic = !bool.TryParse(configuration["ClipGrouping:Automatic"], out var automatic) || automatic;

        _minimumGroupSize = int.TryParse(configuration["ClipGrouping:MinimumGroupSize"], out var minimum)
            ? Math.Clamp(minimum, 2, 10000) : 5;
    }

    private bool CanStart()
    {
        return !IsRunning &&
            !string.IsNullOrWhiteSpace(ModelPath) &&
            (Automatic ? MinimumGroupSize is >= 2 and <= 10000 : GroupCount is >= 1 and <= 200);
    }

    private bool CanStop() => IsRunning;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        Result = null;
        Progress = 0;
        Status = "Loading CLIP, then encoding images and clustering...";
        _cts = new CancellationTokenSource();
        IsRunning = true;

        try
        {
            var progress = new Progress<float>(value =>
            {
                Progress = value;
                Status = value < 90 ? $"Encoding images: {value / 90 * 100:F0}%" : "Clustering images...";
            });

            var request = new GroupImagesClip_Params(
                _galleryId,
                _directoryId,
                ModelPath,
                GroupCount,
                Recompute,
                progress,
                Automatic,
                MinimumGroupSize);

            var token = _cts.Token;

            // Cached runs also perform synchronous file I/O; keep the entire operation off the UI thread.
            Result = await Task.Run(() => _service.GroupImagesClip(request, token), token);
        }
        catch (OperationCanceledException)
        {
            Status = "Stopped. Completed embeddings are cached for the next run.";
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
        finally
        {
            IsRunning = false;
            _cts.Dispose();
            _cts = null;
        }

        if (Result is not null)
            RequestClose?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop() => _cts?.Cancel();

    [RelayCommand(CanExecute = nameof(CanClose))]
    private void Close() => RequestClose?.Invoke(this, EventArgs.Empty);

    [RelayCommand(CanExecute = nameof(CanClose))]
    private async Task BrowseModelAsync()
    {
        var path = await _pathPicker.PickFileAsync(
            title: "Select CLIP ViT-B/32 vision_model.onnx",
            typeName: "ONNX vision encoder",
            patterns: ["*.onnx"]);

        if (path != null)
            ModelPath = path;
    }
}
