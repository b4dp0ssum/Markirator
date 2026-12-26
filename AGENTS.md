# Agent Instructions

Markirator is a desktop application built with .NET 10 and AvaloniaUI 11.
The UI is in `Markirator.App`, business logic and infrastructure are in
`Markirator.Core`, and tests are in `Markirator.Tests`.

## Before Making Changes

Read the documentation for the affected area:

| Area | Source |
|------|--------|
| Building, running, and testing | [docs/build.md](docs/build.md) |
| Feature overview and quick start | [README](README.md) |
| External services | [docs/external-services.md](docs/external-services.md) |
| Settings | [docs/configuration.md](docs/configuration.md) |
| Data storage locations | [docs/data-directory.md](docs/data-directory.md) |
| Layers, UseCase/Repository, DI, database schema, and testing | [docs/architecture.md](docs/architecture.md) |
| UI, MVVM, dialogs, styles, and colors | [docs/design.md](docs/design.md) |
| Sets, transactions, navigation, and related tests | [docs/sets.md](docs/sets.md) |
| LLM descriptions, embeddings, faces, Qdrant, and timeouts | [docs/llm.md](docs/llm.md) |
| Tag parser and autocomplete | [docs/tag-filtering.md](docs/tag-filtering.md) |

## Critical Rules

- Implement new UseCases as `*_Params`, `*_UseCase`, and `I*_UseCase`,
  register them in `DependencyInjectionExtensions.cs`, and call them from ViewModels through
  `IMarkiratorService`. New public UseCase/Repository methods must be async and accept a `CancellationToken`.
- Database model changes must include automatic schema updates in `DbInitializer`;
  preserve existing data.
- Deletion cascades are manual: delete attributes first, then files through
  `FilesRepository.DeleteAll` (which clears set memberships and caches), then directories.
  Do not skip `IDescriptionCleaner` for Qdrant or `DeleteForGallery` for sets.
- Write to the external `XnView.db` only after a successful backup through
  `IXnViewDbBackuper`, not `File.Copy`.
- Sets must not mix files and child sets; validate gallery membership and constraints
  in the repository. Deleting a set must not delete files or metadata.
- Preserve `_filesRequestVersion` / `_setsRequestVersion`: late responses
  must not replace the current UI content.
- UI logic and state belong in ViewModels (CommunityToolkit.MVVM).
  Code-behind is only for input, the visual tree, and operations that cannot use normal
  bindings. Styles belong in `Markirator.App/Themes/`; UI text must be in English.
- Dialogs: use `Grid Classes="form-root"` for the root and `Grid Classes="form-row"` for input rows;
  put shared icon-only `DialogActions` / `ProcessingDialogActions` in `HeaderActions`
  with an explicit dialog `DataContext` binding. SAVE uses ``, CANCEL/CLOSE uses ``.
- Process images with ImageSharp, not `System.Drawing`.
- Preserve embedding prefixes, normalization, and schema versioning.
  A model timeout must not be treated as user cancellation.
- Store all mutable state next to the executable through `AppPaths`;
  do not read, migrate, or clean up `%LOCALAPPDATA%`.
- Tests: NUnit + NSubstitute, `// Arrange`, `// Act`, and `// Assert` sections,
  and `Scenario_ExpectedResult` names. Use a separate temporary SQLite file per test,
  not the working database. Define `InternalsVisibleTo` in `.csproj`.

## Documentation Maintenance

Update the feature overview and quick start in README,
and user workflows, settings, and technical details in the appropriate `docs/*.md` file.
Keep only concise mandatory rules and links here; do not duplicate
reference material, subsystem descriptions, or current task lists.
