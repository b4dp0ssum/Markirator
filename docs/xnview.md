# XnView MP attribute transfer

Both directions are available in the gallery/folder context menu. They operate on
files already indexed in the selected gallery or folder; importing does not index
new files or copy media.

## Import from XnView

1. Right-click a gallery or folder and select **Import from XnView**.
2. Set **Database Folder** to the directory containing `XnView.db`.
3. Set **Images Catalog** to the root used by relative XnView folders (`@...`).
   Absolute XnView folder paths do not require this root.
4. Choose **Strategy** and start with the play icon:
   - **AddOnly** (default): add missing `XnView_Tag` attributes, preserving existing
     categories and all other attributes. Add `UserRate` only if no such attribute
     already exists (name matching is case-insensitive).
   - **AddAndUpdate**: synchronize `XnView_Tag` with the assigned XnView categories,
     including removal of categories no longer assigned there, and replace
     `UserRate` with the current XnView rating. Other attribute sources, including
     manual tags, WD14/YOLO tags, and LLM descriptions, remain unchanged.
5. Review the **Processing Results** report.

Assigned categories become `XnView_Tag` values containing the full category path,
for example `Animals/Cats`. Only assigned categories are imported, not additional
attributes for each ancestor. Literal `/` and `\` in category names are escaped
as `\/` and `\\` to distinguish them from hierarchy separators.
Ratings from 0 through 5 become `UserRate`; 0 is imported as an explicit rating.
The external database does not retain the original Markirator attribute names,
so categories cannot be restored to their original WD14/YOLO/manual sources.
No descriptions or embeddings are reconstructed from category labels.

Files are matched by full path, ignoring case on Windows, not by filename or hash.
Both `@subfolder/` and `@/subfolder/` forms and absolute folder paths are supported.
Missing or ambiguous matches are reported and skipped without clearing attributes.
Invalid ratings preserve `UserRate`; broken category hierarchies (missing parents
or cycles) preserve that file's existing `XnView_Tag` attributes and produce a warning.

`XnView.db` is opened read-only, with a consistent SQLite read transaction,
including committed WAL data. It is neither modified nor backed up by this operation.
All Markirator changes use one transaction: STOP or an error before commit rolls
back the entire import. Repeating an import does not create duplicates; unchanged
attributes keep their identifiers and timestamps. After success the attributes,
counts, and tag autocomplete are refreshed.

## Import to XnView (export)

The existing **Import to XnView** command writes nonempty attribute values as
categories beneath `booru_tags`; `UserRate` is exported as a rating, not a category.
It does not preserve attribute source names or interpret `/` in an attribute value
as an XnView category hierarchy. Consequently, the two directions are not a
lossless round-trip of the original attribute model.

Every export must first create a backup through the SQLite backup API.
If backup creation fails, export does not start.

Defaults and backup retention: [XnView settings](configuration.md#xnviewsettings).
Implementation: `ImportFromXnView_UseCase`, `IXnViewAttributesReader`, and
`IFileAttributesRepository.ImportXnViewAttributes`.
