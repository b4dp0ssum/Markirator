# UI Design

Concise principles for the Markirator UI built with AvaloniaUI 11.
Business architecture and data access are covered in [architecture.md](architecture.md),
features in [README](../README.md), and settings in [configuration.md](configuration.md).
Keep dialog appearance, glyphs, spacing, and scrolling rules here rather than in
README's user-facing feature overview and quick start.

## Layout and Interaction

- All UI text is in English. The window title includes the application version:
  `Markirator v<version> - Gallery Manager`.
- Panel titles appear on the left of the toolbar, with actions on the right.
  Panels have no gaps between them and are resized using splitters.
- The three main columns (**GALLERIES + SETS**, **FILES**, and **ATTRIBUTES + Preview**)
  start with equal widths, subject to their minimum widths.
- The **GALLERIES** and **SETS** trees share a width independent of their content.
  Selecting a node preserves horizontal scroll position; vertical and manual horizontal
  scrolling remain available.
- The shared bottom status bar shows gallery operations, progress, and a stop control.
  The **FILES** status bar shows search conditions and status, and the file count.
  Truncated text is available in a tooltip.
- Scrollbars appear as needed but do not shrink when not hovered.
- Gallery, set, and file actions are available through toolbars
  and context menus; file operations support multiple selection.
  Selecting a set shows its files; selecting a folder shows its contents.
- Cloning a gallery appends `(copy)`, then `(copy 2)`, `(copy 3)`, etc.,
  choosing the first available name among all gallery display names without regard
  to case. The name is saved with the new gallery; the source name is unchanged.
  Cloning keeps the same root folder and filename filter and indexes it again;
  it does not copy physical files.
- Sets are moved by dragging, with valid targets highlighted; the root target is
  the **SETS** header or empty tree space. The set picker for adding files
   offers only leaf nodes with full paths in an edge-to-edge table without an outer
   border, column headers, or an instruction row; ADD uses a checkmark.
   Deletion requires confirmation.
- Search is edited in a separate dialog: only parameters for the selected type are visible.
  The primary APPLY action uses the play glyph (``).
  The selected gallery/directory text is omitted; **Include subdirectories** appears
  below the search parameters, above validation messages.
  The validation row collapses when empty, leaving no reserved space below the checkbox.
  Reopening preserves applied conditions; cancellation does not change them.
  Starting search is unavailable without a gallery/folder, for a set, and during a search; resetting is available
  even during a search. Changing nodes resets the filter; tag autocomplete respects
  the cursor position.
- CLIP/pHash results are shown in full with a **Group** column, sorted
  by numeric group order, then by name; ungrouped images appear last.
  Group tooltips include size, and for pHash, distance and threshold as well.
  Ungrouped labels are **Ungrouped** for CLIP and **No match** for pHash.
  Leaving grouping mode removes the column and its sort order.
- Manual annotation: `Ctrl+1…5` sets `UserRate`; `Ctrl+0` is unassigned by default.
  Shortcuts are configurable; after annotation, the next image is selected according to
  the sort order, while selection stays on the last image. Text input and held-key
  repeats do not trigger annotation.
- The manual tagging shortcuts table keeps at least 180 px for shortcut input
  and 40 px for the trash action, including on initial opening. Tag name and value
  share the remaining width; the plus and trash buttons use the shared glyph style.
  The plus, SAVE, CANCEL, and `?` help actions are in the dialog header;
  instructions use `HelpText` rather than occupying space above the table.
  SAVE (checkmark) and CANCEL (cross) are borderless, icon-only buttons with tooltips,
  followed by a vertical separator, the plus button, and help.
  The table fills the content without outer margins or an outer border;
  internal grid lines remain visible. An empty error row is collapsed.
  Visible errors retain a 16 px inset.

Add attributes uses an edge-to-edge DataGrid with resizable **Name** and **Value**
columns, always-editable inline fields, and a fixed-width trash action column.
The title is followed by a dimmed selection count without brackets:
`Add attributes to 18 selected file(s)`. Only the `to ...` suffix uses 60% opacity.
The note about preserving existing attributes and skipping duplicates uses the header's
`?` help button. Add, SAVE, and CANCEL remain in the header; no summary or note row
occupies the body. The table fills the content without an outer border; validation
errors keep 16 px insets and are collapsed when empty.

Restore matches use a resizable-column DataGrid with target file, status, an inline
source selector, and Skip. Compact 52 px rows show the source path, gallery, and attribute
count with reduced vertical spacing. Long paths and source attributes have tooltips;
attributes do not occupy a separate column. The table reaches both sides of the dialog
without left/right borders; search controls and errors keep their 16 px side insets.
Restore notes use `HelpText` through the header's `?` button, including during processing,
rather than a separate row above the table.
A full-width 24 px status bar sits flush with the bottom, using the same styles as
MainWindow: single-line status with a full-text tooltip and compact progress on the right.
Errors appear above it. Its top border separates it from the table without a doubled line.
The table is disabled during processing, while status and CANCEL remain available.

