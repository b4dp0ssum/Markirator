# Building from Source

Requires the **.NET 10 SDK**. Run commands from the repository root.

The current release target is **Windows x64** (`win-x64`); prebuilt releases are
self-contained and do not require a separate .NET installation. Linux, macOS,
Windows ARM64, and x86 are not supported release targets. In particular,
`Markirator.Core` references `Sdcb.FFmpeg.runtime.windows-x64` for video frame
extraction; changing the runtime identifier alone does not provide platform support.

```bash
# Build
dotnet build MarkiratorSolution.slnx

# Run
dotnet run --project Markirator.App/Markirator.App.csproj

# Tests
dotnet test Markirator.Tests/Markirator.Tests.csproj

# Run a specific test
dotnet test Markirator.Tests/Markirator.Tests.csproj --filter "FullyQualifiedName~DeleteGalleryIntegrationTests"

# Generate main window and dialog screenshots with demo data
dotnet test Markirator.ScreenshotTests/Markirator.ScreenshotTests.csproj
```

## Main Window Screenshots

`Markirator.ScreenshotTests` uses NUnit, NSubstitute, and Avalonia Headless with
Skia rendering, following the screenshot-test approach used in NbtDevAssistant.
It renders the real `MainWindow`, application theme, and bundled fonts at 1000×620,
with explicitly resized columns: a 240 px galleries/sets panel, a 340 px files panel,
and a 420 px attributes/preview panel, independent of production column defaults.
The attributes/preview splitter is positioned to keep all demo attributes visible
in the compact frame; production window defaults are unchanged.
The demo gallery includes expanded folder and set branches with different nesting
depths, green indicators for fully tagged folders, yellow indicators for partially
tagged folders, files, attributes, and a locally drawn landscape illustration.
No working database, personal media, models, or external services are used.

The command above writes:

- `Markirator.ScreenshotTests/bin/Debug/net10.0/screenshots/main-window.png` — preview visible;
- `Markirator.ScreenshotTests/bin/Debug/net10.0/screenshots/main-window-no-preview.png` — preview hidden;
- `Markirator.ScreenshotTests/bin/Debug/net10.0/screenshots/main-window-gallery-menu.png` — preview visible and the gallery context menu opened by a simulated right-click.

For `-c Release`, replace `Debug` with `Release`. Each run overwrites the PNGs and
attaches them to its NUnit test results. README uses the checked-in
`docs/images/main-window.png`, showing the gallery context menu and preview.
Refresh it after relevant UI changes:

```powershell
dotnet test Markirator.ScreenshotTests/Markirator.ScreenshotTests.csproj --filter "FullyQualifiedName~MainWindowScreenshotTests"
Copy-Item Markirator.ScreenshotTests/bin/Debug/net10.0/screenshots/main-window-gallery-menu.png docs/images/main-window.png
```

Generated files under `bin/` are not tracked by Git.

These are screenshot-generation tests, not pixel-by-pixel baseline comparisons.
They check demo data, visible nested branches in both trees, both tag coverage
indicator colors, preview readiness, frame dimensions, and nonblank output.
The context-menu scenario also checks that right-click opens the real menu and
that its gallery actions appear in the captured window's visual tree.
Headless captures contain the client area only, without the native OS title bar.
The separate project keeps Skia rendering and application-wide styling isolated
from the lightweight UI tests in `Markirator.Tests`.

## Dialog Screenshots

The same screenshot project also generates **41 dialog PNGs** under
`Markirator.ScreenshotTests/bin/Debug/net10.0/screenshots/dialogs/`.
To generate only these and run the dialog coverage checks:

```bash
dotnet test Markirator.ScreenshotTests/Markirator.ScreenshotTests.csproj --filter "FullyQualifiedName~DialogScreenshotTests"
```

All **19 application dialog types** are covered:

