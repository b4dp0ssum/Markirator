using Avalonia.Collections;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.Services;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.Search;
using Markirator.App.ViewModels.Settings;
using Markirator.App.ViewModels.Tagging;
using Markirator.App.Views;
using Markirator.Core;
using Markirator.Core.UseCases.Complex.ReindexPath;
using Markirator.Core.UseCases.Directories.GetDirectoriesForGallery;
using Markirator.Core.UseCases.FileAttributes.CreateOrUpdateFileAttribute;
using Markirator.Core.UseCases.FileAttributes.DeleteFileAttributesByIds;
using Markirator.Core.UseCases.FileAttributes.GetAttributeCountsByFileIds;
using Markirator.Core.UseCases.FileAttributes.GetFileAttributes;
using Markirator.Core.UseCases.Files.DeleteFilesByIds;
using Markirator.Core.UseCases.Files.GetFileCountsByDirectoryIds;
using Markirator.Core.UseCases.Files.GetFileInfosForDirectory;
using Markirator.Core.UseCases.Files.GetTaggedFileCountsByDirectoryIds;
using Markirator.Core.UseCases.Galleries.CreateOrUpdateGallery;
using Markirator.Core.UseCases.Galleries.DeleteGallery;
using Markirator.Core.UseCases.Tools.Targets;
using Microsoft.Extensions.Configuration;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.MainWindow
{
    public partial class MainWindowViewModel : ViewModelBase
    {
        private static readonly Logger _log = LogManager.GetCurrentClassLogger();

        private readonly IMarkiratorService _markiratorService;
        private readonly IConfigurationRoot _configuration;
        private readonly IPathPicker _pathPicker;
        private AutoTagDialogViewModel? _autoTagDialogViewModel;
        private YoloTagDialogViewModel? _yoloTagDialogViewModel;
        private LlmDescribeDialogViewModel? _llmDescribeDialogViewModel;

        public DialogOverlayViewModel Dialogs { get; } = new();

        public string WindowTitle { get; } =
            $"Markirator v{typeof(MainWindowViewModel).Assembly.GetName().Version?.ToString(3) ?? "unknown"} - Gallery Manager";

        [ObservableProperty]
        private ObservableCollection<GalleryNodeViewModel> _galleries;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(FilterByTagsCommand))]
        [NotifyCanExecuteChangedFor(nameof(OpenFileSearchCommand))]
        [NotifyCanExecuteChangedFor(nameof(SearchByDescriptionCommand))]
        private GalleryNodeViewModel? _selectedGallery;

        [ObservableProperty]
        private ObservableCollection<FileInfoViewModel> _files;

        public DataGridCollectionView FilesView { get; private set; }

        partial void OnFilesChanged(ObservableCollection<FileInfoViewModel> value)
        {
            FilesView = new DataGridCollectionView(value);
            OnPropertyChanged(nameof(FilesView));
        }

        [ObservableProperty]
        private ObservableCollection<FileAttributeViewModel> _attributes;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddAttributeCommand))]
        private FileInfoViewModel? _selectedFile;

        [ObservableProperty]
        private FileAttributeViewModel? _selectedAttribute;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(DeleteSelectedAttributesCommand))]
        private bool _hasSelectedAttributes;

        private List<FileAttributeViewModel> _selectedAttributes = [];

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(DeleteSelectedFilesCommand))]
        [NotifyCanExecuteChangedFor(nameof(CopySelectedFilesCommand))]
        [NotifyCanExecuteChangedFor(nameof(ClearSelectedFilesAttributesCommand))]
        [NotifyCanExecuteChangedFor(nameof(RestoreFilesCommand))]
        [NotifyCanExecuteChangedFor(nameof(AddFilesToSetCommand))]
        [NotifyCanExecuteChangedFor(nameof(RemoveFilesFromSetCommand))]
        private bool _hasSelectedFiles;

        private List<FileInfoViewModel> _selectedFiles = [];

        // --- Search by descriptions / faces / tags ---

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SearchByDescriptionCommand))]
        [NotifyCanExecuteChangedFor(nameof(FilterByTagsCommand))]
        private string _searchQuery = string.Empty;

        /// <summary>
        /// Dictionary of all known tags: autocomplete source for the search dialog
        /// </summary>
        [ObservableProperty]
        private string[] _allTags = [];

        [ObservableProperty]
        private float _searchScoreThreshold = 0.3f;

        /// <summary>
        /// The files grid shows search results rather than the contents of the selected tree node
        /// </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsScoreVisible))]
        [NotifyPropertyChangedFor(nameof(IsSetOpen))]
        [NotifyPropertyChangedFor(nameof(SearchSummary))]
        [NotifyPropertyChangedFor(nameof(CanClearSearch))]
        [NotifyCanExecuteChangedFor(nameof(RemoveFilesFromSetCommand))]
        private bool _isSearchMode;

        /// <summary>
        /// Only search results have relevance scores: the Score column is empty outside search mode
        /// </summary>
        public bool IsScoreVisible => IsSearchMode && !HasImageGroups && AppliedSearch?.Type != FileSearchType.Tags;

        [ObservableProperty]
        private string _searchStatus = string.Empty;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SearchByDescriptionCommand))]
        [NotifyCanExecuteChangedFor(nameof(FilterByTagsCommand))]
        [NotifyCanExecuteChangedFor(nameof(OpenFileSearchCommand))]
        [NotifyPropertyChangedFor(nameof(CanClearSearch))]
        private bool _isSearching;

        // Only the latest list request may update the grid and search state.
        private long _filesRequestVersion;

        // --- Selected file preview ---

        /// <summary>
        /// Extensions that Avalonia (Skia) can decode
        /// </summary>
        private static readonly HashSet<string> PreviewImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp"
        };

        /// <summary>
        /// Large files are decoded at this reduced width: the preview panel is smaller anyway
        /// </summary>
        private const int PreviewDecodeWidth = 1600;

        private const long PreviewFullDecodeMaxBytes = 2 * 1024 * 1024;

        private CancellationTokenSource? _previewCts;

        [ObservableProperty]
        private Bitmap? _previewImage;

        [ObservableProperty]
        private bool _isPreviewLoading;

        /// <summary>
        /// Reason the image is not displayed (unsupported file type, unavailable file, etc.)
        /// </summary>
        [ObservableProperty]
        private string _previewStatus = string.Empty;

        /// <summary>
        /// Whether the preview panel is visible. When hidden, its space is given to attributes,
        /// and images are not decoded at all
        /// </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(AttributesRowSpan))]
        private bool _isPreviewVisible = true;

        /// <summary>
        /// Number of right-column rows spanned by attributes: all three when the preview is hidden
        /// (attributes, splitter, preview)
        /// </summary>
        public int AttributesRowSpan => IsPreviewVisible ? 1 : 3;

        // --- Gallery indexing ---

        private CancellationTokenSource? _indexingCts;

        /// <summary>
        /// Indexing is in progress: work runs in the background, and gallery commands are disabled
        /// </summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddGalleryCommand))]
        [NotifyCanExecuteChangedFor(nameof(EditGalleryCommand))]
        [NotifyCanExecuteChangedFor(nameof(CloneGalleryCommand))]
        [NotifyCanExecuteChangedFor(nameof(DeleteGalleryCommand))]
        [NotifyCanExecuteChangedFor(nameof(ReindexGalleryCommand))]
        [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
        [NotifyCanExecuteChangedFor(nameof(RestoreFilesCommand))]
        [NotifyCanExecuteChangedFor(nameof(CopySelectedFilesCommand))]
        [NotifyCanExecuteChangedFor(nameof(AddRootSetCommand))]
        [NotifyCanExecuteChangedFor(nameof(AddSelectedFilesAttributesCommand))]
        [NotifyCanExecuteChangedFor(nameof(AddChildSetCommand))]
        [NotifyCanExecuteChangedFor(nameof(RenameSetCommand))]
        [NotifyCanExecuteChangedFor(nameof(DeleteSetCommand))]
        [NotifyCanExecuteChangedFor(nameof(DuplicateSetCommand))]
        [NotifyCanExecuteChangedFor(nameof(AddFilesToSetCommand))]
        [NotifyCanExecuteChangedFor(nameof(RemoveFilesFromSetCommand))]
        private bool _isIndexing;

        [ObservableProperty]
        private float _indexProgress;

        [ObservableProperty]
        private string _indexStatus = string.Empty;

        /// <summary>
        /// The total file count is not yet known: the progress bar is indeterminate
        /// </summary>
        [ObservableProperty]
        private bool _isIndexIndeterminate;

        public MainWindowViewModel(
            IMarkiratorService markiratorService,
            IConfigurationRoot configuration,
            IPathPicker? pathPicker = null)
        {
            _markiratorService = markiratorService;
            _configuration = configuration;
            _pathPicker = pathPicker ?? new PathPicker();
            _galleries = [];
            _files = [];
            FilesView = new DataGridCollectionView(_files);
            _attributes = [];

            RunDetached(LoadGalleriesAsync(), nameof(LoadGalleriesAsync));
            RunDetached(LoadAllTagsAsync(), nameof(LoadAllTagsAsync));
        }

        partial void OnSelectedGalleryChanged(GalleryNodeViewModel? value)
        {
            SelectedSet = null;
            UpdateSetsGallery();
            SearchQuery = string.Empty;
            LoadFilesForSelectedDirectoryNode();
        }

        partial void OnSelectedFileChanged(FileInfoViewModel? value)
        {
            RunDetached(LoadAttributesForSelectedFile(), nameof(LoadAttributesForSelectedFile));
            RunDetached(LoadPreviewForSelectedFile(), nameof(LoadPreviewForSelectedFile));
        }

        partial void OnIsPreviewVisibleChanged(bool value)
        {
            // Release the image when hidden; load the current file's image when shown
            RunDetached(LoadPreviewForSelectedFile(), nameof(LoadPreviewForSelectedFile));
        }

        /// <summary>
        /// Starts a task from a synchronous context (constructor, property change handler)
        /// where it cannot be awaited. Otherwise, task exceptions remain unobserved
        /// and are silently lost during garbage collection.
        /// </summary>
        private static void RunDetached(Task task, string operation)
        {
            _ = task.ContinueWith(
                t => _log.Error(t.Exception, "Unobserved failure in {Operation}", operation),
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted,
                TaskScheduler.Default);
        }

        private bool CanExecuteForGallery(GalleryNodeViewModel? g) => g != null;
        private bool CanExecuteForGalleryOnly(GalleryNodeViewModel? g) => g != null && g.IsGallery;

        // Commands that change index contents: unavailable while indexing is in progress
        private bool CanExecuteWhileIdle(GalleryNodeViewModel? g) => g != null && !IsIndexing;
        private bool CanExecuteForGalleryOnlyWhileIdle(GalleryNodeViewModel? g) => g != null && g.IsGallery && !IsIndexing;
        private bool CanStartIndexing() => !IsIndexing;
        private bool CanExecuteForAttribute(FileAttributeViewModel? a) => a != null;
        private bool CanExecuteAddAttribute() => SelectedFile != null;
        private bool CanExecuteDeleteSelectedAttributes() => HasSelectedAttributes;
        private bool CanExecuteDeleteSelectedFiles() => HasSelectedFiles;

        public void UpdateSelectedAttributes(IEnumerable<FileAttributeViewModel> attributes)
        {
            _selectedAttributes = [.. attributes];
            HasSelectedAttributes = _selectedAttributes.Count > 0;
        }

        public void UpdateSelectedFiles(IEnumerable<FileInfoViewModel> files)
        {
            _selectedFiles = [.. files];
            HasSelectedFiles = _selectedFiles.Count > 0;
            AddFilesToSetCommand.NotifyCanExecuteChanged();
            RemoveFilesFromSetCommand.NotifyCanExecuteChanged();
            AddSelectedFilesAttributesCommand.NotifyCanExecuteChanged();
        }

        private async void LoadFilesForSelectedDirectoryNode()
        {
            if (SelectedSet != null)
            {
                await LoadSetFilesAsync();
                return;
            }
            ClearImageGroups();
            var requestVersion = ++_filesRequestVersion;
            var gallery = SelectedGallery;
            // Selecting a tree node exits search results mode
            IsSearching = false;
            IsSearchMode = false;
            AppliedSearch = null;
            SearchStatus = string.Empty;

            Files.Clear();
            Attributes.Clear();
            SelectedFile = null;
            UpdateSelectedFiles([]);
            UpdateSelectedAttributes([]);

            if (gallery == null || string.IsNullOrEmpty(gallery.Path))
                return;

            try
            {
                var @params = new GetFileInfosForDirectory_Params(
                    gallery.IsGallery ? gallery.Id : null,
                    gallery.IsGallery ? null : gallery.Id,
                    gallery.Path);

                var files = await _markiratorService.GetRootFileInfosForGallery(@params);

                if (requestVersion != _filesRequestVersion)
                    return;

                var fileVms = files.Select(f => new FileInfoViewModel(f)).ToArray();
                foreach (var vm in fileVms)
                    Files.Add(vm);

                await RefreshAttributeCountsAsync();
            }
            catch (Exception ex)
            {
                if (requestVersion != _filesRequestVersion)
                    return;

                _log.Error(ex, "Failed to load files for node {Path}", gallery.Path);
                await ShowErrorDialogAsync(ex);
            }
        }

        /// <summary>
        /// Reloads attribute counts for files in the grid. Batch annotation (auto-tagging,
        /// YOLO, LLM descriptions) changes attributes of all files, not just the selected one,
        /// so refresh the entire Attributes column; otherwise, counts reflect the previous
        /// database state until each row is manually selected
        /// </summary>
        private async Task RefreshAttributeCountsAsync()
        {
            // Files found outside galleries have no database record and therefore no attributes
            var indexed = Files.Where(f => f.IsIndexed).ToArray();
            if (indexed.Length == 0)
                return;

            var counts = await _markiratorService.GetAttributeCountsByFileIds(
                new GetAttributeCountsByFileIds_Params([.. indexed.Select(f => f.Id)]));

            foreach (var vm in indexed)
                vm.AttributeCount = counts.GetValueOrDefault(vm.Id, 0);
        }

        private async Task LoadAttributesForSelectedFile()
        {
            var file = SelectedFile;
            Attributes.Clear();
            UpdateSelectedAttributes([]);

            // Files found outside galleries have no database record and therefore no attributes
            if (file == null || !file.IsIndexed)
                return;

            try
            {
                var @params = new GetFileAttributes_Params(file.Id);
                var fileAttributes = await _markiratorService.GetFileAttributes(@params);

                if (SelectedFile != file)
                    return;

                Attributes.Clear();
                foreach (var attr in fileAttributes)
                    Attributes.Add(new FileAttributeViewModel(attr));

                file.AttributeCount = fileAttributes.Length;
            }
            catch (Exception ex)
            {
                _log.Error(ex, "Failed to load attributes for file {FilePath}", SelectedFile?.FilePath);
                await ShowErrorDialogAsync(ex);
            }
        }

        /// <summary>
        /// Displays the selected file in the preview panel. Decoding runs in the background,
        /// canceling any previous unfinished load.
        /// </summary>
        private async Task LoadPreviewForSelectedFile()
        {
            _previewCts?.Cancel();
            _previewCts?.Dispose();

            var cts = new CancellationTokenSource();
            _previewCts = cts;

            // The canceled load can no longer reset the flag: it now belongs to this call
            IsPreviewLoading = false;

            var file = SelectedFile;

            if (file == null || !IsPreviewVisible)
            {
                SetPreview(null, string.Empty);
                return;
            }

            var filePath = file.FilePath;

            if (!PreviewImageExtensions.Contains(Path.GetExtension(filePath)))
            {
                SetPreview(null, "No preview for this file type");
                return;
            }

            SetPreview(null, string.Empty);
            IsPreviewLoading = true;

            try
            {
                var bitmap = await Task.Run(() => DecodePreview(filePath), cts.Token);

                if (cts.IsCancellationRequested)
                {
                    bitmap?.Dispose();
                    return;
                }

                SetPreview(bitmap, bitmap == null ? "File not found" : string.Empty);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _log.Error(ex, "Failed to build preview for file {FilePath}", filePath);

                if (!cts.IsCancellationRequested)
                    SetPreview(null, "Preview is not available");
            }
            finally
            {
                if (ReferenceEquals(_previewCts, cts))
                    IsPreviewLoading = false;
            }
        }

        private static Bitmap? DecodePreview(string filePath)
        {
            if (!File.Exists(filePath))
                return null;

            var length = new System.IO.FileInfo(filePath).Length;

            using var stream = File.OpenRead(filePath);

            return length > PreviewFullDecodeMaxBytes
                ? Bitmap.DecodeToWidth(stream, PreviewDecodeWidth, BitmapInterpolationMode.HighQuality)
                : new Bitmap(stream);
        }

        /// <summary>
        /// Release the previous image only after rendering the new one: the render thread
        /// may still hold its texture for the current frame
        /// </summary>
        private void SetPreview(Bitmap? bitmap, string status)
        {
            var previous = PreviewImage;

            PreviewImage = bitmap;
            PreviewStatus = status;

            if (previous != null && !ReferenceEquals(previous, bitmap))
                Dispatcher.UIThread.Post(previous.Dispose, DispatcherPriority.Background);
        }

        /// <summary>
        /// Gallery display name: user-defined, or the root folder name as a fallback
        /// </summary>
        private static string BuildGalleryDisplayName(string? name, string rootPath, Guid id)
        {
            if (!string.IsNullOrWhiteSpace(name))
                return name;

            var folderName = Path.GetFileName(rootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

            return string.IsNullOrWhiteSpace(folderName) ? $"Gallery {id}" : folderName;
        }

        [RelayCommand]
        private async Task LoadGalleriesAsync()
        {
            try
            {
                Galleries.Clear();

                var galleries = await _markiratorService.GetAllGalleries();

                foreach (var gallery in galleries)
                {
                    var galleryNode = new GalleryNodeViewModel(
                        BuildGalleryDisplayName(gallery.Name, gallery.RootPath, gallery.Id),
                        gallery.RootPath,
                        true,
                        gallery.Id,
                        gallery.Regex);

                    await LoadDirectoriesAsync(galleryNode, gallery.RootPath);

                    Galleries.Add(galleryNode);
                }
            }
            catch (Exception ex)
            {
                _log.Error(ex, "Failed to load galleries");
                await ShowErrorDialogAsync(ex);
            }
        }

        private async Task LoadDirectoriesAsync(GalleryNodeViewModel parentNode, string parentPath)
        {
            try
            {
                var galleryId = parentNode.IsGallery ? parentNode.Id : FindGalleryId(parentNode);

                var @params = new GetDirectoriesForGallery_Params(galleryId);
                var directories = await _markiratorService.GetDirectoriesForGallery(@params);

                var directoryIds = directories.Select(d => d.Id).ToArray();
                var fileCounts = await _markiratorService.GetFileCountsByDirectoryIds(new GetFileCountsByDirectoryIds_Params(directoryIds));
                var taggedCounts = await _markiratorService.GetTaggedFileCountsByDirectoryIds(new GetTaggedFileCountsByDirectoryIds_Params(directoryIds));

                // Compare paths case-insensitively: on Windows, d:\photos and D:\Photos are the same directory
                var normalizedRoot = parentPath.TrimEnd(Path.DirectorySeparatorChar);
                var rootDir = directories.FirstOrDefault(d => string.Equals(
                    d.Path.TrimEnd(Path.DirectorySeparatorChar),
                    normalizedRoot,
                    StringComparison.OrdinalIgnoreCase));
                if (rootDir != null)
                {
                    parentNode.DirectoryId = rootDir.Id;
                    parentNode.FileCount = fileCounts.GetValueOrDefault(rootDir.Id, 0);
                    parentNode.TaggedFileCount = taggedCounts.GetValueOrDefault(rootDir.Id, 0);
                }

                var directoriesByParent = directories
                    .GroupBy(d => Path.GetDirectoryName(d.Path) ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

                await BuildDirectoryTreeAsync(parentNode, parentPath, directoriesByParent, galleryId, fileCounts, taggedCounts);
                AggregateNodeCoverage(parentNode);
            }
            catch (Exception ex)
            {
                // Propagate the error to LoadGalleriesAsync; otherwise, an unavailable database
                // appears as an empty gallery tree with no indication of the cause
                _log.Error(ex, "Failed to load directories for gallery node {Path}", parentPath);
                throw;
            }
        }

        private async Task BuildDirectoryTreeAsync(
            GalleryNodeViewModel parentNode,
            string parentPath,
            Dictionary<string, List<Core.GalleryManagement.Model.DirectoryInfo>> directoriesByParent,
            Guid galleryId,
            Dictionary<Guid, int> fileCounts,
            Dictionary<Guid, int> taggedCounts)
        {
            var normalizedParentPath = parentPath.TrimEnd(Path.DirectorySeparatorChar);

            if (!directoriesByParent.TryGetValue(normalizedParentPath, out var childDirs))
                return;

            foreach (var dir in childDirs)
            {
                var dirNode = new GalleryNodeViewModel(
                    Path.GetFileName(dir.Path) ?? dir.Path,
                    dir.Path,
                    false,
                    dir.Id);

                dirNode.FileCount = fileCounts.GetValueOrDefault(dir.Id, 0);
                dirNode.TaggedFileCount = taggedCounts.GetValueOrDefault(dir.Id, 0);
                parentNode.AddChild(dirNode);

                await BuildDirectoryTreeAsync(dirNode, dir.Path, directoriesByParent, galleryId, fileCounts, taggedCounts);
            }
        }

        private static (int files, int tagged) AggregateNodeCoverage(GalleryNodeViewModel node)
        {
            int files = node.FileCount;
            int tagged = node.TaggedFileCount;

            foreach (var child in node.Children)
            {
                var (childFiles, childTagged) = AggregateNodeCoverage(child);
                files += childFiles;
                tagged += childTagged;
            }

            node.TotalFileCount = files;
            node.TotalTaggedFileCount = tagged;

            return (files, tagged);
        }

        private static void CollectAllNodes(GalleryNodeViewModel node, List<GalleryNodeViewModel> result)
        {
            result.Add(node);
            foreach (var child in node.Children)
                CollectAllNodes(child, result);
        }

        /// <summary>
        /// Database tags have changed: refresh both tree tag coverage and the autocomplete dictionary
        /// </summary>
        private async Task RefreshTagsAsync()
        {
            await LoadAllTagsAsync();
            await RefreshTagCoverageAsync();
        }

        private async Task LoadAllTagsAsync()
        {
            try
            {
                AllTags = await _markiratorService.GetAllTags();
            }
            catch (Exception ex)
            {
                // Autocomplete is optional: tag filtering still works without the dictionary,
                // so do not interrupt the user with an error dialog
                _log.Error(ex, "Failed to load tag dictionary");
            }
        }

        /// <summary>
        /// Reloads file and tagged-file counts throughout the gallery tree.
        /// Traverse all galleries, not just the selected branch: annotation starts from a node's context menu,
        /// and right-clicking the tree does not change selection, so the node under the pointer and <see cref="SelectedGallery"/>
        /// may belong to different galleries, or there may be no selection at all
        /// </summary>
        private async Task RefreshTagCoverageAsync()
        {
            if (Galleries.Count == 0)
                return;

            try
            {
                var allNodes = new List<GalleryNodeViewModel>();
                foreach (var gallery in Galleries)
                    CollectAllNodes(gallery, allNodes);

                // A gallery root's Id identifies the gallery, but counts are keyed by directory
                var directoryIds = allNodes
                    .Select(n => n.DirectoryId)
                    .Where(id => id != Guid.Empty)
                    .Distinct()
                    .ToArray();

                if (directoryIds.Length == 0)
                    return;

                var fileCounts = await _markiratorService.GetFileCountsByDirectoryIds(
                    new GetFileCountsByDirectoryIds_Params(directoryIds));
                var taggedCounts = await _markiratorService.GetTaggedFileCountsByDirectoryIds(
                    new GetTaggedFileCountsByDirectoryIds_Params(directoryIds));

                foreach (var node in allNodes)
                {
                    if (node.DirectoryId == Guid.Empty)
                        continue;

                    node.FileCount = fileCounts.GetValueOrDefault(node.DirectoryId, 0);
                    node.TaggedFileCount = taggedCounts.GetValueOrDefault(node.DirectoryId, 0);
                }

                foreach (var gallery in Galleries)
                    AggregateNodeCoverage(gallery);
            }
            catch (Exception ex)
            {
                // Refreshing counts is not a user action: do not interrupt with a dialog,
                // but do not silently discard the error either
                _log.Error(ex, "Failed to refresh tag coverage");
            }
        }

        private Guid FindGalleryId(GalleryNodeViewModel node)
        {
            return FindRootGallery(node)?.Id ?? Galleries.FirstOrDefault()?.Id ?? Guid.Empty;
        }

        private GalleryNodeViewModel? FindRootGallery(GalleryNodeViewModel node)
        {
            if (node.IsGallery)
                return node;
            foreach (var gallery in Galleries)
                if (ContainsNode(gallery, node))
                    return gallery;
            return null;
        }

        private static bool ContainsNode(GalleryNodeViewModel parent, GalleryNodeViewModel target)
        {
            foreach (var child in parent.Children)
                if (child == target || ContainsNode(child, target))
                    return true;
            return false;
        }

        /// <summary>
        /// Runs a long operation on a background thread, showing a busy indicator in the UI.
        /// All file system and database work runs off the UI thread to keep the window responsive.
        /// </summary>
        private async Task<T> RunBusyAsync<T>(string status, Func<CancellationToken, Task<T>> work)
        {
            using var cts = new CancellationTokenSource();
            _indexingCts = cts;

            IsIndexing = true;
            IsIndexIndeterminate = true;
            IndexProgress = 0;
            IndexStatus = status;

            try
            {
                return await Task.Run(() => work(cts.Token), cts.Token);
            }
            finally
            {
                _indexingCts = null;
                IsIndexing = false;
                IsIndexIndeterminate = false;
                IndexProgress = 0;
                IndexStatus = string.Empty;
            }
        }

        private Task RunBusyAsync(string status, Func<CancellationToken, Task> work)
        {
            return RunBusyAsync<object?>(status, async token =>
            {
                await work(token);
                return null;
            });
        }

        /// <summary>
        /// Runs indexing on a background thread, displaying progress in the UI.
        /// </summary>
        private Task<T> RunIndexingAsync<T>(Func<IProgress<ReindexProgress>, CancellationToken, Task<T>> work)
        {
            // Progress is created on the UI thread, so reports are delivered back to the UI thread
            var progress = new Progress<ReindexProgress>(OnIndexProgressChanged);

            return RunBusyAsync("Scanning files...", token => work(progress, token));
        }

        private Task RunIndexingAsync(Func<IProgress<ReindexProgress>, CancellationToken, Task> work)
        {
            return RunIndexingAsync<object?>(async (progress, token) =>
            {
                await work(progress, token);
                return null;
            });
        }

        private void OnIndexProgressChanged(ReindexProgress value)
        {
            switch (value.Stage)
            {
                case ReindexStage.Scanning:
                    IsIndexIndeterminate = true;
                    IndexStatus = "Scanning files...";
                    break;

                case ReindexStage.Indexing:
                    IsIndexIndeterminate = false;
                    IndexProgress = value.Percent;
                    IndexStatus = $"Indexing {value.Processed} / {value.Total}";
                    break;

                case ReindexStage.Cleanup:
                    IsIndexIndeterminate = true;
                    IndexStatus = "Cleaning up...";
                    break;
            }
        }

        [RelayCommand]
        private void CancelIndexing()
        {
            _indexingCts?.Cancel();
            IndexStatus = "Stopping...";
        }

        [RelayCommand(CanExecute = nameof(CanStartIndexing))]
        private async Task AddGalleryAsync()
        {
            var dialog = new GalleryEditorDialog(pathPicker: _pathPicker);

            await ShowDialogAsync(dialog);

            if (dialog.DataContext is GalleryEditorDialogViewModel vm && vm.IsConfirmed)
            {
                try
                {
                    var gallery = await RunIndexingAsync((progress, token) =>
                        _markiratorService.CreateOrUpdateGallery(
                            new CreateOrUpdateGallery_Params(
                                null,
                                vm.Name,
                                string.IsNullOrWhiteSpace(vm.Regex) ? null : vm.Regex,
                                vm.RootPath,
                                progress),
                            token));

                    var galleryNode = new GalleryNodeViewModel(
                        BuildGalleryDisplayName(gallery.Name, gallery.RootPath, gallery.Id),
                        gallery.RootPath,
                        true,
                        gallery.Id,
                        gallery.Regex);

                    await LoadDirectoriesAsync(galleryNode, gallery.RootPath);

                    Galleries.Add(galleryNode);
                }
                catch (OperationCanceledException)
                {
                    // The gallery is created but only partially indexed: rebuild the tree from the database
                    await LoadGalleriesAsync();
                }
                catch (Exception ex)
                {
                    await ShowErrorDialogAsync(ex);
                }
            }
        }

        [RelayCommand(CanExecute = nameof(CanExecuteWhileIdle))]
        private async Task DeleteGalleryAsync(GalleryNodeViewModel? galleryNode)
        {
            if (galleryNode == null)
                return;

            try
            {
                // Deletion affects all gallery directories, files, and attributes, so run it in the background
                var @params = new DeleteGallery_CaseRequest(galleryNode.Id);
                await RunBusyAsync(
                    "Deleting gallery...",
                    token => _markiratorService.DeleteGallery(@params, token));

                Galleries.Remove(galleryNode);
                if (SelectedGallery == galleryNode || SetsGalleryId == galleryNode.Id)
                    SelectedGallery = null;
            }
            catch (OperationCanceledException)
            {
                // The gallery is partially deleted: rebuild the tree from the database
                await LoadGalleriesAsync();
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        [RelayCommand(CanExecute = nameof(CanExecuteForGallery))]
        private async Task RefreshGalleryAsync(GalleryNodeViewModel? galleryNode)
        {
            if (galleryNode == null)
                return;

            try
            {
                galleryNode.Children.Clear();
                await LoadDirectoriesAsync(galleryNode, galleryNode.Path);
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        [RelayCommand(CanExecute = nameof(CanExecuteForGalleryOnlyWhileIdle))]
        private async Task EditGalleryAsync(GalleryNodeViewModel? galleryNode)
        {
            if (galleryNode == null || !galleryNode.IsGallery)
                return;

            try
            {
                var dialog = new GalleryEditorDialog(galleryNode.Id, galleryNode.Name, galleryNode.Regex, galleryNode.Path, _pathPicker);

                await ShowDialogAsync(dialog);

                if (dialog.DataContext is GalleryEditorDialogViewModel vm && vm.IsConfirmed)
                {
                    await RunIndexingAsync((progress, token) =>
                        _markiratorService.CreateOrUpdateGallery(
                            new CreateOrUpdateGallery_Params(
                                vm.Id,
                                vm.Name,
                                string.IsNullOrWhiteSpace(vm.Regex) ? null : vm.Regex,
                                vm.RootPath,
                                progress),
                            token));

                    galleryNode.Path = vm.RootPath;
                    galleryNode.Name = BuildGalleryDisplayName(vm.Name, vm.RootPath, galleryNode.Id);
                    galleryNode.Regex = vm.Regex;

                    await RefreshSelectedNodeAsync();
                }
            }
            catch (OperationCanceledException)
            {
                // The gallery is saved but only partially indexed: rebuild the tree from the database
                await LoadGalleriesAsync();
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        [RelayCommand(CanExecute = nameof(CanExecuteForGalleryOnlyWhileIdle))]
        private async Task CloneGalleryAsync(GalleryNodeViewModel? galleryNode)
        {
            if (galleryNode == null || !galleryNode.IsGallery)
                return;

            try
            {
                var cloneName = BuildGalleryCloneName(galleryNode.Name);

                var gallery = await RunIndexingAsync((progress, token) =>
                    _markiratorService.CreateOrUpdateGallery(
                        new CreateOrUpdateGallery_Params(
                            null,
                            cloneName,
                            galleryNode.Regex,
                            galleryNode.Path,
                            progress),
                        token));

                var galleryNodeClone = new GalleryNodeViewModel(
                    BuildGalleryDisplayName(gallery.Name, gallery.RootPath, gallery.Id),
                    gallery.RootPath,
                    true,
                    gallery.Id,
                    gallery.Regex);

                await LoadDirectoriesAsync(galleryNodeClone, gallery.RootPath);

                Galleries.Add(galleryNodeClone);
            }
            catch (OperationCanceledException)
            {
                // The clone is created but only partially indexed: rebuild the tree from the database
                await LoadGalleriesAsync();
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        private string BuildGalleryCloneName(string name)
        {
            var existingNames = Galleries
                .Select(gallery => gallery.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var cloneName = $"{name} (copy)";
            var copyNumber = 2;

            while (existingNames.Contains(cloneName))
            {
                cloneName = $"{name} (copy {copyNumber})";
                copyNumber++;
            }

            return cloneName;
        }

        [RelayCommand(CanExecute = nameof(CanExecuteWhileIdle))]
        private async Task ReindexGalleryAsync(GalleryNodeViewModel? galleryNode)
        {
            if (galleryNode == null)
                return;

            try
            {
                Guid galleryId;
                string? regex;
                if (galleryNode.IsGallery)
                {
                    galleryId = galleryNode.Id;
                    regex = galleryNode.Regex;
                }
                else
                {
                    var rootGallery = FindRootGallery(galleryNode);
                    if (rootGallery == null) return;
                    galleryId = rootGallery.Id;
                    regex = rootGallery.Regex;
                }

                var dialog = new ReindexDialog();
                await ShowDialogAsync(dialog);
                if (dialog.DataContext is not ReindexDialogViewModel { IsConfirmed: true } vm)
                    return;

                await RunIndexingAsync((progress, token) =>
                    _markiratorService.ReindexPath(
                        new ReindexPath_Request(galleryId, galleryNode.Path, regex, progress, vm.Strategy),
                        token));
            }
            catch (OperationCanceledException)
            {
                // Some files are already indexed: update the tree to reflect the current database state
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
                return;
            }

            try
            {
                galleryNode.Children.Clear();
                await LoadDirectoriesAsync(galleryNode, galleryNode.Path);

                await RefreshSelectedNodeAsync();
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        private async Task RefreshSelectedNodeAsync()
        {
            if (SelectedGallery == null)
                return;

            SelectedGallery.Children.Clear();
            await LoadDirectoriesAsync(SelectedGallery, SelectedGallery.Path);
            LoadFilesForSelectedDirectoryNode();
        }

        [RelayCommand(CanExecute = nameof(CanExecuteAddAttribute))]
        private async Task AddAttributeAsync()
        {
            if (SelectedFile == null)
                return;

            try
            {
                var dialog = new AttributeEditorDialog(SelectedFile.Id);

                await ShowDialogAsync(dialog);

                if (dialog.DataContext is AttributeEditorDialogViewModel vm && vm.IsConfirmed)
                {
                    var @params = new CreateOrUpdateFileAttribute_Params(vm.AttributeId, vm.FileId, vm.Name, vm.Value);
                    await _markiratorService.CreateOrUpdateFileAttribute(@params);

                    await LoadAttributesForSelectedFile();
                    await RefreshTagsAsync();
                }
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        [RelayCommand(CanExecute = nameof(CanExecuteForAttribute))]
        private async Task EditAttributeAsync(FileAttributeViewModel? attribute)
        {
            if (attribute == null)
                return;

            try
            {
                var dialog = new AttributeEditorDialog(
                    attribute.FileInfoId,
                    attribute.Id,
                    attribute.Name,
                    attribute.Value);

                await ShowDialogAsync(dialog);

                if (dialog.DataContext is AttributeEditorDialogViewModel vm && vm.IsConfirmed)
                {
                    var @params = new CreateOrUpdateFileAttribute_Params(vm.AttributeId, vm.FileId, vm.Name, vm.Value);
                    await _markiratorService.CreateOrUpdateFileAttribute(@params);

                    await LoadAttributesForSelectedFile();

                    // Tag coverage has not changed: the file was already tagged,
                    // but the autocomplete dictionary may have gained a new value
                    await LoadAllTagsAsync();
                }
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        [RelayCommand(CanExecute = nameof(CanExecuteForAttribute))]
        private async Task DeleteAttributeAsync(FileAttributeViewModel? attribute)
        {
            if (attribute == null)
                return;

            try
            {
                var @params = new DeleteFileAttributesByIds_Params([attribute.Id]);
                await _markiratorService.DeleteFileAttributesByIds(@params);

                await LoadAttributesForSelectedFile();
                await RefreshTagsAsync();
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        [RelayCommand(CanExecute = nameof(CanExecuteDeleteSelectedFiles))]
        private async Task ClearSelectedFilesAttributesAsync()
        {
            var files = _selectedFiles.Where(f => f.IsIndexed).ToArray();
            if (files.Length == 0)
                return;

            try
            {
                var dialog = new Views.ConfirmDialog(
                    $"Clear all attributes from {files.Length} selected file(s)? Files will not be deleted.");
                await ShowDialogAsync(dialog);

                if (dialog.DataContext is not ConfirmDialogViewModel { IsConfirmed: true })
                    return;

                foreach (var file in files)
                {
                    var attributes = await _markiratorService.GetFileAttributes(new GetFileAttributes_Params(file.Id));
                    if (attributes.Length > 0)
                    {
                        await _markiratorService.DeleteFileAttributesByIds(
                            new DeleteFileAttributesByIds_Params(attributes.Select(a => a.Id).ToArray()));
                    }
                }

                await LoadAttributesForSelectedFile();
                await RefreshAttributeCountsAsync();
                await RefreshTagsAsync();
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        [RelayCommand(CanExecute = nameof(CanExecuteDeleteSelectedFiles))]
        private async Task DeleteSelectedFilesAsync()
        {
            if (_selectedFiles.Count == 0)
                return;

            try
            {
                var count = _selectedFiles.Count;
                var dialog = new Views.ConfirmDialog($"Delete {count} selected file(s) from index?");
                await ShowDialogAsync(dialog);

                if (dialog.DataContext is ConfirmDialogViewModel vm && vm.IsConfirmed)
                {
                    var ids = _selectedFiles.Select(f => f.Id).ToArray();
                    await _markiratorService.DeleteFilesByIds(new DeleteFilesByIds_Params(ids));
                    LoadFilesForSelectedDirectoryNode();
                }
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        /// <summary>
        /// Opens the file in the application associated with its type
        /// </summary>
        [RelayCommand]
        private async Task OpenFileAsync(FileInfoViewModel? file)
        {
            var filePath = file?.FilePath;
            if (string.IsNullOrWhiteSpace(filePath))
                return;

            try
            {
                if (!File.Exists(filePath))
                    throw new FileNotFoundException($"File not found: {filePath}", filePath);

                Process.Start(new ProcessStartInfo(filePath) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        /// <summary>
        /// Shows the file in File Explorer: opens its folder and selects the file
        /// </summary>
        [RelayCommand]
        private async Task ShowInExplorerAsync(FileInfoViewModel? file)
        {
            var filePath = file?.FilePath;
            if (string.IsNullOrWhiteSpace(filePath))
                return;

            try
            {
                if (File.Exists(filePath))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{filePath}\"") { UseShellExecute = true });
                    return;
                }

                // The file no longer exists: at least open the directory where it was indexed
                var directoryPath = Path.GetDirectoryName(filePath);
                if (string.IsNullOrWhiteSpace(directoryPath) || !Directory.Exists(directoryPath))
                    throw new FileNotFoundException($"File not found: {filePath}", filePath);

                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{directoryPath}\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        [RelayCommand(CanExecute = nameof(CanExecuteDeleteSelectedAttributes))]
        private async Task DeleteSelectedAttributesAsync()
        {
            if (_selectedAttributes.Count == 0)
                return;

            try
            {
                var count = _selectedAttributes.Count;
                var dialog = new Views.ConfirmDialog($"Delete {count} selected attribute(s)?");
                await ShowDialogAsync(dialog);

                if (dialog.DataContext is ConfirmDialogViewModel vm && vm.IsConfirmed)
                {
                    var ids = _selectedAttributes.Select(a => a.Id).ToArray();
                    var @params = new DeleteFileAttributesByIds_Params(ids);
                    await _markiratorService.DeleteFileAttributesByIds(@params);
                    await LoadAttributesForSelectedFile();
                    await RefreshTagsAsync();
                }
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        [RelayCommand(CanExecute = nameof(CanExecuteForGallery))]
        private async Task AutoTagAsync(GalleryNodeViewModel? galleryNode)
        {
            if (galleryNode == null)
                return;

            try
            {
                _autoTagDialogViewModel ??= new AutoTagDialogViewModel(_markiratorService, _configuration, _pathPicker);

                var targets = new Targets(
                    galleryNode.IsGallery ? [galleryNode.Id] : null,
                    !galleryNode.IsGallery ? [galleryNode.Id] : null,
                    null);

                _autoTagDialogViewModel.SetFiles(targets);

                var dialog = new Views.AutoTagDialog(_autoTagDialogViewModel);

                await ShowDialogAsync(dialog);

                if (_autoTagDialogViewModel.Error != null)
                    await ShowErrorDialogAsync(_autoTagDialogViewModel.Error);
                else if (_autoTagDialogViewModel.TaggingCompleted)
                {
                    await LoadAttributesForSelectedFile();
                    await RefreshAttributeCountsAsync();
                    await RefreshTagsAsync();
                }
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        [RelayCommand(CanExecute = nameof(CanExecuteForGallery))]
        private async Task YoloTagAsync(GalleryNodeViewModel? galleryNode)
        {
            if (galleryNode == null)
                return;

            try
            {
                _yoloTagDialogViewModel ??= new YoloTagDialogViewModel(_markiratorService, _configuration, _pathPicker);

                var targets = new Targets(
                    galleryNode.IsGallery ? [galleryNode.Id] : null,
                    !galleryNode.IsGallery ? [galleryNode.Id] : null,
                    null);

                _yoloTagDialogViewModel.SetFiles(targets);

                var dialog = new Views.YoloTagDialog(_yoloTagDialogViewModel);

                await ShowDialogAsync(dialog);

                if (_yoloTagDialogViewModel.Error != null)
                    await ShowErrorDialogAsync(_yoloTagDialogViewModel.Error);
                else if (_yoloTagDialogViewModel.TaggingCompleted)
                {
                    await LoadAttributesForSelectedFile();
                    await RefreshAttributeCountsAsync();
                    await RefreshTagsAsync();
                }
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        [RelayCommand(CanExecute = nameof(CanExecuteForGallery))]
        private async Task LlmDescribeAsync(GalleryNodeViewModel? galleryNode)
        {
            if (galleryNode == null)
                return;

            try
            {
                _llmDescribeDialogViewModel ??= new LlmDescribeDialogViewModel(_markiratorService, _configuration);

                var targets = new Targets(
                    galleryNode.IsGallery ? [galleryNode.Id] : null,
                    !galleryNode.IsGallery ? [galleryNode.Id] : null,
                    null);

                _llmDescribeDialogViewModel.SetFiles(targets);

                // The server may have stopped or started since the dialog was last opened
                await _llmDescribeDialogViewModel.RefreshQdrantStatusAsync();
                await _llmDescribeDialogViewModel.RefreshEmbeddingsStatusAsync();

                var dialog = new Views.LlmDescribeDialog(_llmDescribeDialogViewModel);

                await ShowDialogAsync(dialog);

                if (_llmDescribeDialogViewModel.Error != null)
                {
                    await ShowErrorDialogAsync(_llmDescribeDialogViewModel.Error);
                    return;
                }

                if (!_llmDescribeDialogViewModel.DescribingCompleted)
                    return;

                await LoadAttributesForSelectedFile();
                await RefreshAttributeCountsAsync();
                await RefreshTagsAsync();

                var result = _llmDescribeDialogViewModel.Result;
                if (result != null)
                {
                    var resultsDialog = new Views.ErrorDialog(result.Report);
                    await ShowDialogAsync(resultsDialog);
                }
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        private bool CanSearchByDescription()
        {
            return CanOpenFileSearch() && !string.IsNullOrWhiteSpace(SearchQuery);
        }

        private bool CanFilterByTags() => SelectedGallery != null && SelectedSet == null && !IsSearching && !string.IsNullOrWhiteSpace(SearchQuery);

        [RelayCommand(CanExecute = nameof(CanFilterByTags))]
        private async Task FilterByTagsAsync()
        {
            await ApplyFileSearchAsync(new FileSearchParameters(FileSearchType.Tags, Query: SearchQuery));
        }

        [RelayCommand(CanExecute = nameof(CanSearchByDescription))]
        private async Task SearchByDescriptionAsync()
        {
            await ApplyFileSearchAsync(new FileSearchParameters(
                FileSearchType.Description,
                Query: SearchQuery,
                ScoreThreshold: SearchScoreThreshold));
        }

        [RelayCommand]
        private void ClearSearch()
        {
            IsSearchMode = false;
            SearchStatus = string.Empty;
            SearchQuery = string.Empty;
            LoadFilesForSelectedDirectoryNode();
        }

        /// <summary>
        /// Displays search or filter results in the grid instead of the selected tree node's contents
        /// </summary>
        private async Task ShowResults(IEnumerable<FileInfoViewModel> results, string status, bool preserveGroups = false)
        {
            if (!preserveGroups)
                ClearImageGroups();
            IsSearchMode = true;

            Files.Clear();
            Attributes.Clear();
            SelectedFile = null;
            UpdateSelectedFiles([]);
            UpdateSelectedAttributes([]);

            var fileVms = results.ToArray();

            foreach (var vm in fileVms)
                Files.Add(vm);

            SearchStatus = status;

            await RefreshAttributeCountsAsync();
        }

        [RelayCommand(CanExecute = nameof(CanExecuteForGallery))]
        private async Task ImportToXnViewAsync(GalleryNodeViewModel? galleryNode)
        {
            if (galleryNode == null)
                return;

            try
            {
                var targets = new Targets(
                    galleryNode.IsGallery ? [galleryNode.Id] : null,
                    !galleryNode.IsGallery ? [galleryNode.Id] : null,
                    null);

                var description = galleryNode.IsGallery
                    ? $"Gallery: {galleryNode.Name}"
                    : $"Directory: {galleryNode.Name}";

                var vm = new ImportToXnViewDialogViewModel(_markiratorService, _configuration, targets, description)
                {
                    ShowError = ShowErrorDialogAsync
                };
                var dialog = new Views.ImportToXnViewDialog(vm);

                await ShowDialogAsync(dialog);

                if (vm.Result != null)
                {
                    var resultsDialog = new Views.ErrorDialog(vm.Result.Report);
                    await ShowDialogAsync(resultsDialog);
                }
            }
            catch (Exception ex)
            {
                await ShowErrorDialogAsync(ex);
            }
        }

        [RelayCommand]
        private async Task OpenSettingsAsync()
        {
            if (Dialogs.IsOpen)
                return;

            var vm = new SettingsDialogViewModel(_configuration, pathPicker: _pathPicker);
            await ShowDialogAsync(new SettingsDialog(vm));

            if (vm.IsConfirmed)
            {
                // Re-create cached dialog VMs so they load fresh config values next time
                _autoTagDialogViewModel = null;
                _yoloTagDialogViewModel = null;
                _llmDescribeDialogViewModel = null;
            }
        }

        private async Task ShowErrorDialogAsync(Exception ex)
        {
            var dialog = new Views.ErrorDialog(
                ex.Message, ex.ToString(), ex is Core.VectorStore.QdrantUnavailableException);
            await ShowDialogAsync(dialog);
        }
    }
}
