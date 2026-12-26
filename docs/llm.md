# LLM, Embeddings, and Qdrant

A vision model accessed through an OpenAI-compatible API describes an image or a set of
video frames. The description is saved as an `LLM_Description` attribute and in Qdrant alongside
a text vector and face embeddings.

Service setup: [external services](external-services.md).
Configuration keys and steps to take when changing models:
[configuration — Llm](configuration.md#llm).
General conventions: [architecture](architecture.md).

## Components

All paths in the table are relative to `Markirator.Core/`.

| Component | Location | Role |
|-----------|----------|------|
| `ILlmSettings` | `Llm/Settings/` | Live reading of the `Llm` section from `IConfigurationRoot` |
| `ILlmDescriber` | `Inference/LlmModels/` | Request a description of an image / set of frames |
| `IEmbeddingGenerator` | `Inference/LlmModels/` | Text embeddings for semantic search |
| `EmbeddingText` | `Inference/LlmModels/` | Task prefix and L2 vector normalization |
| `IFaceRecognizer` | `Inference/Faces/` | FaceONNX: face detection and embeddings (singleton, approximately 177 MB of models embedded in the DLL) |
| `IVideoFrameExtractor` | `Media/` | FFMediaToolkit: video frame extraction |
| `IDescriptionVectorStore` | `VectorStore/` | Qdrant: `text-vector` + `face-vector` named vectors |
| `IMediaDescriptionBuilder` | `UseCases/Tools/MediaDescription/` | File type → frames/resize → description + faces |
| `IDescriptionCleaner` | `UseCases/Tools/DescriptionCleanup/` | Remove points when files are deleted; Qdrant unavailability is only logged |
| `IQdrantServer` | `VectorStore/` | Local Qdrant status and startup |

UseCases:

- `GenerateDescriptionsLlm` — description in a SQLite attribute and Qdrant;
- `SearchByDescription`, `SearchByFace` — search;
- `CountOutdatedDescriptions`, `ReindexDescriptions` — text index updates;
- `GetQdrantStatus`, `StartQdrant` — local server management.

## Description Quality and Search

The description is the only input for semantic search. A 256 px preview
and a "briefly, only the essence" prompt produced overly generic phrases with little
searchable content. Therefore, `MaxImage*` defaults to 768, and prompts ask for
objects, setting, clothing, colors, and mood.

`SearchScoreThreshold` is set through **Minimum relevance** in the file search dialog and applies to
description and face searches. Scores use cosine similarity; relevant description scores
often fall in the 0.4–0.7 range. The threshold must remain user-configurable
rather than becoming a hidden constant.

Search from FILES is always limited to the selected gallery or directory,
just like the tag filter. `SearchByDescription_Params` / `SearchByFace_Params` pass
`GalleryId` or `DirectoryId` and `IncludeSubdirectories` (default: `true`).
`SearchScopeResolver` retrieves the paths of indexed
files in that scope from SQLite; a missing or empty scope produces no results.
When including descendants, path separator boundaries are checked (excluding neighboring
folders with similar prefixes), without crossing into other galleries. With `false`, only
the current directory is selected; for a gallery, its path comes from `Gallery.RootPath`.

Qdrant receives a keyword filter on the existing `image_path` payload **inside
SearchAsync itself**, before applying `QdrantSearchLimit`; do not retrieve a global
top-K first and then filter it in the UI. The same filter is used for each face
in the reference image. No payload or embedding schema changes or reindexing of old points are needed.
When neither ID is supplied, the previous global Core contract is preserved, but the UI does not
send such requests. The scope is shown in the dialog and in the applied conditions snapshot in FILES.

## Text Vector Contract

`EmbeddingText` prepends `Llm.EmbeddDocumentPrefix` to descriptions and
`Llm.EmbeddQueryPrefix` to queries. The
`nomic-embed-text-v2-moe` model requires task prefixes; omitting them degrades semantic search.
For models that do not require prefixes, these settings can be empty.

The application normalizes vectors through `EmbeddingText.Normalize`:
the embedding server does not guarantee unit length. New collections use
`Distance.Cosine`; older collections using `Distance.Dot` produce the same ranking
thanks to L2 normalization and do not need to be recreated.

Each point stores `schema_version = Llm.EmbeddSchemaVersion` in its payload.
Vectors produced by different models or with different prefixes must not be considered
compatible: changing this contract requires incrementing the schema version
and reindexing.

`ReindexDescriptions` does not call the vision model: descriptions and face embeddings
are read from the collection itself. It pages through the **entire collection**
using `ScrollAsync` and `NextPageOffset`, rather than filtering for outdated points:
`Upsert` changes `schema_version` under such a filter and disrupts traversal.

## Local Qdrant

The application connects over gRPC (`6334`), not REST (`6333`).
Installation through `Install-Models.ps1` and startup from the application:
[external services](external-services.md).

The server starts without `config/config.yaml`: defaults are embedded in the executable.
Data directories are set through `QDRANT__STORAGE__*` variables
and point to `qdrant/` next to the application.

Readiness is checked with a TCP connection to the configured port, not a request
through `QdrantClient`: when the server is unavailable, the client starts its own retries
instead of responding quickly.

Any new path for removing files from the index must use
`IDescriptionCleaner`; otherwise, leftover points continue to appear in search results.
Deletion order for other data: [architecture — deletion](architecture.md#deletion-and-integrity).

## Timeouts and Cancellation

`NetworkTimeout` in System.ClientModel applies to **each attempt separately**,
and responses are not streamed: all inference must complete within `Llm.DescriptionModelTimeOutSec`.
`RetryPolicy` is configured through `Llm.MaxRetries` (default: 0); otherwise, after a timeout,
the client repeats the request and the server regenerates the description.

In `LlmDescriber` and `OpenAiEmbeddingGenerator`, timeouts are converted
to `TimeoutException`. The original `TaskCanceledException` inherits from
`OperationCanceledException` and would be treated as user cancellation higher up the stack,
aborting the entire file batch. Actual user cancellation must remain cancellation.
