namespace Markirator.Core.Llm.Settings;

/// <summary>
/// Settings for the LLM file description subsystem.
/// Read from the "Llm" configuration section on each access,
/// so changes from the settings dialog take effect without restarting.
/// </summary>
internal interface ILlmSettings
{
    // --- Vision ("description") model ---

    /// <summary>
    /// Address of the vision model's OpenAI-compatible API (for example, LM Studio)
    /// </summary>
    string DescriptionModelUri { get; }

    string DescriptionModelName { get; }

    string DescriptionModelApiKey { get; }

    /// <summary>
    /// Timeout for a single request attempt. The response is not streamed, so all inference
    /// must complete within this time.
    /// </summary>
    double DescriptionModelTimeOutSec { get; }

    /// <summary>
    /// Number of retries for a model request after an error or timeout.
    /// Retrying long inference only doubles the load, so the default is 0.
    /// </summary>
    int MaxRetries { get; }

    /// <summary>
    /// Prompt for describing a single image
    /// </summary>
    string ImagePrompt { get; }

    /// <summary>
    /// Prompt for describing a video (a set of frames)
    /// </summary>
    string VideoPrompt { get; }

    // --- Embedding model ---

    string EmbeddModelUri { get; }

    string EmbeddModelName { get; }

    string EmbeddModelApiKey { get; }

    double EmbeddModelTimeOutSec { get; }

    /// <summary>
    /// Task prefix prepended to the indexed description
    /// ("search_document: " for Nomic). Empty if the model expects no prefixes.
    /// </summary>
    string EmbeddDocumentPrefix { get; }

    /// <summary>
    /// Task prefix prepended to the search query
    /// ("search_query: " for Nomic). Empty if the model expects no prefixes.
    /// </summary>
    string EmbeddQueryPrefix { get; }

    /// <summary>
    /// Embedding schema version. Points stored with another version were calculated differently
    /// (different prefix or model) and cannot be compared with new ones: they must be reindexed.
    /// </summary>
    int EmbeddSchemaVersion { get; }

    // --- Qdrant ---

    Uri QdrantUri { get; }

    string QdrantApiKey { get; }

    string QdrantCollectionName { get; }

    ulong QdrantTextVectorSize { get; }

    ulong QdrantFaceVectorSize { get; }

    /// <summary>
    /// Maximum number of points Qdrant returns per search request.
    /// Without an explicit value, the client uses its default of 10 and silently truncates results.
    /// </summary>
    ulong QdrantSearchLimit { get; }

    /// <summary>
    /// Path to the local Qdrant server (qdrant.exe or its containing directory).
    /// If empty, search the application directory (qdrant\ subdirectory).
    /// </summary>
    string QdrantExePath { get; }

    // --- Media processing ---

    int MaxImageWidth { get; }

    int MaxImageHeight { get; }

    int MaxVideoWidth { get; }

    int MaxVideoHeight { get; }

    /// <summary>
    /// Percentage of video frames (0; 100] sent to the model
    /// </summary>
    double VideoSplitPercent { get; }

    /// <summary>
    /// File extensions processed as images
    /// </summary>
    string[] ImageExtensions { get; }

    /// <summary>
    /// File extensions processed as videos
    /// </summary>
    string[] VideoExtensions { get; }

    /// <summary>
    /// Path to the directory containing native FFmpeg libraries.
    /// If empty, use the application directory.
    /// </summary>
    string FFmpegPath { get; }
}
