using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.Services;
using Markirator.App.ViewModels.Dialogs;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.Search;

public sealed record FileSearchTypeOption(FileSearchType Type, string Name)
{
    public override string ToString() => Name;
}

public partial class FileSearchDialogViewModel : ViewModelBase, IDialogCloseSource
{
    private readonly IPathPicker _pathPicker;
    private readonly string _scope;

    public event EventHandler? RequestClose;

    public FileSearchTypeOption[] SearchTypes { get; }
    public string[] AllTags { get; }
    public FileSearchParameters? Result { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDescriptionSearch))]
    [NotifyPropertyChangedFor(nameof(IsTagSearch))]
    [NotifyPropertyChangedFor(nameof(IsFaceSearch))]
    [NotifyPropertyChangedFor(nameof(HasScoreThreshold))]
    [NotifyPropertyChangedFor(nameof(ScopeText))]
    [NotifyPropertyChangedFor(nameof(ValidationMessage))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private FileSearchTypeOption _selectedSearchType;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ValidationMessage))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private string _descriptionQuery;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ValidationMessage))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private string _tagExpression;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ValidationMessage))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private string _imagePath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ValidationMessage))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private decimal? _scoreThreshold;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScopeText))]
    private bool _includeSubdirectories;

    public bool IsDescriptionSearch => SelectedSearchType.Type == FileSearchType.Description;
    public bool IsTagSearch => SelectedSearchType.Type == FileSearchType.Tags;
    public bool IsFaceSearch => SelectedSearchType.Type == FileSearchType.Face;
    public bool HasScoreThreshold => !IsTagSearch;

    public string ScopeText
    {
        get
        {
            var depth = IncludeSubdirectories ? "including subdirectories" : "current directory only";
            return $"Selected gallery / directory: {_scope}, {depth}.";
        }
    }

    public string ValidationMessage
    {
        get
        {
            if (IsDescriptionSearch && string.IsNullOrWhiteSpace(DescriptionQuery))
                return "Enter a description to search for.";

            if (IsFaceSearch && string.IsNullOrWhiteSpace(ImagePath))
                return "Select a photo with the face to find.";

            if (HasScoreThreshold && (ScoreThreshold is null or < 0 or > 1))
                return "Minimum relevance must be between 0 and 1.";

            if (IsTagSearch && string.IsNullOrWhiteSpace(TagExpression))
                return "Enter a tag or attribute expression.";

            return string.Empty;
        }
    }

    public FileSearchDialogViewModel(
        FileSearchParameters? current,
        bool canFilterByTags,
        string scope,
        string[] allTags,
        IPathPicker pathPicker)
    {
        _pathPicker = pathPicker;
        _scope = scope;
        AllTags = allTags;

        var searchTypes = new[]
        {
            new FileSearchTypeOption(FileSearchType.Description, "Description"),
            new FileSearchTypeOption(FileSearchType.Tags, "Tags / attributes"),
            new FileSearchTypeOption(FileSearchType.Face, "Face")
        };

        SearchTypes = searchTypes
            .Where(option => canFilterByTags || option.Type != FileSearchType.Tags)
            .ToArray();

        _selectedSearchType = SearchTypes.FirstOrDefault(option => option.Type == current?.Type) ?? SearchTypes[0];
        _descriptionQuery = current?.Type == FileSearchType.Description ? current.Query : string.Empty;
        _tagExpression = current?.Type == FileSearchType.Tags ? current.Query : string.Empty;
        _imagePath = current?.ImagePath ?? string.Empty;
        _scoreThreshold = (decimal)(current?.ScoreThreshold ?? 0.3f);
        _includeSubdirectories = current?.IncludeSubdirectories ?? true;
    }

    [RelayCommand]
    private async Task BrowseImageAsync()
    {
        try
        {
            var path = await _pathPicker.PickFileAsync(
                title: "Select a photo with the face to find",
                typeName: "Images",
                patterns: ["*.jpg", "*.jpeg", "*.png", "*.bmp", "*.gif", "*.tif", "*.tiff", "*.webp"]);

            if (path != null)
                ImagePath = path;
        }
        catch (Exception ex)
        {
            await ShowDialogAsync(new Views.ErrorDialog(ex.Message, ex.ToString()));
        }
    }

    private bool CanApply() => string.IsNullOrEmpty(ValidationMessage);

    [RelayCommand(CanExecute = nameof(CanApply))]
    private void Apply()
    {
        if (!CanApply())
            return;

        var query = SelectedSearchType.Type switch
        {
            FileSearchType.Description => DescriptionQuery.Trim(),
            FileSearchType.Tags => TagExpression.Trim(),
            _ => string.Empty
        };

        Result = new FileSearchParameters(
            SelectedSearchType.Type,
            Query: query,
            ScoreThreshold: (float)(ScoreThreshold ?? 0.3m),
            ImagePath: IsFaceSearch ? ImagePath.Trim() : string.Empty,
            Scope: _scope,
            IncludeSubdirectories: IncludeSubdirectories);

        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel() => RequestClose?.Invoke(this, EventArgs.Empty);
}
