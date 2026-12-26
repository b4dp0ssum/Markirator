# Markirator

[![Platform: Windows x64](https://img.shields.io/badge/platform-Windows%20x64-0078D4)](docs/build.md)
[![License: AGPL-3.0-only](https://img.shields.io/badge/license-AGPL--3.0--only-blue)](LICENSE)

Markirator is a desktop app for organizing and annotating files of any type,
with AI-powered image annotation at its core. Automatically tag and describe
images, find related images, and search by description or face. Work directly
with your existing folders, add tags and ratings to any file, organize files into
collections, and exchange annotations with XnView MP.

**[Download a prebuilt release](../../releases)** · [Quick start](#quick-start) · [Documentation](#documentation)

![Markirator with an open gallery context menu, file list, attributes, sets, and image preview](docs/images/main-window.png)

## What You Can Do

- **Organize existing folders:** index a folder as a gallery and arrange files in
  hierarchical sets. A file can belong to several sets without being copied or moved.
- **Annotate and filter:** edit custom name-value attributes, add them in bulk,
  rate images with keyboard shortcuts, and filter by tags.
- **Find related images:** locate duplicate candidates and slightly modified copies
  with pHash, or group visually related images with an optional local CLIP model.
- **Automate annotation and search:** use WD14/YOLO for image tags, generate image
  and video descriptions with a vision LLM, and search indexed media by description
  or a reference face image.
- **Reuse annotations:** import/export XnView categories and ratings, or restore
  attributes from annotated copies after moving files.

## Quick Start

1. Download `Markirator-<version>-<date>.zip` from [Releases](../../releases).
2. Extract it to a writable folder.
3. Right-click `Install-Models.ps1` and select **Run with PowerShell**.
   Follow the prompts to install the models and Qdrant you need; enter `0` to skip a step.
4. Run `Markirator.App.exe`.

Settings and the annotation database live next to the executable. When updating,
preserve `appsettings.json`, `markirator.db`, and other user data; see
[Data directory](docs/data-directory.md).

## What Works Immediately, and What Needs Setup

| Feature | Additional requirements |
|---------|-------------------------|
| Galleries, sets, image preview, manual/bulk attributes, ratings, tag filtering, copying files, pHash similar copies, reindexing, and attribute restore | None: no model downloads, LLM server, or Qdrant |
| XnView import/export | An existing XnView MP database and configured database/catalog paths; no AI services |
| WD14 / YOLO image tagging | Local ONNX models (plus the tag CSV for WD14); no LLM server or Qdrant |
| CLIP image grouping | Local CLIP ONNX model; no LLM server or Qdrant |
| LLM descriptions and index creation | OpenAI-compatible vision and text-embedding endpoints, plus Qdrant; video descriptions also use the bundled FFmpeg libraries |
| Semantic / face search | A populated Qdrant index created by the description workflow; semantic queries also need the text-embedding endpoint. Face models are bundled via FaceONNX |

**Optional setup:** `Install-Models.ps1` installs WD14, YOLO, CLIP, and/or a local
Qdrant server and writes their paths to `appsettings.json`. Skip unwanted steps
with `0`. Release archives may omit `models/`, but include the installer.
YOLO export needs Python with `ultralytics` (`pip install ultralytics`).
The installer does **not** install or serve the vision LLM or text-embedding model:
configure those separately, for example in LM Studio or Ollama.
See [Models and external services](docs/external-services.md).

---

## Documentation

- [Models and external services](docs/external-services.md).
- [Configuration](docs/configuration.md).
- [Data directory and updating safely](docs/data-directory.md).
- [Manual annotation](docs/manual-tagging.md).
- [Sets and collections](docs/sets.md).
- [Tag filtering and autocomplete](docs/tag-filtering.md).
- [pHash duplicates and slightly modified copies](docs/perceptual-grouping.md).
- [Automatic CLIP image grouping](docs/clip-grouping.md).
- [Restoring attributes after moving files](docs/attribute-restore.md).
- [XnView import and export](docs/xnview.md).

### For Developers

**Stack:** .NET 10 · C# · AvaloniaUI 11 · SQLite + LINQ2DB · ONNX Runtime · Qdrant · FFmpeg

- [Building from source, running, and testing](docs/build.md).
- [Generating main window and dialog screenshots with demo data](docs/build.md#main-window-screenshots).
- [Architecture, UseCases, repositories, DI, and testing](docs/architecture.md).
- [UI layout, dialog actions, MVVM, and styles](docs/design.md).
- [LLM, embeddings, faces, Qdrant, and timeouts](docs/llm.md).
- [Automatic versioning and Git hooks](docs/versioning.md).
- [Dependency license audit, complete NuGet inventory, and release obligations](docs/license-audit.md).