## Colors and Styles

All custom styles are in `Markirator.App/Themes/`; the palette is in `Resources.axaml`.

| Purpose | Resource / color |
|---------|------------------|
| Hover and focus for fields, menus, and expandable sections | `SystemFgMedium`, `#BDAE93` |
| Hovered buttons, idle slider thumb | `SystemOrangeDim` |
| Active slider thumb, selection, and status indicators | Orange accent; slider thumb: `SystemOrange` |
| Main panel borders and table header separator | `SystemBgMediumDark` |
| Disabled text and icons | `ControlDisabled*Brush`, `#686868` |
| Disabled borders | `ControlDisabled*Brush`, `#454545` |

- `Misc.axaml`: single panel boundaries without double borders; `panel-content` marks
  main tables and trees. The Fluent header separator must be opaque
  (`PART_ColumnHeadersAndRowsSeparator.Fill`); outer side borders must not duplicate the window border.
- `DataGrid.axaml`: the separator is drawn over content at the right edge of the cell,
  and text is clipped. `UseLayoutRounding` is disabled so fractional column widths
  do not hide separators. Restore source placeholders use muted orange (`SystemOrangeDim`),
  including on focus and press; disabled placeholders retain the shared disabled color.
- `ComboBox.axaml`: ComboBoxes inside any DataGrid have no control border, including
  during hover, focus, and processing. The dropdown popup keeps its own border.
- `Slider.axaml`: the thumb color is set by `SliderThumbBackground`, and the fill is orange;
  conditional selectors hide ticks even when `TickPlacement` is set.
- `Disabled.axaml` is included last: disabled controls have no hover accent,
  fields have opaque backgrounds, and buttons have transparent backgrounds. Colors also apply to nested
  icons; do not reduce overall `Opacity`, to avoid dimming twice.
- `ScrollBar.axaml` prevents automatic shrinking through `ScrollViewer.AllowAutoHide`
  and `ScrollBar.AllowAutoHide` without changing visibility conditions.
  `TreeView.axaml` preserves horizontal position through
  `TreeViewScrollBehavior.PreserveHorizontalOffset`.

## General Dialog Rules

- Dialogs inherit from `Views/OverlayDialog`, open in `DialogOverlayHost`
  over the dimmed main window, and are constrained to its size.
  Scrolling keeps content accessible; a separate border layer protects rounded corners.
  File and folder pickers remain native.
- Layout: use `Grid.form-root` for the root and `Grid.form-row` for input rows.
  Supply a shared `DialogActions` or `ProcessingDialogActions` through `HeaderActions`,
  with an explicit `DataContext` binding to the dialog. Do not leave action panels or
  their empty layout rows in the content. The primary action is optional.
- Header actions are borderless `Button.icon-action` controls with only a glyph;
  labels remain as tooltips and accessible names. SAVE defaults to ``,
  START/GROUP/REINDEX to ``, CANCEL/CLOSE to ``, and STOP to ``.
  Special actions (search, delete, restore, add) retain meaningful glyphs.
  Primary and cancel/close actions come first, followed by processing progress/STOP.
- The host inserts a vertical separator before additional `HeaderContent` actions
  and help, only when either exists. There is no separator for action-only headers.
  Both header properties use explicit binding sources and follow changes to the dialog's
  ViewModel, not the overlay host's `DataContext`.
- Dialog titles reuse the main window's `TextBlock.panel-title` style: 13 px
  (`H7FontSize`), 50% opacity, and uppercase display. The original `Title` is unchanged;
  `dialog-title` removes the panel-specific margin, preserving the dialog header inset.
- Optional `TitleSuffix` text follows the title inline in its original case with reduced emphasis;
  the title group and its differently sized text blocks are vertically centered.
  Dialogs without a suffix retain their normal title.
- Content keeps the standard 16 px `form-root` inset, except the edge-to-edge shortcuts
   and set picker tables, the full-width Add attributes and Restore tables, and the compact 8 px inset in error/warning dialogs.
  Settings tab headers reach both sides of the content and sit directly below the dialog
  header, without an outer inset. Tab fields and validation retain their 16 px side insets;
  validation stays below the tabs rather than in the header.
- `TextBox.axaml` hides both scrollbars for all single-line fields
  (`AcceptsReturn=False`) without disabling text scrolling to the caret.
  Multiline prompts, messages, and reports keep their scrollbar settings.
  `TextBox.single-line` remains available as an explicit override.
- The Reindex strategy note uses `TextBlock.note` with 70% opacity for reduced emphasis.
- Error and warning dialogs omit the redundant ERROR/WARNING heading.
  Their read-only message and stack trace fields use `TextBox.inner` to remain
  borderless, including on hover and focus, with compact `4,2` text padding.
  All message, report, and stack trace fields wrap long lines to the available width;
  horizontal scrolling is disabled and vertical scrolling remains automatic.