| Dialog | PNG name(s), without `.png` |
|--------|----------------------------|
| Gallery editor | `gallery-editor` |
| Attribute editor / bulk addition | `attribute-editor`, `add-attributes` |
| Set editor / set picker | `set-editor`, `select-set` |
| Search | `file-search-description`, `file-search-tags`, `file-search-face` |
| WD14 | `auto-tag`, `auto-tag-processing` |
| YOLO | `yolo-tag`, `yolo-tag-processing` |
| CLIP | `clip-grouping`, `clip-grouping-fixed`, `clip-grouping-processing` |
| Similar copies | `perceptual-grouping`, `perceptual-grouping-processing` |
| LLM | `llm-describe`, `llm-describe-processing`, `llm-describe-reindexing`, `llm-describe-qdrant-starting` |
| XnView transfer | `import-to-xnview`, `import-to-xnview-processing`, `import-from-xnview`, `import-from-xnview-processing` |
| Reindex / restore | `reindex-soft`, `reindex-hard`, `restore` |
| Shortcuts | `tagging-hotkeys` |
| Confirmation / error / warning / report | `confirm`, `error`, `warning`, `processing-results` |
| Settings: all eight tabs | `settings-wd14`, `settings-yolo`, `settings-clip`, `settings-similar-copies`, `settings-llm-describe`, `settings-llm-media`, `settings-vector-search`, `settings-xnview` |

Dialogs open through the real overlay host over a synthetic main window.
The `error`, `warning`, and `processing-results` scenarios exercise three modes of
the same `ErrorDialog`. The captured PNG is cropped to the complete dialog card, including its header,
outline, and icon-only header action buttons. Tests verify that actions are in the
header, keep their commands/tooltips, and no longer occupy the dialog body.
The host is taller than the main-window screenshot
to fit Restore and Settings without clipping; production dialog sizes are unchanged.
Rendering is settled before capture, and pixel checks verify that the dialog
outline was actually rendered rather than saving a stale background frame.

Parameters, reports, restore matches, and progress are synthetic. Tests verify
that neither service operations nor native path pickers are called and that
settings are not saved. Native OS file/folder pickers are deliberately excluded.
These are generation/smoke tests, not pixel-diff baselines or an assertion that
every existing layout is visually correct.

`DialogScreenshotCases.cs` is the scenario catalog. Coverage tests discover
concrete `OverlayDialog` subclasses and Settings tabs, so adding a new dialog or
tab without a screenshot scenario fails the suite.

## Release Build

Create a release build packaged as a ZIP:

```powershell
.\build-release.ps1                 # -> build\release\Markirator-<version>-<date>.zip
.\build-release.ps1 -SkipArchive    # only the build\release\publish directory
.\build-release.ps1 -IncludeModels # ZIP with models, without asking
.\build-release.ps1 -IncludeModels:$false # ZIP without models, without asking
```

Before creating the ZIP, the script asks whether to include the `models/`
directory; Enter defaults to **no**. Answer `y`/`yes` or `n`/`no`.
Use `-IncludeModels` or `-IncludeModels:$false` to set the choice explicitly
(required for noninteractive automation). This only filters ZIP contents:
models remain in `publish/models/` and in the repository. With `-SkipArchive`,
no question is asked and the publish output is unchanged.
Excluding this directory does not remove models embedded in dependencies such
as FaceONNX. The model installer is included regardless of the choice.

The publish directory and ZIP include the project's `LICENSE` (AGPL-3.0).
The version-only grant (`AGPL-3.0-only`) is stated in the bundled README.
Release packaging fails if the repository's `LICENSE` is missing.
When publishing binaries, provide access to their matching corresponding source
and clear directions next to the download, as required by the license.
Third-party license notices and source obligations must also be checked before
distributing a release; including the project license alone does not satisfy them.
See the [dependency license audit and release-compliance checklist](license-audit.md)
for the current findings, including FFmpeg source obligations and model/font notices.

Font and icon licenses are checked in under [`licenses/fonts/`](../licenses/fonts/README.md).
The release script calls `scripts/copy-font-licenses.ps1` to copy the notice bundle
to `publish/licenses/fonts/` before archiving; `-SkipArchive` keeps the same files.
It validates every file listed in `sources.json` and fails if a notice is missing
or empty. This step uses no network access and does not change font binaries.
The NUnit `FontLicensePackagingTests` exercise the copy script and ZIP contents
in temporary directories, including missing/empty notice failures; they require
PowerShell 7 (`pwsh`).
`ReleaseModelPackagingTests` also exercise the release script with a stubbed
`dotnet publish`, checking model inclusion/exclusion, answers to the prompt,
and `-SkipArchive` without building the real application.

Publishing intentionally does **not** use `PublishSingleFile` or `PublishTrimmed`:
`appsettings.json`, `nlog.config`, and the `models\` directory must be next to the executable,
and LINQ2DB / Avalonia / YoloDotNet rely on reflection.

The `models\` directory at the repository root is copied to the build output folder;
`Install-Models.ps1` also places downloaded models in that source directory.

Git hook setup and versioning rules: [versioning.md](versioning.md).
