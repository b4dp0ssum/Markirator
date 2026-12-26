# Restoring Attributes After Moving Files

Restore recovers attributes for individual files, a directory, or a gallery.
The source search can be limited to a gallery or a directory with subfolders, or can cover
all galleries. If multiple matches exist, select the source manually;
files can be skipped. Names and paths may differ: comparison is based on
file contents (SHA-256). Sources without attributes and the target file itself are excluded.

The **Search in** list uses the gallery's display name, falling back to its root folder
name when no name is set (or `Gallery <id>` for a filesystem root). Gallery entries include
a short identifier; directory entries show the gallery name and full path.
Hover over a truncated label to see its full text.

After FIND, the compact results table shows the target file, match status, source selector,
and a Skip checkbox. Columns can be resized; hover over truncated paths to see their
full text. The source selector includes the gallery and attribute count, with attributes
available in a tooltip. A single source is selected automatically; for multiple sources,
choose one or check Skip. Rows without matches have no source selector or Skip checkbox.

The bottom status bar shows search and restore results, with a compact progress indicator
during processing. Hover over the status to see its full text; error details appear above the bar.
The header's `?` button shows notes about matching, attribute merging, Soft sources, and
subdirectories; help remains available during processing.

Existing attributes are not deleted: missing name-value pairs are added,
including manual ratings and `LLM_Description`, with their original dates. Running Restore
again does not create duplicates. Qdrant vectors and face embeddings are not copied: Restore
recovers SQLite attributes, not the semantic index.

Directory and gallery reindexing supports two strategies:

- **Soft** (default) — adds new files and preserves stale file and directory records,
  their attributes, and descriptions. These files remain visible in the index and can
  serve as Restore sources even after they disappear from disk.
- **Hard** — adds new files and removes stale records along with their attributes
  and Qdrant descriptions. Records deleted by Hard are no longer available for Restore.

After moving files, use **Soft → Restore → Hard** (the last step is optional).
Creating and editing galleries uses safe Soft indexing.

SHA-256 is stored directly in `Files.ContentHash`; file size and modification time
are stored in `HashLength` / `HashLastWriteTicks`. There is no separate attribute archive. The columns
are added automatically on startup without losing existing records.
The first hash calculation reads entire files; subsequent passes use the cache
based on size and modification time.

**After updating, run Soft Reindex once on existing galleries before moving
files** to save their hashes. If a file has already been moved and its hash was never
saved, another accessible annotated copy is required. Attributes deleted
by older application versions or Hard indexing cannot be recovered.
