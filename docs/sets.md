# Hierarchical File Sets

Sets are persistent user-defined collections of indexed files within a single
gallery. Their tree is independent of file system folders. Changes to sets do not move, copy,
or delete physical files. No models or Qdrant are required.

General conventions for agents: [AGENTS.md](../AGENTS.md).

## Invariants

1. Each set belongs to one gallery. A parent and child must belong to the same
   gallery; added files are validated through `Files.DirectoryId → Directories.GalleryId`.
2. A set contains **either child sets or files**. A child cannot be created in a set with files,
   and files cannot be added to a set with children. Validation lives in the repository;
   the UI also warns that files must be removed before creating a child.
3. A leaf set is any node without children, including an empty root. After its
   last child is deleted, the set can accept files again.
4. A parent set returns an empty file list. Recursive aggregation of descendant
   files is intentionally absent from both the ViewModel and `SetsRepository.GetFiles`.
5. A file can belong to multiple sets. Adding it to the same set again
   does not create duplicates. The entire batch is rolled back if it contains a file outside the current gallery.
6. Names are trimmed and must not be empty. Name uniqueness is not enforced:
   identity is determined by `Id`, not by name or displayed path.
7. Moving a set must not create a cycle: the new parent cannot be the set itself
   or any descendant. It must belong to the same gallery and contain no files.

## Storage

All data is stored in `markirator.db` next to the executable.

| Table / model | Fields | Purpose |
|---------------|--------|---------|
| `ImageSets` / `ImageSet` | `Id`, `GalleryId`, `ParentId`, `Name` | Tree node; `ParentId = null` indicates a root set |
| `ImageSetFiles` / `ImageSetFile` | `Id`, `SetId`, `FileInfoId` | Membership linked to a `Files` record, not a disk path |

Models: `Markirator.Core/GalleryManagement/Model/ImageSet.cs` and `ImageSetFile.cs`.
`Markirator.Core/DataAccess/DbInitializer.cs` automatically creates tables and indexes
after checking whether they exist:

- `IX_ImageSets_GalleryId_ParentId` — gallery tree queries;
- unique `IX_ImageSetFiles_SetId_FileInfoId` — protection against duplicate memberships;
- `IX_ImageSetFiles_FileInfoId` — membership cleanup when removing a file from the index.

Updating an existing database does not require recreating it or running a manual SQL script.
There are no foreign key constraints: gallery membership, tree constraints, and deletion cascades
are enforced in code. Do not bypass specialized repository methods with arbitrary
row inserts or deletes.

The `ImageSet` name does not imply an extension filter: the repository checks for a file
record in the current gallery, not its media type. Files outside the index cannot be added through the UI.
Memberships are not automatically restored by path or SHA-256 when a new file record is created.

## Entry Points and Operations

Call flow: ViewModel → `IMarkiratorService` / `MarkiratorService` →
UseCase → `ISetsRepository` / `SetsRepository`.

- UseCases: `Markirator.Core/UseCases/Sets/<Operation>/`, using standard `*_Params`,
  `*_UseCase`, and `I*_UseCase` names.
- Repository: `Markirator.Core/DataAccess/Sets/`.
- DI: `Markirator.Core/UseCases/DependencyInjectionExtensions.cs` and
  `Markirator.Core/DataAccess/DependencyInjectionExtensions.cs`.

| Facade operation / UseCase | Behavior |
|----------------------------|----------|
| `GetSets` | All nodes in the current gallery as a flat list; the UI builds the tree |
| `CreateSet` | Root or child set; validates the gallery and that the parent has no files |
| `RenameSet` | Changes the name without changing IDs or memberships |
| `MoveSet` | Changes `ParentId`, validating gallery membership, cycles, and that the new parent has no files; `null` moves to the root |
| `DeleteSet` | Deletes the selected node, all descendants, and their memberships |
| `DuplicateSet` | New node and membership IDs for the entire branch; references the same files |
| `GetSetFiles` | Files of a leaf set only; an empty array for a parent |
| `AddFilesToSet` | Adds unique memberships after validating the entire supplied batch |
| `RemoveFilesFromSet` | Removes only selected memberships without changing files or attributes |

`RequireSet` validates `GalleryId` together with `SetId` for operations on existing sets.
`Create`, `Move`, `AddFiles`, `Duplicate`, `DeleteBranch`, and `DeleteForGallery` use transactions.
ID lists in batch operations are split into chunks of 500 items; adding multiple
chunks still uses a single transaction.

A duplicate becomes a sibling of the original node: another root for a root set,
or another child of the same parent for a child set. The ` (copy)` suffix is added only
to the root name of the copied branch. Internal names and structure are preserved.
Removing a file from the copy does not change the original.

## UI and Navigation

| Component | Responsibility |
|-----------|----------------|
| `Markirator.App/Views/MainWindow.axaml` | `SETS` panel below `GALLERIES`, tree, and context menus |
| `Markirator.App/ViewModels/MainWindow/MainWindowViewModel.Sets.cs` | Gallery context, commands, loading, and dialogs |
| `Markirator.App/ViewModels/Sets/SetNodeViewModel.cs` | Tree, `IsLeaf`, `IsExpanded`, and `FullPath` such as `Root / Child / Leaf` |
| `Markirator.App/Views/SetEditorDialog.axaml` and its ViewModel | Create/rename; saving is available only with a non-empty name |
| `Markirator.App/Views/SelectSetDialog.axaml` and its ViewModel | DataGrid of leaf sets sorted by full path |

