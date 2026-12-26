using Markirator.App.ViewModels.Search;
using Markirator.App.Views;

namespace Markirator.ScreenshotTests;

internal sealed record DialogScreenshotCase(
    string Name,
    Type DialogType,
    string ExpectedText,
    Func<DemoDialogs, OverlayDialog> Create,
    string? SettingsTab = null,
    bool IsProcessing = false);

internal static class DialogScreenshotCases
{
    public static IReadOnlyList<DialogScreenshotCase> All { get; } =
    [
        Case("gallery-editor", "Root Path", demo => demo.CreateGalleryEditor()),
        Case("attribute-editor", "Value", demo => demo.CreateAttributeEditor()),
        Case("add-attributes", "Name", demo => demo.CreateAddAttributes()),
        Case("set-editor", "Name", demo => demo.CreateSetEditor()),
        Case("select-set", "Portfolio / Landscapes / Mountains / Alps", demo => demo.CreateSelectSet()),
        Case("file-search-description", "Description", demo => demo.CreateSearch(FileSearchType.Description)),
        Case("file-search-tags", "Expression", demo => demo.CreateSearch(FileSearchType.Tags)),
        Case("file-search-face", "Reference photo", demo => demo.CreateSearch(FileSearchType.Face)),
        Case("auto-tag", "Threshold", demo => demo.CreateAutoTag()),
        Case("auto-tag-processing", "Threshold", demo => demo.CreateAutoTag(processing: true), isProcessing: true),
        Case("yolo-tag", "Confidence", demo => demo.CreateYolo()),
        Case("yolo-tag-processing", "Confidence", demo => demo.CreateYolo(processing: true), isProcessing: true),
        Case("clip-grouping", "Minimum group size", demo => demo.CreateClip()),
        Case("clip-grouping-fixed", "Groups", demo => demo.CreateClip(automatic: false)),
        Case("clip-grouping-processing", "Encoding images: 44%", demo => demo.CreateClip(processing: true), isProcessing: true),
        Case("perceptual-grouping", "Max. hash distance", demo => demo.CreatePerceptualGrouping()),
        Case("perceptual-grouping-processing", "Hashing images: 44%", demo => demo.CreatePerceptualGrouping(processing: true), isProcessing: true),
        Case("llm-describe", "Up to date", demo => demo.CreateLlm()),
        Case("llm-describe-processing", "7 / 18", demo => demo.CreateLlm("processing"), isProcessing: true),
        Case("llm-describe-reindexing", "Reindexing descriptions...", demo => demo.CreateLlm("reindexing"), isProcessing: true),
        Case("llm-describe-qdrant-starting", "Starting local Qdrant...", demo => demo.CreateLlm("starting")),
        Case("import-to-xnview", "Database Folder", demo => demo.CreateImport()),
        Case("import-to-xnview-processing", "Database Folder", demo => demo.CreateImport(processing: true), isProcessing: true),
        Case("import-from-xnview", "Strategy", demo => demo.CreateImportFrom()),
        Case("import-from-xnview-processing", "Strategy", demo => demo.CreateImportFrom(processing: true), isProcessing: true),
        Case("reindex-soft", "Strategy", demo => demo.CreateReindex()),
        Case("reindex-hard", "Strategy", demo => demo.CreateReindex(hard: true)),
        Case("restore", "Choose the source file...", demo => demo.CreateRestore()),
        Case("processing-results", "Processed 18 files.", demo => demo.CreateResults()),
        Case("tagging-hotkeys", "Tag name", demo => demo.CreateHotkeys()),
        Case("confirm", "Delete the gallery from the index? Original files will not be deleted.",
            _ => new ConfirmDialog("Delete the gallery from the index? Original files will not be deleted.")),
        Case("error", "STACK TRACE", _ => new ErrorDialog(
            "The image could not be opened.",
            "System.IO.IOException: Demo image is unavailable.\n   at Markirator.Preview.LoadImage()")),
        Case("warning", "Qdrant is not running. Start the local server before using semantic search.", _ => new ErrorDialog(
            "Qdrant is not running. Start the local server before using semantic search.",
            details: string.Empty,
            isWarning: true)),
        Settings("settings-wd14", "WD14 AutoTag", "ONNX File"),
        Settings("settings-yolo", "YOLO AutoTag", "Confidence"),
        Settings("settings-clip", "CLIP Grouping", "Min. Group Size"),
        Settings("settings-similar-copies", "Similar Copies", "Hash Distance"),
        Settings("settings-llm-describe", "LLM Describe", "Image Prompt"),
        Settings("settings-llm-media", "LLM Media", "Max Image Size"),
        Settings("settings-vector-search", "Vector Search", "Embed Endpoint"),
        Settings("settings-xnview", "XnView", "Backups To Keep")
    ];

    private static DialogScreenshotCase Case<TDialog>(
        string name,
        string expectedText,
        Func<DemoDialogs, TDialog> create,
        bool isProcessing = false)
        where TDialog : OverlayDialog
    {
        return new DialogScreenshotCase(name, typeof(TDialog), expectedText, demo => create(demo), IsProcessing: isProcessing);
    }

    private static DialogScreenshotCase Settings(string name, string tab, string expectedText)
    {
        return new DialogScreenshotCase(name, typeof(SettingsDialog), expectedText, demo => demo.CreateSettings(), SettingsTab: tab);
    }
}
