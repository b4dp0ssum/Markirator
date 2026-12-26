using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.Core;
using Markirator.Core.UseCases.Complex.FindRestoreMatches;
using Markirator.Core.UseCases.Tools.Targets;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.Files;

public partial class RestoreMatchViewModel : ObservableObject
{
    public Guid TargetId { get; }
    public string TargetPath { get; }
    public RestoreCandidate[] Candidates { get; }
    public string MatchStatus => Candidates.Length == 0 ? "No match" : $"{Candidates.Length} source(s)";
    public bool HasCandidates => Candidates.Length > 0;
    public bool NeedsChoice => Candidates.Length > 1;
    public bool IsResolved => !HasCandidates || Skip || SelectedSource != null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsResolved))]
    private RestoreCandidate? _selectedSource;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsResolved))]
    private bool _skip;

    public RestoreMatchViewModel(RestoreMatch match)
    {
        TargetId = match.TargetId;
        TargetPath = match.TargetPath;
        Candidates = match.Candidates;
        _selectedSource = Candidates.Length == 1 ? Candidates[0] : null;
    }
}

public partial class RestoreDialogViewModel : ViewModelBase
{
    private readonly IMarkiratorService _service;
    private readonly Targets _targets;
    private readonly ICloseable _window;
    private CancellationTokenSource? _cts;

    public RestoreScope[] Scopes { get; }
    public ObservableCollection<RestoreMatchViewModel> Matches { get; } = [];

    [ObservableProperty] private RestoreScope _selectedScope;
    [ObservableProperty] private string _status = "Choose where to look for matching files, then click FIND.";
    [ObservableProperty] private string _errors = "";
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FindCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private bool _hasResults;

    public RestoreDialogViewModel(IMarkiratorService service, Targets targets, RestoreScope[] scopes, ICloseable window)
    {
        _service = service;
        _targets = targets;
        _window = window;
        Scopes = scopes;
        _selectedScope = scopes[0];
    }

    partial void OnSelectedScopeChanged(RestoreScope value)
    {
        ClearResults();
    }

    private void ClearResults()
    {
        foreach (var match in Matches)
            match.PropertyChanged -= OnMatchChanged;
        Matches.Clear();
        HasResults = false;
    }

    private void OnMatchChanged(object? sender, PropertyChangedEventArgs e) => ApplyCommand.NotifyCanExecuteChanged();
    private bool CanFind() => !IsBusy;
    private bool CanApply() => !IsBusy && HasResults && Matches.All(x => x.IsResolved) &&
        Matches.Any(x => !x.Skip && x.SelectedSource != null);

    [RelayCommand(CanExecute = nameof(CanFind))]
    private async Task FindAsync()
    {
        ClearResults();
        Errors = "";
        IsBusy = true;
        Status = "Computing hashes and looking for matching files...";
        using var cts = new CancellationTokenSource();
        _cts = cts;
        try
        {
            var scope = SelectedScope;
            var result = await Task.Run(() => _service.FindRestoreMatches(new(_targets, scope), cts.Token), cts.Token);
            foreach (var match in result.Matches)
            {
                var row = new RestoreMatchViewModel(match);
                row.PropertyChanged += OnMatchChanged;
                Matches.Add(row);
            }
            HasResults = true;
            Status = $"{result.TotalFiles} file(s); {Matches.Count(x => x.HasCandidates)} with matches; " +
                $"{Matches.Count(x => x.NeedsChoice)} require a source choice. Select a source or check Skip.";
            if (result.UnavailableFiles.Length > 0)
                Errors = "Unavailable files (not searched):\n" + string.Join("\n", result.UnavailableFiles);
        }
        catch (OperationCanceledException) { Status = "Search cancelled."; }
        catch (Exception ex) { Status = "Search failed."; Errors = ex.Message; }
        finally { _cts = null; IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task ApplyAsync()
    {
        IsBusy = true;
        Errors = "";
        using var cts = new CancellationTokenSource();
        _cts = cts;
        var restored = 0;
        var added = 0;
        var failures = new System.Collections.Generic.List<string>();
        try
        {
            foreach (var row in Matches.Where(x => !x.Skip && x.SelectedSource != null))
            {
                cts.Token.ThrowIfCancellationRequested();
                Status = $"Restoring {row.TargetPath}";
                try
                {
                    var sourceId = row.SelectedSource!.Id;
                    added += await Task.Run(() => _service.RestoreAttributes(new(row.TargetId, sourceId), cts.Token), cts.Token);
                    restored++;
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { failures.Add($"{row.TargetPath}: {ex.Message}"); }
            }
            Status = $"Restored {restored} file(s), added {added} attribute(s). Failed: {failures.Count}.";
        }
        catch (OperationCanceledException)
        {
            Status = $"Cancelled. Restored {restored} file(s), added {added} attribute(s).";
        }
        finally
        {
            Errors = string.Join("\n", failures);
            HasResults = false;
            _cts = null;
            IsBusy = false;
        }
    }

    public void Stop() => _cts?.Cancel();

    [RelayCommand]
    private void Cancel()
    {
        if (IsBusy)
            Stop();
        else
            _window.Close();
    }
}
