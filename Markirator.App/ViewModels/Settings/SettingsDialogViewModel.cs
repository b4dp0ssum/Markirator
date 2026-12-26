using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.Services;
using Markirator.App.ViewModels.Dialogs;
using Markirator.Core;
using Microsoft.Extensions.Configuration;
using NLog;
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Markirator.App.ViewModels.Settings
{
    public partial class SettingsDialogViewModel : ViewModelBase, IDialogCloseSource
    {
        private static readonly Logger _log = LogManager.GetCurrentClassLogger();

        private readonly IConfigurationRoot _configuration;
        private readonly string _settingsPath;
        private readonly IPathPicker _pathPicker;

        // AutoTag (WD14)
        [ObservableProperty] private string _autoTagModelPath = string.Empty;
        [ObservableProperty] private string _autoTagTagsPath = string.Empty;
        [ObservableProperty] private float _autoTagThreshold;
        [ObservableProperty] private int _autoTagTopK;

        // YOLO
        [ObservableProperty] private string _yoloTagModelPath = string.Empty;
        [ObservableProperty] private string _yoloTagMode = "Classification";
        [ObservableProperty] private float _yoloTagConfidence;
        [ObservableProperty] private int _yoloTagTopK;

        // CLIP grouping
        [ObservableProperty] private string _clipGroupingModelPath = string.Empty;
        [ObservableProperty] private int _clipGroupingGroupCount;
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsClipFixedGroupCountVisible))]
        private bool _clipGroupingAutomatic;
        [ObservableProperty] private int _clipGroupingMinimumGroupSize;

        public bool IsClipFixedGroupCountVisible => !ClipGroupingAutomatic;

        // Perceptual hash grouping
        [ObservableProperty] private int _perceptualGroupingMaxDistance;

        // LLM: vision model
        [ObservableProperty] private string _llmDescriptionModelUri = string.Empty;
        [ObservableProperty] private string _llmDescriptionModelName = string.Empty;
        [ObservableProperty] private string _llmDescriptionModelApiKey = string.Empty;
        [ObservableProperty] private int _llmDescriptionModelTimeOutSec;
        [ObservableProperty] private int _llmMaxRetries;
        [ObservableProperty] private string _llmImagePrompt = string.Empty;
        [ObservableProperty] private string _llmVideoPrompt = string.Empty;

        // LLM: media processing
        [ObservableProperty] private int _llmMaxImageWidth;
        [ObservableProperty] private int _llmMaxImageHeight;
        [ObservableProperty] private int _llmMaxVideoWidth;
        [ObservableProperty] private int _llmMaxVideoHeight;
        [ObservableProperty] private double _llmVideoSplitPercent;
        [ObservableProperty] private string _llmImageExtensions = string.Empty;
        [ObservableProperty] private string _llmVideoExtensions = string.Empty;
        [ObservableProperty] private string _llmFFmpegPath = string.Empty;

        // LLM: embeddings and Qdrant
        [ObservableProperty] private string _llmEmbeddModelUri = string.Empty;
        [ObservableProperty] private string _llmEmbeddModelName = string.Empty;
        [ObservableProperty] private string _llmEmbeddModelApiKey = string.Empty;
        [ObservableProperty] private int _llmEmbeddModelTimeOutSec;
        [ObservableProperty] private string _llmEmbeddDocumentPrefix = string.Empty;
        [ObservableProperty] private string _llmEmbeddQueryPrefix = string.Empty;
        [ObservableProperty] private int _llmEmbeddSchemaVersion;
        [ObservableProperty] private string _llmQdrantUri = string.Empty;
        [ObservableProperty] private string _llmQdrantApiKey = string.Empty;
        [ObservableProperty] private string _llmQdrantCollectionName = string.Empty;
        [ObservableProperty] private int _llmQdrantTextVectorSize;
        [ObservableProperty] private int _llmQdrantFaceVectorSize;
        [ObservableProperty] private int _llmQdrantSearchLimit;
        [ObservableProperty] private string _llmQdrantExePath = string.Empty;

        // XnView
        [ObservableProperty] private string _xnViewDbFolder = string.Empty;
        [ObservableProperty] private string _xnViewImagesCatalogPath = string.Empty;
        [ObservableProperty] private string _xnViewBackupsFolder = string.Empty;
        [ObservableProperty] private int _xnViewBackupsToKeep;

        // Save error: displayed directly in the dialog next to the SAVE button
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasError))]
        private string? _errorMessage;

        public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

        public bool IsConfirmed { get; private set; }
        public event EventHandler? RequestClose;

        public IAsyncRelayCommand SaveCommand { get; }
        public IRelayCommand CancelCommand { get; }
        public IAsyncRelayCommand BrowseAutoTagModelPathCommand { get; }
        public IAsyncRelayCommand BrowseAutoTagTagsPathCommand { get; }
        public IAsyncRelayCommand BrowseYoloTagModelPathCommand { get; }
        public IAsyncRelayCommand BrowseClipGroupingModelPathCommand { get; }
        public IAsyncRelayCommand BrowseLlmFFmpegPathCommand { get; }
        public IAsyncRelayCommand BrowseLlmQdrantExePathCommand { get; }
        public IAsyncRelayCommand BrowseXnViewDbFolderCommand { get; }
        public IAsyncRelayCommand BrowseXnViewImagesCatalogPathCommand { get; }
        public IAsyncRelayCommand BrowseXnViewBackupsFolderCommand { get; }

        public SettingsDialogViewModel(IConfigurationRoot configuration, string? settingsPath = null,
            IPathPicker? pathPicker = null)
        {
            _configuration = configuration;
            _pathPicker = pathPicker ?? new PathPicker();
            _settingsPath = settingsPath ?? AppPaths.SettingsPath;
            LoadFromConfiguration();

            SaveCommand = new AsyncRelayCommand(SaveAsync);
            CancelCommand = new RelayCommand(Cancel);
            BrowseAutoTagModelPathCommand = new AsyncRelayCommand(BrowseAutoTagModelPathAsync);
            BrowseAutoTagTagsPathCommand = new AsyncRelayCommand(BrowseAutoTagTagsPathAsync);
            BrowseYoloTagModelPathCommand = new AsyncRelayCommand(BrowseYoloTagModelPathAsync);
            BrowseClipGroupingModelPathCommand = new AsyncRelayCommand(BrowseClipGroupingModelPathAsync);
            BrowseLlmFFmpegPathCommand = new AsyncRelayCommand(BrowseLlmFFmpegPathAsync);
            BrowseLlmQdrantExePathCommand = new AsyncRelayCommand(BrowseLlmQdrantExePathAsync);
            BrowseXnViewDbFolderCommand = new AsyncRelayCommand(BrowseXnViewDbFolderAsync);
            BrowseXnViewImagesCatalogPathCommand = new AsyncRelayCommand(BrowseXnViewImagesCatalogPathAsync);
            BrowseXnViewBackupsFolderCommand = new AsyncRelayCommand(BrowseXnViewBackupsFolderAsync);
        }

        private void LoadFromConfiguration()
        {
            AutoTagModelPath = _configuration["AutoTag:ModelPath"] ?? string.Empty;
            AutoTagTagsPath = _configuration["AutoTag:TagsPath"] ?? string.Empty;
            AutoTagThreshold = ParseFloat(_configuration["AutoTag:Threshold"], 0.35f);
            AutoTagTopK = ParseInt(_configuration["AutoTag:TopK"], 30);

            YoloTagModelPath = _configuration["YoloTag:ModelPath"] ?? string.Empty;
            YoloTagMode = _configuration["YoloTag:Mode"] ?? "Classification";
            YoloTagConfidence = ParseFloat(_configuration["YoloTag:Confidence"], 0.25f);
            YoloTagTopK = ParseInt(_configuration["YoloTag:TopK"], 20);

            ClipGroupingModelPath = _configuration["ClipGrouping:ModelPath"] ?? @"models\clip-vit-base-patch32\vision_model.onnx";
            ClipGroupingGroupCount = Math.Clamp(ParseInt(_configuration["ClipGrouping:GroupCount"], 10), 1, 200);
            ClipGroupingAutomatic = !bool.TryParse(_configuration["ClipGrouping:Automatic"], out var automatic) || automatic;
            ClipGroupingMinimumGroupSize = Math.Clamp(ParseInt(_configuration["ClipGrouping:MinimumGroupSize"], 5), 2, 10000);
            PerceptualGroupingMaxDistance = Math.Clamp(ParseInt(_configuration["PerceptualGrouping:MaxDistance"], 6), 0, 64);

            LlmDescriptionModelUri = _configuration["Llm:DescriptionModelUri"] ?? "http://localhost:1234/v1";
            LlmDescriptionModelName = _configuration["Llm:DescriptionModelName"] ?? string.Empty;
            LlmDescriptionModelApiKey = _configuration["Llm:DescriptionModelApiKey"] ?? string.Empty;
            LlmDescriptionModelTimeOutSec = ParseInt(_configuration["Llm:DescriptionModelTimeOutSec"], 300);
            LlmMaxRetries = ParseInt(_configuration["Llm:MaxRetries"], 0);
            LlmImagePrompt = _configuration["Llm:ImagePrompt"] ?? string.Empty;
            LlmVideoPrompt = _configuration["Llm:VideoPrompt"] ?? string.Empty;

            LlmMaxImageWidth = ParseInt(_configuration["Llm:MaxImageWidth"], 768);
            LlmMaxImageHeight = ParseInt(_configuration["Llm:MaxImageHeight"], 768);
            LlmMaxVideoWidth = ParseInt(_configuration["Llm:MaxVideoWidth"], 512);
            LlmMaxVideoHeight = ParseInt(_configuration["Llm:MaxVideoHeight"], 512);
            LlmVideoSplitPercent = ParseFloat(_configuration["Llm:VideoSplitPercent"], 2f);
            LlmImageExtensions = _configuration["Llm:ImageExtensions"] ?? string.Empty;
            LlmVideoExtensions = _configuration["Llm:VideoExtensions"] ?? string.Empty;
            LlmFFmpegPath = _configuration["Llm:FFmpegPath"] ?? string.Empty;

            LlmEmbeddModelUri = _configuration["Llm:EmbeddModelUri"] ?? "http://localhost:1234/v1";
            LlmEmbeddModelName = _configuration["Llm:EmbeddModelName"] ?? string.Empty;
            LlmEmbeddModelApiKey = _configuration["Llm:EmbeddModelApiKey"] ?? string.Empty;
            LlmEmbeddModelTimeOutSec = ParseInt(_configuration["Llm:EmbeddModelTimeOutSec"], 30);
            LlmEmbeddDocumentPrefix = _configuration["Llm:EmbeddDocumentPrefix"] ?? "search_document: ";
            LlmEmbeddQueryPrefix = _configuration["Llm:EmbeddQueryPrefix"] ?? "search_query: ";
            LlmEmbeddSchemaVersion = ParseInt(_configuration["Llm:EmbeddSchemaVersion"], 2);
            LlmQdrantUri = _configuration["Llm:QdrantUri"] ?? "http://localhost:6334";
            LlmQdrantApiKey = _configuration["Llm:QdrantApiKey"] ?? string.Empty;
            LlmQdrantCollectionName = _configuration["Llm:QdrantCollectionName"] ?? "markirator_descriptions";
            LlmQdrantTextVectorSize = ParseInt(_configuration["Llm:QdrantTextVectorSize"], 768);
            LlmQdrantFaceVectorSize = ParseInt(_configuration["Llm:QdrantFaceVectorSize"], 512);
            LlmQdrantSearchLimit = ParseInt(_configuration["Llm:QdrantSearchLimit"], 100);
            LlmQdrantExePath = _configuration["Llm:QdrantExePath"] ?? string.Empty;

            XnViewDbFolder = _configuration["XnViewSettings:DbFolder"] ?? string.Empty;
            XnViewImagesCatalogPath = _configuration["XnViewSettings:ImagesCatalogPath"] ?? string.Empty;
            XnViewBackupsFolder = _configuration["XnViewSettings:BackupsFolder"] ?? string.Empty;
            XnViewBackupsToKeep = ParseInt(_configuration["XnViewSettings:BackupsToKeep"], 5);
        }

        private async Task SaveAsync()
        {
            ErrorMessage = null;

            if (PerceptualGroupingMaxDistance is < 0 or > 64)
            {
                ErrorMessage = "Perceptual hash distance must be between 0 and 64.";
                return;
            }

            if (!ClipGroupingAutomatic && ClipGroupingGroupCount is < 1 or > 200)
            {
                ErrorMessage = "CLIP group count must be between 1 and 200.";
                return;
            }
            if (ClipGroupingAutomatic && ClipGroupingMinimumGroupSize is < 2 or > 10000)
            {
                ErrorMessage = "CLIP minimum group size must be between 2 and 10000.";
                return;
            }

            try
            {
                await WriteSettingsAsync();
            }
            catch (Exception ex)
            {
                // Saving settings can fail for many reasons, from directory permissions to
                // invalid JSON. Report errors so the user knows why clicking SAVE did not work.
                _log.Error(ex, "Failed to save settings to {0}", _settingsPath);
                ErrorMessage = $"Failed to save settings: {ex.Message}";
                return;
            }

            _configuration.Reload();

            IsConfirmed = true;
            RequestClose?.Invoke(this, EventArgs.Empty);
        }

        private async Task WriteSettingsAsync()
        {
            var doc = await ReadSettingsDocumentAsync();

            var autoTag = doc["AutoTag"]?.AsObject() ?? new JsonObject();
            autoTag["ModelPath"] = AutoTagModelPath;
            autoTag["TagsPath"] = AutoTagTagsPath;
            autoTag["Threshold"] = AutoTagThreshold;
            autoTag["TopK"] = AutoTagTopK;
            doc["AutoTag"] = autoTag;

            var yoloTag = doc["YoloTag"]?.AsObject() ?? new JsonObject();
            yoloTag["ModelPath"] = YoloTagModelPath;
            yoloTag["Mode"] = YoloTagMode;
            yoloTag["Confidence"] = YoloTagConfidence;
            yoloTag["TopK"] = YoloTagTopK;
            doc["YoloTag"] = yoloTag;

            var clipGrouping = doc["ClipGrouping"]?.AsObject() ?? new JsonObject();
            clipGrouping["ModelPath"] = ClipGroupingModelPath;
            clipGrouping["GroupCount"] = ClipGroupingGroupCount;
            clipGrouping["Automatic"] = ClipGroupingAutomatic;
            clipGrouping["MinimumGroupSize"] = ClipGroupingMinimumGroupSize;
            doc["ClipGrouping"] = clipGrouping;

            var perceptualGrouping = doc["PerceptualGrouping"]?.AsObject() ?? new JsonObject();
            perceptualGrouping["MaxDistance"] = PerceptualGroupingMaxDistance;
            doc["PerceptualGrouping"] = perceptualGrouping;

            var llm = doc["Llm"]?.AsObject() ?? new JsonObject();
            llm["DescriptionModelUri"] = LlmDescriptionModelUri;
            llm["DescriptionModelName"] = LlmDescriptionModelName;
            llm["DescriptionModelApiKey"] = LlmDescriptionModelApiKey;
            llm["DescriptionModelTimeOutSec"] = LlmDescriptionModelTimeOutSec;
            llm["MaxRetries"] = LlmMaxRetries;
            llm["ImagePrompt"] = LlmImagePrompt;
            llm["VideoPrompt"] = LlmVideoPrompt;
            llm["EmbeddModelUri"] = LlmEmbeddModelUri;
            llm["EmbeddModelName"] = LlmEmbeddModelName;
            llm["EmbeddModelApiKey"] = LlmEmbeddModelApiKey;
            llm["EmbeddModelTimeOutSec"] = LlmEmbeddModelTimeOutSec;
            llm["EmbeddDocumentPrefix"] = LlmEmbeddDocumentPrefix;
            llm["EmbeddQueryPrefix"] = LlmEmbeddQueryPrefix;
            llm["EmbeddSchemaVersion"] = LlmEmbeddSchemaVersion;
            llm["QdrantUri"] = LlmQdrantUri;
            llm["QdrantApiKey"] = LlmQdrantApiKey;
            llm["QdrantCollectionName"] = LlmQdrantCollectionName;
            llm["QdrantTextVectorSize"] = LlmQdrantTextVectorSize;
            llm["QdrantFaceVectorSize"] = LlmQdrantFaceVectorSize;
            llm["QdrantSearchLimit"] = LlmQdrantSearchLimit;
            llm["QdrantExePath"] = LlmQdrantExePath;
            llm["MaxImageWidth"] = LlmMaxImageWidth;
            llm["MaxImageHeight"] = LlmMaxImageHeight;
            llm["MaxVideoWidth"] = LlmMaxVideoWidth;
            llm["MaxVideoHeight"] = LlmMaxVideoHeight;
            llm["VideoSplitPercent"] = LlmVideoSplitPercent;
            llm["ImageExtensions"] = LlmImageExtensions;
            llm["VideoExtensions"] = LlmVideoExtensions;
            llm["FFmpegPath"] = LlmFFmpegPath;
            doc["Llm"] = llm;

            var xnView = doc["XnViewSettings"]?.AsObject() ?? new JsonObject();
            xnView["DbFolder"] = XnViewDbFolder;
            xnView["ImagesCatalogPath"] = XnViewImagesCatalogPath;
            xnView["BackupsFolder"] = XnViewBackupsFolder;
            xnView["BackupsToKeep"] = XnViewBackupsToKeep;
            doc["XnViewSettings"] = xnView;

            var options = new JsonSerializerOptions { WriteIndented = true };

            await File.WriteAllTextAsync(_settingsPath, doc.ToJsonString(options));
        }

        private void Cancel()
        {
            RequestClose?.Invoke(this, EventArgs.Empty);
        }

        // Edit the existing file instead of rewriting it from scratch to preserve keys
        // that are not exposed in this dialog.
        private async Task<JsonObject> ReadSettingsDocumentAsync()
        {
            if (!File.Exists(_settingsPath))
                return new JsonObject();

            var json = await File.ReadAllTextAsync(_settingsPath);
            return JsonNode.Parse(json) as JsonObject ?? new JsonObject();
        }

        private async Task BrowseAutoTagModelPathAsync()
        {
            var result = await _pathPicker.PickFileAsync("Select ONNX model file", "ONNX Model", ["*.onnx"]);
            if (result != null) AutoTagModelPath = result;
        }

        private async Task BrowseAutoTagTagsPathAsync()
        {
            var result = await _pathPicker.PickFileAsync("Select tags file", "CSV/TXT Files", ["*.csv", "*.txt"]);
            if (result != null) AutoTagTagsPath = result;
        }

        private async Task BrowseYoloTagModelPathAsync()
        {
            var result = await _pathPicker.PickFileAsync("Select YOLO ONNX model", "ONNX Model", ["*.onnx"]);
            if (result != null) YoloTagModelPath = result;
        }

        private async Task BrowseClipGroupingModelPathAsync()
        {
            var result = await _pathPicker.PickFileAsync(
                "Select CLIP ViT-B/32 vision_model.onnx", "CLIP ViT-B/32 vision encoder", ["*.onnx"]);
            if (result != null) ClipGroupingModelPath = result;
        }

        private async Task BrowseLlmFFmpegPathAsync()
        {
            var result = await _pathPicker.PickFolderAsync("Select FFmpeg Binaries Folder");
            if (result != null) LlmFFmpegPath = result;
        }

        private async Task BrowseLlmQdrantExePathAsync()
        {
            var result = await _pathPicker.PickFileAsync("Select Qdrant server executable", "Qdrant Server", ["*.exe"]);
            if (result != null) LlmQdrantExePath = result;
        }

        private async Task BrowseXnViewDbFolderAsync()
        {
            var result = await _pathPicker.PickFolderAsync("Select XnView DB Folder");
            if (result != null) XnViewDbFolder = result;
        }

        private async Task BrowseXnViewImagesCatalogPathAsync()
        {
            var result = await _pathPicker.PickFolderAsync("Select Images Catalog Folder");
            if (result != null) XnViewImagesCatalogPath = result;
        }

        private async Task BrowseXnViewBackupsFolderAsync()
        {
            var result = await _pathPicker.PickFolderAsync("Select XnView Backups Folder");
            if (result != null) XnViewBackupsFolder = result;
        }

        private static float ParseFloat(string? value, float fallback) =>
            float.TryParse(value, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var result) ? result : fallback;

        private static int ParseInt(string? value, int fallback) =>
            int.TryParse(value, out var result) ? result : fallback;
    }
}
