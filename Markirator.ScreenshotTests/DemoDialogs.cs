using Markirator.App.Services;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.ImageGrouping;
using Markirator.App.ViewModels.Search;
using Markirator.App.ViewModels.Sets;
using Markirator.App.ViewModels.Settings;
using Markirator.App.ViewModels.Tagging;
using Markirator.App.Views;
using Markirator.Core;
using Markirator.Core.Reports;
using Markirator.Core.UseCases.Complex.FindRestoreMatches;
using Markirator.Core.UseCases.Complex.ReindexPath;
using Markirator.Core.UseCases.Tools.Targets;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace Markirator.ScreenshotTests;

internal sealed class DemoDialogs : IDisposable
{
    private readonly string _directory = Path.Combine(
        AppContext.BaseDirectory, "dialog-data", Guid.NewGuid().ToString("N"));
    private readonly DemoGallery _gallery;

    public IMarkiratorService Service { get; } = Substitute.For<IMarkiratorService>();
    public IPathPicker PathPicker { get; } = Substitute.For<IPathPicker>();
    public ConfigurationRoot Configuration { get; }
    public string SettingsPath => Path.Combine(_directory, "appsettings.json");

    private GalleryNodeViewModel Gallery => _gallery.ViewModel.Galleries.Single();
    private Targets Targets => new([Gallery.Id], null, null);

