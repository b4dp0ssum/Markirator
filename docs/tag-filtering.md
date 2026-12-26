# Tag Filtering and Autocomplete

General UI rules: [UI design](design.md).

## Filtering by Tags and Attributes

Three search types are available for a gallery or directory:

- **Description** — a phrase for semantic search over descriptions;
- **Tags / attributes** — a Boolean expression for filtering by tags and attributes;
- **Face** — a reference photo for face search.

All search and filtering types apply only to the selected directory.
By default, search covers the current folder and all nested folders; for a root, it covers the entire selected
gallery. Nested folders can be excluded from the search scope.
The reference photo for face search can be located anywhere; the search scope
is determined by the selected directory, not the reference photo's location.
Tag, attribute name, and attribute value comparisons are case-insensitive.

`AND`, `OR`, `NOT`, and parentheses are supported; precedence: `NOT` > `AND` > `OR`.
A comma is equivalent to `AND`. Example: `(cat OR dog) AND NOT indoors`.
Tags containing operators or separators must be enclosed in double quotes:
`"AND"`, `"cat,dog"`. Inside quotes, `\"` and `\\` escape a quote
and a backslash. An empty query returns nothing.
`NOT` also includes files without tags.

A plain tag is an attribute value regardless of its name, except for `LLM_Description`:
a prose description is not considered a tag. For explicit attribute searches, use:

- `@Name` — at least one attribute with this name exists, including empty and null values;
- `NOT @User_Rate` — no attribute with this name exists;
- `@User_Rate = 1` — name and value match within a single record;
- `@Name = ""` — the value is an empty string;
- `@"Rate AND score" = "low OR high"` — a name and value containing special characters.

Explicit name searches also include `LLM_Description`. Literal tags containing `@` or `=`
must be quoted. All conditions can be combined with Boolean operators.

For description and face searches, `SearchScoreThreshold` sets the relevance threshold.
Relevant description scores often fall in the 0.4–0.7 range;
tune the threshold for your own collection.

## Components

All paths in the table are relative to `Markirator.Core/`.

| Component | Location | Role |
|-----------|----------|------|
| `IFilterFilesByTags_UseCase` | `UseCases/Complex/FilterFilesByTags/` | Evaluate Boolean expressions over sets of files |
| `TagQuerySyntax` | `UseCases/Tools/Tags/` | Expression parser, quoting, and autocomplete boundaries |
| `IGetAllTags_UseCase` | `UseCases/FileAttributes/GetAllTags/` | Tag dictionary for autocomplete |
| `TagAttributes` | `UseCases/Tools/Tags/` | Attributes not considered tags (`LLM_Description`) |

## Evaluation Semantics

A tag is a `FileAttribute.Value`; the attribute name (`WD_Tag`, `YOLO_Tag`, or a custom name)
does not matter, except for names excluded in `TagAttributes.NonTagNames`.
`LLM_Description` is prose, not a label, so it is excluded from plain tag
searches. Explicit attribute name filters include it.

`FilterFilesByTags_UseCase` resolves the gallery or directory scope,
parses the expression, and calculates intersections, unions, and complements of ID sets.
`IncludeSubdirectories` (default: `true`) controls whether descendants are included;
when `false`, a gallery search selects only its `RootPath` directory.
`NOT` takes the complement relative to all files in scope, including files without tags.
An attribute name-and-value filter must match both **within the same record**,
not in separate attributes of the same file.

## UI Integration

`FileSearchDialog` / `FileSearchDialogViewModel` display the search type selector and
the corresponding fields. `TagQueryBox` is an `AutoCompleteBox` for tag expressions only;
the semantic query and photo path are entered separately. `OpenFileSearchCommand`
is available only when a gallery/directory is selected, no set is selected, and no search is
running; availability is updated when `SelectedGallery`, `SelectedSet`, or `IsSearching` changes.
The command handler also checks this condition before opening the dialog.
All search types use the selected gallery/directory; the shared
`IncludeSubdirectories` checkbox controls subfolder inclusion and is part of the applied
conditions snapshot. Scope and depth are shown for every type, both in the dialog and in the summary.
Qdrant scope filtering before the top-K limit is described in [LLM](llm.md).
Changing nodes resets the filter.

`MainWindowViewModel.Search.cs` creates an independent dialog draft and runs the search.
`FileSearchParameters` is an immutable snapshot of applied conditions. `AppliedSearch`
is updated only after a successful response protected by `_filesRequestVersion`;
canceling the dialog changes neither the snapshot nor the results. In the file toolbar, `SearchSummary`
shows the conditions or an explicit no-filter message when none are applied.
Navigation, resetting, and switching to temporary groups clear the snapshot.

Autocomplete operates on the expression element under the cursor, not the entire string.
`ItemFilter` / `TextSelector` are configured in `Markirator.App/Views/FileSearchDialog.axaml.cs`:
this edits control text rather than implementing ViewModel business logic.
`TagQuerySyntax` defines boundaries and escaping.

The dictionary is reloaded through `RefreshTagsAsync` wherever tag coverage
in the gallery tree is refreshed: after auto-tagging, LLM description generation, and manual attribute edits.
Preserve this refresh when adding new ways to modify annotations.

Dialog and condition snapshot tests: `FileSearchDialogViewModelTests`,
`FileSearchViewModelTests`; navigation and late responses: `SearchNavigationViewModelTests`
and `SetsViewModelTests`; form compilation: `XamlCompilationTests`.
