# Manual Annotation

Manual annotation applies to indexed images. A `UserRate` rating
replaces the previous one; custom tags are added without duplicating identical pairs;
other values with the same name are preserved (except for the single `UserRate` rating).

When exporting to XnView, the `UserRate` attribute is transferred to the image rating, not to tags:
`1…5` means stars, and `0` clears the rating. Without `UserRate`, the XnView rating remains unchanged.
Invalid or conflicting ratings are skipped with a warning in the report.

Shortcuts for ratings and custom tags are configured in `ManualTagging.Hotkeys`
in `appsettings.json` next to the executable.

Open **Manual tagging shortcuts** from the toolbar to edit custom shortcuts.
Use the plus button in the dialog header to add a row and the trash button to
remove one. Hover over the header's **?** button for shortcut instructions.
Click a shortcut field and press the desired keys, then enter
the tag name and value. The header's checkmark icon (**Save**) applies the changes;
the cross icon (**Cancel**) discards them. Both are borderless, icon-only buttons with tooltips,
placed first, followed by a vertical separator, the plus button, and help.
The table fills the dialog content without outer margins.