`SetsGalleryId` is determined by the root gallery of the selected `GALLERIES` node.
Changing folders within that gallery preserves the set tree, but the file list
returns to the folder. Changing galleries clears the old tree and loads the new one;
without a selected gallery, root sets cannot be created and files cannot be added.

`SelectedSet` specifies the selected node. `IsSetOpen = SelectedSet != null && !IsSearchMode`
distinguishes set browsing from search results and controls **Remove from set** visibility.
Selecting a set clears previous files, attributes, selection, the search string, and temporary
CLIP/pHash groups. Renaming/refreshing the tree recalculates full paths and preserves
the selected ID and expansion state of remaining nodes.

While a set is selected, the command for opening the search/filter dialog is unavailable.
Clicking the selected set again returns from search results to its files;
clicking an already selected `GALLERIES` node exits the set. Input handlers in
`MainWindow.axaml.cs` forward these actions to `ActivateSetNode` / `ActivateGalleryNode`:
state transition decisions remain in the ViewModel.

Protection against stale responses:
- `_setsRequestVersion` prevents an old tree load from restoring sets from the previous gallery;
- `_filesRequestVersion` is shared across folders, sets, search, and temporary grouping:
  a late response must not replace a newer list.

Adding files and duplicating branches run through `RunBusyAsync` off the UI thread.
They use the gallery panel's shared status/stop button and a `CancellationToken`;
on cancellation, an unfinished addition or copy is rolled back by the repository transaction.
Set modification commands are disabled while `IsIndexing` is true.

### Drag-and-Drop Moves

Holding the left mouse button and moving starts dragging a single node with its entire branch.
Dropping onto a node makes it the new parent; dropping onto **SETS** in the toolbar
or empty tree space moves the set to the root. Sibling order is not specified:
the tree remains sorted by name.

`MainWindow.axaml.cs` handles only pointer events, native `DataTransfer`,
and finding the visual node under the cursor. External data and files are not accepted.
`CanDragSet` / `CanMoveSet` in the ViewModel validate the current gallery, node existence,
busy state, cycles, and moves to the existing parent.
`PreviewSetMove` / `ClearSetDropTarget` control target highlighting.
Whether the destination contains files is checked against the current database in `SetsRepository.Move`:
rejection shows a warning without changing the tree.

`MoveSetAsync` calls the new UseCase through `RunBusyAsync` with cancellation and a transaction.
Only the `ParentId` of the moved branch's root is updated: IDs, names, descendants, and file
memberships remain unchanged. After success, the tree is reloaded, full paths are updated,
the selected ID is preserved, and ancestors of the moved node are expanded.
A move completing late must not restore the previous gallery's tree.

## Deletion and Reindexing

- **Remove from set** requires confirmation showing the set name and removes only selected memberships.
  Other sets, the file record, attributes, and descriptions remain unchanged.
- **Delete set** requires confirmation and removes the entire branch and its memberships. It does not
  delete files or attributes or call `IDescriptionCleaner`.
- Removing a file **from the index** goes through `FilesRepository.DeleteAll`, which
  deletes its `ImageSetFile` memberships and CLIP/pHash caches before deleting `Files`.
  Existing attribute and Qdrant cleanup remains the responsibility of calling UseCases.
- `DeleteGallery_UseCase` additionally calls `ISetsRepository.DeleteForGallery`
  before deleting the gallery record, including empty sets in the cleanup.
- Soft Reindex preserves missing file records and their memberships. Hard Reindex
  removes stale files through the same `FilesRepository.DeleteAll`, leaving no orphaned memberships.

New file deletion paths must not bypass `FilesRepository.DeleteAll`.
Changes to gallery deletion must preserve `DeleteForGallery`.

## Verification When Making Changes

| Tests | Coverage |
|-------|----------|
| `Markirator.Tests/Integration/Sets/SetsIntegrationTests.cs` | Real SQLite: hierarchy, gallery isolation, constraints, membership uniqueness, copy independence, cascades, and batch addition rollback |
| `Markirator.Tests/SetsViewModelTests.cs` | Leaf nodes and full paths, navigation/search, late-response protection, command availability, and background addition |
| `Markirator.Tests/Integration/ReindexGallery/ReindexGalleryIntegrationTests.cs` | `ReindexWithMissingSetFile_PreservesOrCleansMembershipAccordingToStrategy`: Soft/Hard memberships |
| `Markirator.Tests/Integration/DataAccess/DbInitializerTests.cs` | Indexes, repeated initialization, and preservation of existing data |
| `Markirator.Tests/XamlCompilationTests.cs` | Compilation of the main window and both set dialogs |

Quick run of related tests:

```powershell
dotnet test Markirator.Tests/Markirator.Tests.csproj --filter "FullyQualifiedName~SetsIntegrationTests|FullyQualifiedName~SetsViewModelTests|FullyQualifiedName~ReindexWithMissingSetFile|FullyQualifiedName~DbInitializerTests|FullyQualifiedName~XamlCompilationTests"
```

For manual verification: create `Root / Leaf`, add several files to `Leaf`,
and check that `Root` has an empty list and creating a child under `Leaf` shows a warning.
Then duplicate the branch, remove a file from the copy, and delete the copy: the original, files,
and attributes must remain. Check gallery switching and set persistence
after restarting the application.
Drag a branch to another parent and back to the root; check the new paths in the tree
and the add-files dialog. Ensure that moving into a descendant is impossible, and moving
into a set with files shows a warning and preserves the original structure.
