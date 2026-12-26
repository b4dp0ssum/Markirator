using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.ViewModels.Galleries;
using Markirator.Core;
using Markirator.Core.UseCases.Complex.GroupImagesPerceptualHash;
using Microsoft.Extensions.Configuration;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.ImageGrouping;

public partial class PerceptualGroupingDialogViewModel : ViewModelBase, IDialogCloseSource
{
    private readonly IMarkiratorService _service;
    private readonly Guid? _galleryId;
    private readonly Guid? _directoryId;
    private CancellationTokenSource? _cts;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private int _maxDistance;
    [ObservableProperty] private bool _recompute;
    [ObservableProperty] private float _progress;
    [ObservableProperty] private string _status = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanClose))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    [NotifyCanExecuteChangedFor(nameof(CloseCommand))]
    private bool _isRunning;

    public bool CanClose => !IsRunning;
    public string Scope { get; }
    public GroupImagesPerceptualHash_Result? Result { get; private set; }
    public event EventHandler? RequestClose;

    public PerceptualGroupingDialogViewModel(IMarkiratorService service, IConfiguration configuration, GalleryNodeViewModel node)
    {
        _service = service;
        _galleryId = node.IsGallery ? node.Id : null;
        _directoryId = node.IsGallery ? null : node.Id;
        Scope = $"{node.Name} (including subdirectories)";
        _maxDistance = int.TryParse(configuration["PerceptualGrouping:MaxDistance"], out var distance)
            ? Math.Clamp(distance, 0, 64) : 6;
    }

    private bool CanStart() => !IsRunning && MaxDistance is >= 0 and <= 64;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        Result = null;
        Progress = 0;
        Status = "Hashing images, then finding similar copies...";
        _cts = new CancellationTokenSource();
        IsRunning = true;
        try
        {
            var progress = new Progress<float>(value =>
            {
                Progress = value;
                Status = value < 90 ? $"Hashing images: {value / 90 * 100:F0}%" : "Grouping similar hashes...";
            });
            var request = new GroupImagesPerceptualHash_Params(_galleryId, _directoryId, MaxDistance, Recompute, progress);
            var token = _cts.Token;
            Result = await Task.Run(() => _service.GroupImagesPerceptualHash(request, token), token);
        }
        catch (OperationCanceledException)
        {
            Status = "Stopped. Completed hashes are cached for the next run.";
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

    private bool CanStop() => IsRunning;

    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop() => _cts?.Cancel();

    [RelayCommand(CanExecute = nameof(CanClose))]
    private void Close() => RequestClose?.Invoke(this, EventArgs.Empty);
}
