# Configuration

All settings are stored in a single `appsettings.json` next to the executable; the application edits the same file.

## `AutoTag` — WD14

| Key | Purpose |
|-----|---------|
| `ModelPath` / `TagsPath` | Paths to the ONNX model and tag CSV |
| `Threshold` | Confidence threshold (default: `0.35`) |
| `TopK` | Maximum tags per file (`30`) |

## `YoloTag`

| Key | Purpose |
|-----|---------|
| `ModelPath` | Path to the ONNX model |
| `Mode` | `Classification` (ImageNet-1k, 1000 classes) or `ObjectDetection` (COCO, 80 classes) |
| `Confidence` / `TopK` | Confidence threshold and tag limit |

## `Llm`

| Key | Purpose |
|-----|---------|
| `DescriptionModelUri` / `Name` / `ApiKey` / `TimeOutSec` | Vision model |
| `MaxRetries` | Number of request retries (default: `0`; see below) |
| `ImagePrompt` / `VideoPrompt` | Image and video prompts |
| `EmbeddModelUri` / `Name` / `ApiKey` / `TimeOutSec` | Embedding model |
| `EmbeddDocumentPrefix` / `EmbeddQueryPrefix` | Task prefixes for descriptions and queries (`search_document: ` / `search_query: `) |
| `EmbeddSchemaVersion` | Embedding schema version; points with a different version require reindexing |
| `QdrantUri` / `QdrantApiKey` / `QdrantCollectionName` | Qdrant connection (gRPC, `6334`) |
| `QdrantTextVectorSize` / `QdrantFaceVectorSize` | Vector dimensions (`768` / `512`) |
| `QdrantSearchLimit` | Maximum points per search request (`100`; without it, the client silently returns 10) |
| `QdrantExePath` | Local Qdrant server file or directory (empty: `qdrant\qdrant.exe` next to the executable) |
| `MaxImageWidth/Height`, `MaxVideoWidth/Height` | Resize before sending to the model (`768` / `512`) |
| `VideoSplitPercent` | Video frame extraction interval as a percentage of duration |
| `ImageExtensions` / `VideoExtensions` | Comma-separated extensions to process |
| `FFmpegPath` | Directory containing native FFmpeg libraries (empty: auto-detect) |

> The default `nomic-embed-text-v2-moe` model requires task
> prefixes: semantic search quality degrades without them. If the selected model
> does not require prefixes, leave `EmbeddDocumentPrefix` / `EmbeddQueryPrefix` empty.

> After changing the embedding model or prefixes, increment `EmbeddSchemaVersion` and
> reindex descriptions: old vectors belong to a different space and degrade search results.
> Reindexing does not call the vision model; descriptions and faces are read from the collection itself.

> The entire model response must complete within `DescriptionModelTimeOutSec`.
> `MaxRetries` defaults to `0` to avoid regenerating the same description after a timeout.

## `XnViewSettings`

| Key | Purpose |
|-----|---------|
| `DbFolder` | Directory containing `XnView.db` |
| `ImagesCatalogPath` | Root of the XnView image catalog |
| `BackupsFolder` | Backup directory (empty: `XnViewBackups\` next to the executable) |
| `BackupsToKeep` | Number of recent backups to retain (`5`; `0` keeps all) |

`DbFolder` and `ImagesCatalogPath` supply defaults for both transfer dialogs and
can be overridden for an individual operation. Import from XnView offers
`AddOnly` (default) or `AddAndUpdate` per operation; the strategy is not persisted.
Backup settings apply only to writing to XnView, not read-only import.
See [XnView transfer](xnview.md) for mapping, matching, and update semantics.