    public DemoDialogs(DemoGallery gallery)
    {
        _gallery = gallery;
        Directory.CreateDirectory(_directory);
        Configuration = (ConfigurationRoot)new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AutoTag:ModelPath"] = @"models\wd14\model.onnx",
                ["AutoTag:TagsPath"] = @"models\wd14\selected_tags.csv",
                ["AutoTag:Threshold"] = "0.35",
                ["AutoTag:TopK"] = "30",
                ["YoloTag:ModelPath"] = @"models\yolo26-cls.onnx",
                ["YoloTag:Confidence"] = "0.25",
                ["YoloTag:TopK"] = "20",
                ["ClipGrouping:ModelPath"] = @"models\clip-vit-base-patch32\vision_model.onnx",
                ["Llm:DescriptionModelUri"] = "http://localhost:1234/v1",
                ["Llm:DescriptionModelName"] = "qwen2.5-vl-7b",
                ["Llm:EmbeddModelName"] = "nomic-embed-text-v1.5",
                ["Llm:ImagePrompt"] = "Describe the main subjects, setting, colours and composition.",
                ["Llm:VideoPrompt"] = "Describe the scene and actions shown in these video frames.",
                ["Llm:ImageExtensions"] = ".jpg, .jpeg, .png, .webp",
                ["Llm:VideoExtensions"] = ".mp4, .mkv, .webm",
                ["Llm:FFmpegPath"] = @"tools\ffmpeg",
                ["Llm:QdrantExePath"] = @"qdrant\qdrant.exe",
                ["XnViewSettings:DbFolder"] = @"C:\XnView",
                ["XnViewSettings:ImagesCatalogPath"] = @"C:\Photos",
                ["XnViewSettings:BackupsFolder"] = @"backups\XnView"
            })
            .Build();
    }

    public GalleryEditorDialog CreateGalleryEditor()
    {
        return new GalleryEditorDialog(
            id: Gallery.Id,
            name: "Photo Library",
            regex: @"\.(jpg|jpeg|png|webp)$",
            rootPath: @"C:\Photos\Library",
            pathPicker: PathPicker);
    }

    public AttributeEditorDialog CreateAttributeEditor()
    {
        return new AttributeEditorDialog(
            fileId: _gallery.ViewModel.Files[0].Id,
            attributeId: Guid.NewGuid(),
            name: "Tag",
            value: "landscape");
    }

    public AddAttributesDialog CreateAddAttributes()
    {
        var viewModel = new AddAttributesDialogViewModel(fileCount: 18);
        viewModel.Attributes.Clear();
        viewModel.Attributes.Add(new AttributeInputViewModel { Name = "Tag", Value = "landscape" });
        viewModel.Attributes.Add(new AttributeInputViewModel { Name = "Tag", Value = "mountains" });
        viewModel.Attributes.Add(new AttributeInputViewModel { Name = "UserRate", Value = "5" });

        return new AddAttributesDialog(viewModel);
    }

    public SetEditorDialog CreateSetEditor()
    {
        return new SetEditorDialog(title: "Rename set", name: "Landscapes");
    }

    public SelectSetDialog CreateSelectSet()
    {
        var dialog = new SelectSetDialog(_gallery.ViewModel.Sets);
        var viewModel = (SelectSetDialogViewModel)dialog.DataContext!;
        viewModel.SelectedSet = viewModel.Sets.Single(set => set.Name == "Alps");

        return dialog;
    }

    public FileSearchDialog CreateSearch(FileSearchType type)
    {
        var parameters = new FileSearchParameters(
            Type: type,
            Query: type == FileSearchType.Tags
                ? "(landscape OR mountains) AND @UserRate = 5"
                : "An alpine lake beneath sunlit mountain peaks",
            ScoreThreshold: 0.35f,
            ImagePath: type == FileSearchType.Face ? @"C:\Photos\reference-face.jpg" : string.Empty);
        var viewModel = new FileSearchDialogViewModel(
            parameters,
            canFilterByTags: true,
            scope: @"C:\Photos\Library",
            allTags: ["landscape", "mountains", "lake", "sunset"],
            pathPicker: PathPicker);

        return new FileSearchDialog(viewModel);
    }

    public SettingsDialog CreateSettings()
    {
        return new SettingsDialog(new SettingsDialogViewModel(
            Configuration,
            settingsPath: SettingsPath,
            pathPicker: PathPicker));
    }

    public TaggingHotkeysDialog CreateHotkeys()
    {
        var viewModel = new TaggingHotkeysDialogViewModel(Configuration, settingsPath: SettingsPath);
        viewModel.Hotkeys.Clear();
        viewModel.Hotkeys.Add(new TaggingHotkeyRowViewModel
        {
            Gesture = "Ctrl+L",
            Name = "Tag",
            Value = "landscape"
        });
        viewModel.Hotkeys.Add(new TaggingHotkeyRowViewModel
        {
            Gesture = "Ctrl+M",
            Name = "Tag",
            Value = "mountains"
        });
        viewModel.Hotkeys.Add(new TaggingHotkeyRowViewModel
        {
            Gesture = "Alt+F",
            Name = "Collection",
            Value = "Favorites"
        });

        return new TaggingHotkeysDialog(viewModel);
    }

    public AutoTagDialog CreateAutoTag(bool processing = false)
    {
        var viewModel = new AutoTagDialogViewModel(Service, Configuration, PathPicker)
        {
            ModelPath = @"models\wd14\model.onnx",
            TagsPath = @"models\wd14\selected_tags.csv",
            Progress = processing ? 40 : 0,
            ProcessedFiles = processing ? 7 : 0,
            IsRunning = processing
        };
        viewModel.SetFiles(Targets);

        return new AutoTagDialog(viewModel);
    }

    public YoloTagDialog CreateYolo(bool processing = false)
    {
        var viewModel = new YoloTagDialogViewModel(Service, Configuration, PathPicker)
        {
            ModelPath = @"models\yolo26-cls.onnx",
            Progress = processing ? 40 : 0,
            ProcessedFiles = processing ? 7 : 0,
            IsRunning = processing
        };
        viewModel.SetFiles(Targets);

        return new YoloTagDialog(viewModel);
    }

    public ClipGroupingDialog CreateClip(bool automatic = true, bool processing = false)
    {
        var viewModel = new ClipGroupingDialogViewModel(Service, Configuration, Gallery, PathPicker)
        {
            ModelPath = @"models\clip-vit-base-patch32\vision_model.onnx",
            Automatic = automatic,
            GroupCount = 6,
            Progress = processing ? 40 : 0,
            Status = processing ? "Encoding images: 44%" : string.Empty,
            IsRunning = processing
        };

        return new ClipGroupingDialog(viewModel);
    }

    public PerceptualGroupingDialog CreatePerceptualGrouping(bool processing = false)
    {
        var viewModel = new PerceptualGroupingDialogViewModel(Service, Configuration, Gallery)
        {
            Progress = processing ? 40 : 0,
            Status = processing ? "Hashing images: 44%" : string.Empty,
            IsRunning = processing
        };

        return new PerceptualGroupingDialog(viewModel);
    }

    public LlmDescribeDialog CreateLlm(string state = "ready")
    {
        var viewModel = new LlmDescribeDialogViewModel(Service, Configuration)
        {
            IsQdrantRunning = state != "starting",
            QdrantStatus = state == "starting" ? "Starting local Qdrant..." : "Running — localhost:6334",
            EmbeddingsStatus = state == "reindexing" ? "Reindexing descriptions..." : "Up to date",
            TotalFiles = 18,
            ProcessedFiles = state == "processing" ? 7 : 0,
            Progress = state == "processing" ? 40 : 0,
            IsRunning = state == "processing",
            IsReindexing = state == "reindexing",
            IsQdrantStarting = state == "starting",
            OutdatedDescriptions = state == "reindexing" ? 12 : 0
        };
        viewModel.SetFiles(Targets);

        return new LlmDescribeDialog(viewModel);
    }

    public ImportToXnViewDialog CreateImport(bool processing = false)
    {
        var viewModel = new ImportToXnViewDialogViewModel(
            Service,
            Configuration,
            Targets,
            targetDescription: "Photo Library — 18 files")
        {
            IsRunning = processing
        };

        return new ImportToXnViewDialog(viewModel);
    }

    public ImportFromXnViewDialog CreateImportFrom(bool processing = false)
    {
        var viewModel = new ImportFromXnViewDialogViewModel(
            Service,
            Configuration,
            Targets,
            targetDescription: "Photo Library")
        {
            IsRunning = processing
        };

        return new ImportFromXnViewDialog(viewModel);
    }

    public ReindexDialog CreateReindex(bool hard = false)
    {
        var dialog = new ReindexDialog();
        ((ReindexDialogViewModel)dialog.DataContext!).Strategy = hard ? ReindexStrategy.Hard : ReindexStrategy.Soft;

        return dialog;
    }

    public RestoreDialog CreateRestore()
    {
        var dialog = new RestoreDialog(
            Service,
            Targets,
            [new RestoreScope { Label = "All galleries" }, new RestoreScope(Gallery.Id) { Label = "Photo Library" }]);
        var viewModel = (RestoreDialogViewModel)dialog.DataContext!;
        var firstSource = new RestoreCandidate(
            Guid.NewGuid(), @"C:\Archive\alpine-lake.png", "Archive", 8,
            "UserRate = 5; Tag = landscape; Tag = mountains; Tag = lake");
        var secondSource = new RestoreCandidate(
            Guid.NewGuid(), @"C:\Backup\alpine-lake.png", "Backup", 5,
            "UserRate = 4; Tag = landscape");
        viewModel.Matches.Add(new RestoreMatchViewModel(new RestoreMatch(
            Guid.NewGuid(), @"C:\Photos\Library\alpine-lake.png", [firstSource])));
        viewModel.Matches.Add(new RestoreMatchViewModel(new RestoreMatch(
            Guid.NewGuid(), @"C:\Photos\Library\autumn-forest.jpg", [firstSource, secondSource])));
        viewModel.Matches.Add(new RestoreMatchViewModel(new RestoreMatch(
            Guid.NewGuid(), @"C:\Photos\Library\blue-hour.jpg", [])));
        viewModel.HasResults = true;
        viewModel.Status = "3 file(s); 2 with matches; 1 requires a source choice. Select a source or check Skip.";

        return dialog;
    }

    public ErrorDialog CreateResults()
    {
        var report = new Report(
        [
            new ReportRecord(ReportLevel.Info, "Gallery: Photo Library"),
            new ReportRecord(ReportLevel.Info, "Processed 18 files."),
            new ReportRecord(ReportLevel.Info, "Added 126 attributes; kept existing annotations."),
            new ReportRecord(ReportLevel.Warning, "1 file was unavailable and skipped."),
            new ReportRecord(ReportLevel.Info, "Processing complete.")
        ]);

        return new ErrorDialog(report);
    }

    public static void ResetProcessing(OverlayDialog dialog)
    {
        // Synthetic progress has no task to stop; reset it before closing the real overlay.
        switch (dialog.DataContext)
        {
            case AutoTagDialogViewModel viewModel:
                viewModel.IsRunning = false;
                break;
            case YoloTagDialogViewModel viewModel:
                viewModel.IsRunning = false;
                break;
            case ClipGroupingDialogViewModel viewModel:
                viewModel.IsRunning = false;
                break;
            case PerceptualGroupingDialogViewModel viewModel:
                viewModel.IsRunning = false;
                break;
            case LlmDescribeDialogViewModel viewModel:
                viewModel.IsRunning = false;
                viewModel.IsReindexing = false;
                viewModel.IsQdrantStarting = false;
                break;
            case ImportToXnViewDialogViewModel viewModel:
                viewModel.IsRunning = false;
                break;
            case ImportFromXnViewDialogViewModel viewModel:
                viewModel.IsRunning = false;
                break;
        }
    }

    public void Dispose()
    {
        Configuration.Dispose();
        Directory.Delete(_directory, recursive: true);
    }
}
