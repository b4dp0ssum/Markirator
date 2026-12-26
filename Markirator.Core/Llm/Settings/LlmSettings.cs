using Microsoft.Extensions.Configuration;
using System.Globalization;

namespace Markirator.Core.Llm.Settings;

internal class LlmSettings(IConfigurationRoot config) : ILlmSettings
{
    private const string SectionName = "Llm";

    private static readonly string[] DefaultImageExtensions =
        [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp"];

    private static readonly string[] DefaultVideoExtensions = [".mp4"];

    /// <summary>
    /// The description is the only input for semantic search, so the model is asked
    /// to list searchable details: objects, setting, clothing, colors, and mood.
    /// A single phrase like "a man outdoors" provides too little for search.
    /// </summary>
    private const string DefaultImagePrompt =
        "Describe this image in Russian in 2-3 sentences so that it can later be found by a text search. "
      + "Cover the main subject and what is happening, notable objects, the setting and location, "
      + "clothing and dominant colours, time of day, and the overall mood or style. "
      + "Output only the description itself, with no preamble, no reasoning and no formatting.";

    private const string DefaultVideoPrompt =
        "These images are sequential frames from a single video, arranged in chronological order. "
      + "Describe in Russian what happens as ONE continuous action in 2-3 sentences, "
      + "so that it can later be found by a text search. "
      + "Cover the main subject and the progression of events, notable objects, the setting and location, "
      + "clothing and dominant colours, and the overall mood or style. "
      + "Describe the video as a whole, not individual frames. "
      + "Output only the description itself, with no preamble, no reasoning and no formatting.";

    public string DescriptionModelUri => Get(nameof(DescriptionModelUri)) ?? "http://localhost:1234/v1";
    public string DescriptionModelName => Get(nameof(DescriptionModelName)) ?? string.Empty;
    public string DescriptionModelApiKey => Get(nameof(DescriptionModelApiKey)) ?? string.Empty;
    public double DescriptionModelTimeOutSec => GetDouble(nameof(DescriptionModelTimeOutSec), 300);
    public int MaxRetries => Math.Max(0, GetInt(nameof(MaxRetries), 0));

    public string ImagePrompt => Get(nameof(ImagePrompt)) ?? DefaultImagePrompt;

    public string VideoPrompt => Get(nameof(VideoPrompt)) ?? DefaultVideoPrompt;

    public string EmbeddModelUri => Get(nameof(EmbeddModelUri)) ?? "http://localhost:1234/v1";
    public string EmbeddModelName => Get(nameof(EmbeddModelName)) ?? string.Empty;
    public string EmbeddModelApiKey => Get(nameof(EmbeddModelApiKey)) ?? string.Empty;
    public double EmbeddModelTimeOutSec => GetDouble(nameof(EmbeddModelTimeOutSec), 30);

    // The default model is nomic-embed-text-v2-moe, which is trained only with these prefixes
    public string EmbeddDocumentPrefix => Get(nameof(EmbeddDocumentPrefix)) ?? "search_document: ";
    public string EmbeddQueryPrefix => Get(nameof(EmbeddQueryPrefix)) ?? "search_query: ";
    public int EmbeddSchemaVersion => GetInt(nameof(EmbeddSchemaVersion), 2);

    public Uri QdrantUri => Uri.TryCreate(Get(nameof(QdrantUri)), UriKind.Absolute, out var uri)
        ? uri
        : new Uri("http://localhost:6334");

    public string QdrantApiKey => Get(nameof(QdrantApiKey)) ?? string.Empty;
    public string QdrantCollectionName => Get(nameof(QdrantCollectionName)) ?? "markirator_descriptions";
    public ulong QdrantTextVectorSize => (ulong)GetInt(nameof(QdrantTextVectorSize), 768);
    public ulong QdrantFaceVectorSize => (ulong)GetInt(nameof(QdrantFaceVectorSize), 512);
    public ulong QdrantSearchLimit => (ulong)Math.Max(1, GetInt(nameof(QdrantSearchLimit), 100));
    public string QdrantExePath => Get(nameof(QdrantExePath)) ?? string.Empty;

    public int MaxImageWidth => GetInt(nameof(MaxImageWidth), 768);
    public int MaxImageHeight => GetInt(nameof(MaxImageHeight), 768);
    public int MaxVideoWidth => GetInt(nameof(MaxVideoWidth), 512);
    public int MaxVideoHeight => GetInt(nameof(MaxVideoHeight), 512);
    public double VideoSplitPercent => GetDouble(nameof(VideoSplitPercent), 2);

    public string[] ImageExtensions => GetExtensions(nameof(ImageExtensions), DefaultImageExtensions);
    public string[] VideoExtensions => GetExtensions(nameof(VideoExtensions), DefaultVideoExtensions);

    public string FFmpegPath => Get(nameof(FFmpegPath)) ?? string.Empty;

    private string? Get(string key)
    {
        var value = config.GetSection(SectionName)[key];
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private int GetInt(string key, int fallback) =>
        int.TryParse(Get(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result)
            ? result
            : fallback;

    private double GetDouble(string key, double fallback) =>
        double.TryParse(Get(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var result)
            ? result
            : fallback;

    /// <summary>
    /// Extensions can be specified as a comma-separated string (".jpg, .png") or a JSON array
    /// </summary>
    private string[] GetExtensions(string key, string[] fallback)
    {
        var section = config.GetSection(SectionName).GetSection(key);

        var asArray = section.GetChildren()
            .Select(x => x.Value)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(Normalize!)
            .ToArray();

        if (asArray.Length > 0)
            return asArray;

        var asString = section.Value;
        if (string.IsNullOrWhiteSpace(asString))
            return fallback;

        var parsed = asString
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Normalize)
            .ToArray();

        return parsed.Length > 0 ? parsed : fallback;
    }

    private static string Normalize(string extension)
    {
        var trimmed = extension.Trim();
        return trimmed.StartsWith('.') ? trimmed.ToLowerInvariant() : $".{trimmed.ToLowerInvariant()}";
    }
}
