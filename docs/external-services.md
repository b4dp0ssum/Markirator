# Models and External Services

Galleries, sets, manual annotation, ratings, tag filtering, pHash similar copies,
and XnView transfer do not need model downloads or AI services.

## Local Models (Optional)

WD14 and YOLO image tagging and CLIP image grouping run locally with ONNX models;
they do not need an LLM server or Qdrant. WD14 also needs its tag CSV.

Run `Install-Models.ps1` next to the executable to install only the components you
want; enter `0` to skip a step. It downloads WD14 from HuggingFace, exports YOLO
through Python's `ultralytics` package (`pip install ultralytics`), downloads the
CLIP model and/or Qdrant, and writes paths to `appsettings.json`. Archives may omit
`models/`; the installer is still included. See also [CLIP grouping](clip-grouping.md).

FaceONNX includes its face models in the dependency; no separate face-model
download is needed. Face search still requires faces indexed in Qdrant through
the description workflow below.

## LLM Descriptions and Search (Optional)

The current description workflow requires a vision endpoint, a text-embedding
endpoint, and Qdrant: it saves the description as an attribute and indexes text
and faces together. Semantic search needs the embedding endpoint and an existing
Qdrant index; face queries use local FaceONNX models and the indexed faces.

`Install-Models.ps1` can install Qdrant, but does not install or serve either
the vision model or the text-embedding model. Set up their API server separately.
Media is sent to the configured vision endpoint; descriptions and semantic queries
are sent to the configured embedding endpoint. Use local endpoints if you want
that processing to stay on your machine.

**Vision model and embeddings** — any OpenAI-compatible server.
By default, the application expects LM Studio at `http://localhost:1234/v1` with
`qwen3-vl-8b-instruct` (descriptions) and `text-embedding-nomic-embed-text-v2-moe` (embeddings).

**Qdrant** — vector storage for descriptions and faces. The easiest way to install it is
with `Install-Models.ps1`: it places `qdrant\qdrant.exe` next to the application and writes the path
to `Llm:QdrantExePath`. The local server can be started from the application.

Server data (`storage`, `snapshots`) is written to `qdrant\` next to the executable.
The server runs as a separate process and does not stop when the application closes.

Docker works too; the application does not distinguish which process is listening on the port:

```bash
docker run -p 6333:6333 -p 6334:6334 qdrant/qdrant
```

The application connects over **gRPC** on port `6334`, not REST port `6333`.
The collection is created automatically with `text-vector` (768) + `face-vector` (512) named vectors.

Connection settings: [configuration — Llm](configuration.md#llm).
Technical details: [LLM, embeddings, and Qdrant](llm.md).