- `ErrorDialog` also displays processing reports through its `Report` constructor,
  replacing the separate processing-results view and ViewModel. Report mode keeps
  the **Processing Results** title and 680×480 size, fills the content with the complete
  `Report.Print()` log, hides the stack trace section, and uses a monospace font
  with word wrapping and vertical scrolling. LLM description, XnView import,
  and CLIP/pHash grouping errors all use this mode.
- The header's CANCEL/CLOSE cross or `Esc` closes the top dialog without applying the action.
  Closing the main window first handles the top dialog.
  Active processing must be stopped first; `CanDismiss` and `Closing` control this.
- Help through `HelpText` is available via the borderless `?` icon on the right of the header, including during processing.
  Additional actions are supplied through `HeaderContent` with an explicit binding source.
  Glyph buttons use `Button.icon-action`, a tooltip, and an accessible name.
- During processing, entire parameter containers and incompatible actions are disabled,
  but STOP/CANCEL, status, and help remain available. `CanExecute` controls primary action availability,
  while ViewModel state controls editing; input is restored after completion, failure, or stopping.
  `ProcessingDialogActions` keeps progress and STOP visibility independent: LLM reindexing
  shows STOP without description progress. Header progress is a compact 80 px bar.
- LLM Describe reserves a minimum `DefaultHeight` for Qdrant and Embeddings rows
  and a 96 px action column (90 px button plus 6 px margin), so toggling QDRANT/REINDEX
  does not change row spacing or text wrapping.
- The overlay stack disables main content and hotkeys; the host manages focus and Tab cycling.
  A nested dialog temporarily hides its parent, then restores it.

## MVVM and Components

- Flow: View → ViewModel → `IMarkiratorService`. CommunityToolkit.MVVM:
  `[ObservableProperty]`, computed properties, `[RelayCommand(CanExecute = nameof(...))]`.
  State, availability, visibility, and formatting belong in the ViewModel.
- The main ViewModel and its partial files are in `ViewModels/MainWindow/`.
  Other groups: `Dialogs`, `Galleries`, `Files`, `Sets`, `Search`, `Tagging`,
  `ImageGrouping`, `Settings`; namespaces match folders.
  `ViewModelBase` stays at the root; `ViewLocator` finds views by short name in `Views`.
- Code-behind is only for input, the visual tree, and operations unavailable through normal bindings
  (for example, `AutoCompleteBox.ItemFilter` / `TextSelector`).
  For `DataGridColumn` without a `DataContext`, use `Bind(...)` with an explicit `Source`;
  do not move visibility decisions there.
- `Files` stores rows; `FilesView` (`DataGridCollectionView`) provides the view and sorting;
  `FileInfoViewModel` contains the group name, order, and tooltip.
  Preserve `_filesRequestVersion` / `_setsRequestVersion`: late responses must not overwrite
  new content, a search reset, or groups. Publishing even empty groups increments the version.
- `DialogOverlayViewModel` stores the stack; `ViewModelBase.ShowDialogAsync` waits for closure.
  Close events use `IDialogCloseSource` (the legacy `ICloseable` is supported);
  `OverlayDialog` manages subscriptions, not individual forms. Canceled closure and temporary
  hiding preserve the subscription; successful closure removes it, and showing again restores it.
- Shared components bind supplied commands and properties, do not change `DataContext`,
  and do not decide whether to save or cancel.
- Native path selection uses the DI service `IPathPicker` / `PathPicker` and `StorageProvider`.
  Cancellation and non-local URIs return `null` without changing the field; handles are disposed,
  and the cancellation token is checked before and after selection. The optional dependency preserves design-time support.

## Verification

Regression coverage includes `MainWindowPanelLayoutTests`, `SliderStyleTests`, `DataGridStyleTests`,
`DialogOverlayTests`, `DialogComponentsTests`, `DialogProcessingStateTests`,
`XamlCompilationTests`, `PathPickerTests`, `DialogPathPickerTests`, and
`TaggingHotkeysDialogTests`.

`Markirator.ScreenshotTests/MainWindowScreenshotTests.cs` generates populated main
window screenshots with and without the preview, plus a variant with the gallery
context menu open, using the real theme and fonts.
Generation commands and output paths: [build.md](build.md#main-window-screenshots).

`DialogScreenshotTests` generates cropped screenshots of every application dialog,
all Settings tabs, search modes, and representative processing/error states.
It uses the real overlay host and synthetic ViewModels, checks that the title,
  content, and header actions are present, and verifies the rendered card outline.
Coverage checks require scenarios for newly introduced dialog types and Settings
tabs. Native OS pickers are excluded. See [dialog screenshots](build.md#dialog-screenshots).
