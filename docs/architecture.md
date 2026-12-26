# Architecture and Development Conventions

Build, run, and test commands: [build.md](build.md).
Concise mandatory rules for agents: [AGENTS.md](../AGENTS.md).
UI, MVVM, and styling: [design.md](design.md).

## Solution Structure

```text
MarkiratorSolution.slnx
├─ Markirator.App           Desktop application and composition root
├─ Markirator.Core          Business logic and infrastructure
│   ├─ UseCases             Operations by feature (Galleries, Sets, Files, FileAttributes, Complex, Tools)
│   ├─ DataAccess           LINQ2DB repositories and schema initialization
│   ├─ GalleryManagement    Domain models: Gallery, DirectoryInfo, FileInfo, FileAttribute, ImageSet, ImageSetFile
│   ├─ FileSystem           File system traversal abstraction (IFileSystemManager)
│   ├─ Inference            WD14, YOLO, CLIP, LLM, and face recognition
│   ├─ Llm                  Live reading of the Llm configuration section
│   ├─ Media                Video frame extraction (FFMediaToolkit)
│   ├─ VectorStore          Qdrant: text-vector + face-vector named vectors
│   ├─ Reports              Batch processing reports
│   └─ XnView               Separate XnView database: read-only import, repositories, backups, tag assignment
├─ Markirator.Tests         NUnit + NSubstitute; integration tests using temporary SQLite databases
└─ Markirator.ScreenshotTests  Headless Skia screenshots of MainWindow and dialogs with synthetic demo data
```

Main call flow: `Markirator.App` → `IMarkiratorService` / `MarkiratorService`
→ UseCase → Repository or infrastructure service.

## UseCases

Each business operation has its own `Markirator.Core/UseCases/<Feature>/<Operation>/` folder:

- `<Operation>_Params.cs` — input parameters (record);
- `<Operation>_UseCase.cs` — implementation (internal class);
- `I<Operation>_UseCase.cs` — interface extending `IUseCase<TParams, TResponse>`.

Older operations may use `*_CaseRequest` names; new ones use `*_Params`.
Implementations inherit from `BaseUseCase<TParams, TResponse>` and override `ExecuteCore`.
The base class implements the public `Execute` method and logs parameters, duration,
successful completion, cancellation, and errors.

Register new operations in `DependencyInjectionExtensions.cs`
and expose them through the `IMarkiratorService` facade if the application calls them.
New public UseCase and Repository methods must be asynchronous
(`Task` / `Task<T>`) and accept a `CancellationToken`.

## Repositories and Database Schema

Location: `Markirator.Core/DataAccess/<Entity>/<Entity>Repository.cs`.
The basic pattern is to inherit from `BaseRepository<T, TQueryParams>` and implement
`I<Entity>Repository`. Specialized operations use dedicated methods.

Mapping is defined with LINQ2DB attributes (`[Table]`, `[Column]`, `[PrimaryKey]`, `[Nullable]`)
on domain models in `Markirator.Core/GalleryManagement/Model/`.
Entities implement `IIdentifiable` with a `Guid Id` property.
Use raw SQL only when necessary.

The schema is created by `DataConnection.CreateTable<T>()`; existing databases
are updated automatically in `Markirator.Core/DataAccess/DbInitializer.cs`.
When adding fields, update the model, the corresponding repository,
and automatic schema updates while preserving existing data.

### Deletion and Integrity

The schema has no foreign key constraints: `CreateTable<T>()` does not generate them.
Deletion cascades are handled in code:

1. Before `filesRepository.DeleteAll`, delete attributes through
   `fileAttributesRepository.DeleteAllByFileInfoIds`.
2. Delete files through `FilesRepository.DeleteAll`: it clears set memberships
   and CLIP/pHash caches.
3. When removing files from the index (`DeleteFilesByIds`, `DeleteGallery`, `ReindexPath`),
   clean up Qdrant through `IDescriptionCleaner`.
4. Before `directoriesRepository.DeleteAll`, delete the files in those directories.
5. Before deleting a gallery, call `ISetsRepository.DeleteForGallery`
   to remove empty sets as well.

Deleting a set or removing a file from it is a separate operation: only
nodes/memberships are deleted, not files, attributes, or descriptions. Details: [sets](sets.md).

`XnView.db` is an external database. Every write operation starts with a backup through
`IXnViewDbBackuper` (the SQLite backup API, not `File.Copy`, because the database uses WAL).
If the backup fails, the operation must not start.

The reverse `ImportFromXnView` operation opens the external database read-only.
It maps full category paths to `XnView_Tag` and ratings to `UserRate`, then applies
the selected add-only or synchronization strategy in one local transaction.
Cancellation or failure rolls back local changes; unrelated attribute sources
are preserved. Details and user workflow: [XnView transfer](xnview.md).

## DI, Configuration, and Logging

- `Markirator.App/Program.cs` loads `appsettings.json` and builds the Avalonia application.
- `Markirator.App/App.axaml.cs` registers services through Microsoft.Extensions.DI.
- Each module declares registrations in its own `DependencyInjectionExtensions.cs`.
- `Markirator.Core/AppPaths.cs` defines portable paths. Data storage rules:
  [data directory](data-directory.md).
- Logging uses NLog. Configuration: `Markirator.App/nlog.config`; logs: `logs\` next to the executable.

The settings reference is maintained in [configuration.md](configuration.md);
technical documents explain implementation rationale and constraints.

## Testing

- Use NUnit for tests and NSubstitute for mocks.
- Separate test sections with `// Arrange`, `// Act`, and `// Assert` comments.
- Name tests `Scenario_ExpectedResult`.
- Integration tests create a separate temporary SQLite database through
  `DataConnection.CreateTable<T>()` and do not depend on the working `markirator.db`.
- If `InternalsVisibleTo` is needed, define it in `.csproj`, not `AssemblyInfo`.
- Screenshot generation runs in a separate Avalonia Headless + Skia test project;
  it loads production XAML and fonts but skips application DI and database initialization.
  Dialog scenarios use the real overlay host, synthetic progress and service mocks;
  coverage tests require a scenario for every dialog type and Settings tab.
  Commands and PNG locations: [build.md](build.md#main-window-screenshots).

## Media and Subsystem Documentation

`Markirator.Core` targets `net10.0` without `System.Drawing`:
images are handled with ImageSharp, not `Bitmap` / `Graphics`.
Native FFmpeg libraries are provided by `Sdcb.FFmpeg.runtime.windows-x64`
(FFmpeg 7.1 for `FFmpeg.AutoGen` 7.1.1 in FFMediaToolkit).
The path is detected automatically or set through `Llm.FFmpegPath`.

- [Sets: model, invariants, navigation, and tests](sets.md).
- [LLM, embeddings, faces, and Qdrant](llm.md).
- [Tag filtering and autocomplete](tag-filtering.md).
