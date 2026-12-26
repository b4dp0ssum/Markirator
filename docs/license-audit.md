# Dependency License Audit

**Audit date:** 2026-12-27. **Project license:** AGPL-3.0-only.
**Source baseline:** `1add9a4` (`develop`), with the pending project-license changes.

## Result

No license incompatibility was established for the **application package
dependencies in their current composition**. The reviewed MIT, BSD, Apache-2.0,
LGPLv3, and GPLv3 grants can be used with the project's AGPLv3 license, subject
to their individual obligations. One legacy test-only metadata package,
Microsoft.NETCore.Platforms 1.1.0, contains restrictive Microsoft .NET Library
terms rather than MIT and must not be treated as AGPL-covered material.
This is not a blanket clearance of all restored packages, embedded components,
or models.

**The current release packaging is not ready for a license-complete binary
distribution.** It includes the project license and the font/icon notice bundle
in [`licenses/fonts/`](../licenses/fonts/README.md), but does not yet assemble
the other dependency notices or matching corresponding-source distribution
for copyleft dependencies.

Publishing original source and distributing a self-contained Windows ZIP are
different activities. Most NuGet binaries and downloaded models are not tracked
by Git, but the patched fonts and Avalonia logo are already in the source tree.
Font notices are now included in the repository and release packaging; logo
provenance remains a separate review item.

This is an engineering compliance review, not a legal opinion. Items marked
unresolved are evidence gaps, not findings that use is necessarily prohibited.

## Scope and method

- Restored all four projects with `dotnet restore MarkiratorSolution.slnx -r win-x64`.
- Inspected **94 unique package/version pairs** across the restored graphs:
  App 76, Core 37, Tests 93, ScreenshotTests 92. These counts overlap.
- Read exact installed `.nuspec` metadata, file-based license texts, legacy
  license-URL packages, and representative native third-party notices.
- Inspected FFmpeg's embedded build/license strings without executing its DLLs.
- Read FaceONNX's actual managed embedded-resource keys without executing it.
- Inspected bundled font metadata, pinned upstream source where available,
  model cards for all installer WD14 choices, and the pinned CLIP model card.
- Reviewed `build-release.ps1`, model-copy rules in the App project,
  `Install-Models.ps1`, tracked assets, and the existing local publish directory.
- The existing self-contained publish reports `.NET 10.0.16`; its runtime-pack
  license and third-party notice files were inspected separately from the 94
  package/version pairs.
- No dependencies were upgraded/replaced, no license grants were changed, and
  no new release ZIP was built. This is not a full native-code SBOM, training-data
  rights audit, patent analysis, or verification of arbitrary user-provided models.

The [complete NuGet inventory](dependency-licenses.md) records all 94 pairs,
declared licenses, direct references, and restored-project membership.
It deliberately distinguishes declaration from a reviewed licensing conclusion.
Restore graphs include build/debug/test and other-platform packages; membership
does **not** prove that an asset ships in a Windows Release ZIP.

### Reproduce the inventory

From the repository root, using PowerShell 7:

```powershell
dotnet restore MarkiratorSolution.slnx -r win-x64
pwsh -File scripts/export-license-inventory.ps1
```

The exporter reads the restored graph and exact installed package metadata; it
does not download license texts, make compatibility decisions, or modify packages.
Re-run the review when versions, target runtime, publish settings, models, or
installer sources change. Without dependency lock files, SDK/runtime pinning,
and immutable model revisions, a future restore/install is not the same snapshot.

## Findings and required actions

| Priority | Finding | Action before distribution |
|----------|---------|----------------------------|
| High: binary release | Native FFmpeg is a GPLv3 build, not a generic LGPL build | Supply GPL text, attribution, matching FFmpeg and incorporated-library sources, patches, and build information; do not rely on an unrelated source tarball |
| High: binary release | Notices for dependencies other than fonts are not assembled into the ZIP | Extend the existing font notice bundle with transitive native components and the self-contained runtime |
| High: model evidence | FaceONNX embeds five model resources, with incomplete per-model provenance | Preserve the upstream MIT grant and obtain/record the original weight provenance and any additional applicable notices/terms |
| Completed: font notices | Fira Code, Nerd Fonts glyph sources, and Inter notices are checked in and copied into releases | Keep `licenses/fonts/` in sync when changing fonts or the Avalonia font package |
| Medium: binary release | Optional models are copied from local `models/` during publishing | Inventory actual weights in the ZIP and attach model licenses/cards, version/provenance, and required source/export information |
| Medium: installer | WD14 uses `main`, YOLO export tooling is not version-pinned, Qdrant uses `latest` with a fallback | Pin/record revisions and versions and retain license evidence for what was actually installed |
| Medium: branding asset | The application still uses `avalonia-logo.ico` | Establish the asset's redistribution/branding terms or replace it with an original project icon |
| Conditional: test-package redistribution | Microsoft.NETCore.Platforms 1.1.0 contains restrictive Microsoft .NET Library terms | Keep this test-only restore metadata out of application/source bundles; review separately if redistributing the package itself |
| Separate security issue | Restore reports six ImageSharp advisories, including high severity | Review/upgrade separately, then repeat licensing checks for the selected replacement version |

The font-notice packaging follow-up is implemented and tested separately from
the inventory; the other actions remain outstanding.

## License review

### Ordinary managed dependencies

The App/Core dependencies below have permissive package-level grants, except
for the separately discussed FFmpeg and ImageSharp cases:

| Dependency | Resolved version | Reviewed/declared license | Notes |
|------------|------------------|---------------------------|-------|
| Avalonia, Desktop, DataGrid, Fluent theme, Diagnostics and related packages | 11.3.12 | MIT | Diagnostics is excluded by the Release project settings; font contents have separate terms |
| Avalonia.BuildServices | 11.3.2 | MIT | Build tooling; do not mistake restore presence for redistribution |
| CommunityToolkit.Mvvm | 8.2.1 | MIT | Preserve its license and applicable `ThirdPartyNotices.txt` |
| FaceONNX | 4.1.1.2 | MIT | File-based grant verified; embedded weights discussed below |
| UMapx | 7.5.1.3 | MIT | File-based grant verified |
| FFMediaToolkit | 4.8.1 | MIT | Does not relicense its FFmpeg bindings/native libraries |
| HdbscanSharp | 3.0.1 | MIT | Legacy URL metadata; license checked at the package's repository commit |
| linq2db, linq2db.SQLite | 6.2.1 | MIT | Preserve attribution; SQLite native code is a separate layer |
| Microsoft.Data.Sqlite and Core | 10.0.5 | MIT | SQLitePCLRaw package terms remain applicable |
| Microsoft.Extensions.* | 10.0.5, Logging also 10.0.0 | MIT | Preserve applicable package notices |
| Microsoft.ML.OnnxRuntime and Managed | 1.23.0 | MIT | Native bundled material has additional notices |
| OpenAI | 2.7.0 | MIT | SDK license does not license a remote model or service |
| Qdrant.Client | 1.16.1 | Apache-2.0 | Client and server are distinct components |
| SQLitePCLRaw bundle/core/provider/native library packages | 2.1.14 | Apache-2.0 | SQLite engine itself is public domain; package/wrapper terms are not replaced by that fact |
| YoloDotNet | 4.2.0 | MIT | Distinct from Ultralytics tooling/weights |
| YoloDotNet.ExecutionProvider.Cpu | 1.1.0 | MIT | Does not change model or ONNX Runtime licensing |
| NLog.Extensions.Logging | 6.1.3 | BSD-2-Clause | Preserve copyright, conditions, and disclaimer |
| NLog | 6.1.3 | BSD-3-Clause | Preserve notices and non-endorsement condition |
| Tmds.DBus.Protocol | 0.21.3 | MIT | No package-level AGPL incompatibility identified |

Other restored permissive dependencies, including MicroCom.Runtime,
Google.Protobuf (BSD-3-Clause), Grpc.* (Apache-2.0), System.ClientModel,
System.Memory.Data, System.Numerics.Tensors, and the System.* packages are listed
individually in the inventory. MIT/Apache/BSD are not notice-free licenses:
preserve the actual upstream copyright and license texts, applicable NOTICE
content, and any change notices required for modified material.

### ImageSharp 3.1.12

The exact package contains **Six Labors Split License v1.0, June 2022**.
Section 2 grants **Apache-2.0** when the library is consumed in software licensed
under an Open Source or Source Available license. The AGPL-licensed Markirator
project satisfies that stated open-source criterion; this use does not depend on
the separate revenue-threshold criterion.

For this project, identify the granted license as **Apache-2.0** in distribution
documentation, as the split-license text instructs, and provide its required
license/notices. The inventory preserves the original `file: LICENSE` metadata
as evidence; that is not a finding that a commercial license is required.
Do not assume these exact terms for a newer ImageSharp major version.

Evidence: the installed package `LICENSE` and
[the exact v3.1.12 upstream text](https://github.com/SixLabors/ImageSharp/blob/v3.1.12/LICENSE).

### FFmpeg: three different license layers

| Layer | Package/version | License evidence |
|-------|-----------------|------------------|
| High-level C# wrapper | FFMediaToolkit 4.8.1 | MIT in `.nuspec` |
| Generated C# bindings | FFmpeg.AutoGen 7.1.1 | Package `LICENSE.txt` is GNU LGPL version 3 |
| Native DLL distribution | Sdcb.FFmpeg.runtime.windows-x64 7.1.0 | `.nuspec` declares `GPL-3.0-only` |

The exact native `avutil-59.dll` also contains:

```text
FFmpeg version n7.1-58-g10aaf84f85-20241215
--enable-gpl --enable-version3 --enable-shared --disable-static
libavutil license: GPL version 3 or later
```

The full configuration enables `libx264`, `libx265`, and many other external
libraries, with `--pkg-config-flags=--static`. Shared FFmpeg DLLs therefore do
not imply that their incorporated dependencies are all dynamically linked.
The observed configuration disables `libfdk-aac` and does not contain
`--enable-nonfree`; this alone is not an exhaustive audit of the external libraries.

There is a metadata/binary wording difference: package `GPL-3.0-only` versus
FFmpeg's embedded "version 3 or later". Version 3 is common to both, so no AGPLv3
incompatibility follows from that difference. Do not silently relabel the entire
NuGet distribution as "or later" without confirming its full contents.

AGPLv3 section 13 and GPLv3 section 13 permit their combination; the GPL
component keeps its own terms. LGPLv3 bindings also retain their applicable
license and notice requirements. Publishing only Markirator's own source does
not by itself discharge FFmpeg/FFmpeg.AutoGen source obligations.

Before distributing binaries:

1. Include the relevant GPLv3 and LGPLv3 license texts and copyright notices.
2. Provide access to matching corresponding source, applicable patches, build
   scripts/configuration, and the incorporated dependencies required by those
   terms. The embedded commit identifier is a starting point, not a complete
   source bundle.
3. Preserve the ability to replace/relink the LGPL library as required by the
   selected LGPL compliance route; do not add contrary reverse-engineering bans.
4. Put clear matching-source directions next to the binary download. A generic
   link to a changing upstream repository is not a verified matching-source offer.
5. Keep codec patent/trademark questions separate from copyright licensing.

Evidence: installed `.nuspec` and license files; native binary strings;
[FFmpeg legal guidance](https://ffmpeg.org/legal.html);
[the native package's project](https://github.com/sdcb/FFmpeg.AutoGen);
[GPLv3](https://www.gnu.org/licenses/gpl-3.0.html) and
[AGPLv3](https://www.gnu.org/licenses/agpl-3.0.html), particularly section 13.

Audit fingerprints (SHA-256):

```text
avutil-59.dll:
1BE5A0CE5E1FAC83B963ADC05DD15019EE0195615DEB03F3CB8E950221C6B467
FaceONNX.dll (4.1.1.2):
33CC9AF84CF7A5DDE30F0C7498B261D9865FB6DFD99388D0CDBB0F3569E1B8E9
```

### Native graphics, inference, SQLite, and the .NET runtime

- **Avalonia.Angle.Windows.Natives 2.1.25547.20250602:** its actual package
  `LICENSE` has BSD-3-Clause-style redistribution and non-endorsement terms.
  Include this text; do not call ANGLE MIT merely because Avalonia is MIT.
- **SkiaSharp 3.119.1 / native Win32 3.119.1:** wrapper package license is MIT;
  native Skia and incorporated components have separate notices. The package's
  `THIRD-PARTY-NOTICES.txt` includes BSD-style Skia/ANGLE, Old MIT HarfBuzz, Apache,
  and other material. Retain the full applicable notice bundle.
- **HarfBuzzSharp 8.3.1.1 and native packages:** wrapper is MIT; preserve the
  native package `LICENSE.txt` and `THIRD-PARTY-NOTICES.txt`, not just MIT.
- **ONNX Runtime 1.23.0:** package license is MIT; preserve `ThirdPartyNotices.txt`.
  This file also lists optional provider material such as Intel MKL with
  different conditions. Its inclusion in the notice file is not proof that MKL
  is linked into the selected CPU binary. A complete native SBOM/build mapping
  is still needed before giving clearance for every incorporated component.
- **SQLitePCLRaw 2.1.14:** preserve Apache-2.0 wrapper/package notices alongside
  any applicable native notices; SQLite's public-domain status is not a
  blanket license for all surrounding packages.
- **Self-contained .NET runtime 10.0.16:** `Microsoft.NETCore.App.Runtime.win-x64`
  has an MIT license and a separate `THIRD-PARTY-NOTICES.TXT`. This framework
  pack is outside the 94-entry NuGet inventory. The existing publish's
  `runtimeconfig.json` identifies this version. Do not infer that every
  framework pack returned by an SDK query actually ships.

The current release script copies the checked-in font notices, but does not
collect the native/runtime notice files from package roots. Their presence in
the developer's NuGet cache is not delivery to users.
The audit did not reconstruct every native library's transitive source/license
graph; no blanket native-component compatibility conclusion is asserted.

### Fonts and icon asset

**Fira Code Nerd Font Propo Regular/Bold:** tracked font README identifies
Nerd Fonts **v3.4.0**, based on Fira Code **6.2**. The font metadata states
OFL-1.1 and copyright 2014-2021 The Fira Code Project Authors. The local base-font
`LICENSE` contains an OFL-1.1 grant and an older copyright line.

OFL permits embedding and commercial redistribution with software, but the font
remains under OFL; it is not relicensed as AGPL. Preserve actual copyright and
license notices and any applicable reserved-name conditions.

Patched fonts also include glyph sources. The
[Nerd Fonts v3.4.0 license audit](https://github.com/ryanoasis/nerd-fonts/blob/v3.4.0/license-audit.md)
and [top-level license](https://github.com/ryanoasis/nerd-fonts/blob/v3.4.0/LICENSE)
identify additional attribution requirements. Check the actual glyph source
licenses, not only the summary table: for example,
[Font Awesome's bundled license](https://github.com/ryanoasis/nerd-fonts/blob/v3.4.0/src/glyphs/font-awesome/LICENSE.txt)
distinguishes OFL font files from CC-BY-4.0 SVG/JS icons and MIT code;
[Codicons](https://github.com/ryanoasis/nerd-fonts/blob/v3.4.0/src/glyphs/codicons/LICENSE.txt)
uses CC-BY-4.0. The audit table's "Unlicensed" label for Font Logos must not
automatically be read as "all rights reserved":
[its upstream currently publishes the Unlicense](https://github.com/Lukas-W/font-logos/blob/master/LICENSE).
Record the exact glyph-source revisions and applicable notices for the shipped
patched font rather than assuming a current upstream file establishes all provenance.

**Inter inside Avalonia.Fonts.Inter 11.3.12:** the NuGet package declares MIT for
its wrapper, but the included font family has
[OFL-1.1 terms](https://github.com/rsms/inter/blob/master/LICENSE.txt).
[Avalonia's exact tagged project](https://github.com/AvaloniaUI/Avalonia/blob/11.3.12/src/Avalonia.Fonts.Inter/Avalonia.Fonts.Inter.csproj)
embeds the TTF assets. Include Inter's applicable copyright and OFL text.

The checked-in [`licenses/fonts/`](../licenses/fonts/README.md) bundle now
preserves base-font and glyph-source license texts and attribution, including
Inter's license from its matching `0a5106e0b` commit (version 3.019 in Avalonia's
font metadata). The release script copies these files beside the executable,
where users can read them without extracting assembly resources. The original
font binaries and the original Fira Code license were not changed.

**`Markirator.App/Assets/avalonia-logo.ico`:** used as the application icon.
The repository does not establish a separate provenance/branding grant for this
file. Verify the origin and applicable license/trademark rules or use an original
Markirator icon; a code license does not automatically grant trademark rights.

### FaceONNX embedded models

The exact **4.1.1.2** DLL contains these keys in
`FaceONNX.Properties.Resources.resources`:

```text
depth_googlenet_slim
recognition_resnet27
landmarks_68_pfld
eye_blink_cnn
yolov5s_face
```

These are distributed even if `models/` is empty and even if only face
recognition is used by Markirator. The package's MIT text is verified.
The associated [FaceONNX.Models repository](https://github.com/FaceONNX/FaceONNX.Models)
also declares MIT (inspected at `df11c0c73f46a9a675a16432374983fc5400d43a`).

However, neither a model resource name nor a repository-wide MIT declaration
establishes the complete chain of original weight provenance. Record the
upstream origin/version and applicable rights for each embedded weight,
including any additional attribution. No noncommercial restriction was
established by the inspected FaceONNX license texts, and none is assumed merely
from a model's name. This remains a provenance gap, not a demonstrated prohibition.

The package `.nuspec` points to FaceONNX source commit
`a392ee98f5d4a35578d74d76f1b30b53b950bff7`; its resource declaration agrees with
the keys inspected in the actual DLL.

### Downloaded/exported models and external services

| Component | Evidence and applicable terms | Assessment/action |
|-----------|-------------------------------|-------------------|
| All five WD14 choices in the installer | Each current model card declares Apache-2.0 | Compatible at the declared-license level; retain license, attribution, card, exact revision, and any NOTICE material |
| Xenova CLIP ViT-B/32 | Card at pinned revision `6b7c523703ae26e39be4b03774966f8571c7f523` declares MIT | Retain model/original OpenAI attribution and MIT text when redistributing weights |
| Ultralytics YOLO26/YOLO11 models and export tooling | Ultralytics publishes AGPL-3.0 / Enterprise licensing; distinct from MIT YoloDotNet | Use the applicable AGPL route for this open-source distribution; record tooling/weight versions, sources, license notices, and ONNX export steps |
| Qdrant server | Fallback v1.19.0 has Apache-2.0 license | Separate executable, not an AGPL relicensing of Qdrant; preserve its notices if redistributing it |
| Vision/embedding server and its actual models | User-selected OpenAI-compatible endpoint; not bundled by the project | Service/model terms are separate; an API-compatible name alone is insufficient to identify a specific weight artifact/license |
| XnView MP | External user installation; no XnView executable is bundled | Integration does not grant redistribution rights for XnView |

WD14 cards checked:

- [wd-eva02-large-tagger-v3](https://huggingface.co/SmilingWolf/wd-eva02-large-tagger-v3/blob/main/README.md)
- [wd-vit-large-tagger-v3](https://huggingface.co/SmilingWolf/wd-vit-large-tagger-v3/blob/main/README.md)
- [wd-vit-tagger-v3](https://huggingface.co/SmilingWolf/wd-vit-tagger-v3/blob/main/README.md)
- [wd-swinv2-tagger-v3](https://huggingface.co/SmilingWolf/wd-swinv2-tagger-v3/blob/main/README.md)
- [wd-convnext-tagger-v3](https://huggingface.co/SmilingWolf/wd-convnext-tagger-v3/blob/main/README.md)

Additional evidence:
[pinned CLIP card](https://huggingface.co/Xenova/clip-vit-base-patch32/blob/6b7c523703ae26e39be4b03774966f8571c7f523/README.md),
[OpenAI CLIP license](https://github.com/openai/CLIP/blob/main/LICENSE),
[Ultralytics license information](https://www.ultralytics.com/license),
[Ultralytics license text](https://github.com/ultralytics/ultralytics/blob/main/LICENSE),
[Qdrant v1.19.0 license](https://github.com/qdrant/qdrant/blob/v1.19.0/LICENSE).

The installer currently downloads WD14 model/tag files and CLIP weights without
collecting their license/card files. Its WD14 URLs use `main`; YOLO export
depends on the locally installed `ultralytics`; Qdrant normally resolves `latest`.
The pinned CLIP download has a SHA-256 integrity check, but an integrity check is
not a license notice.

Local `models/` currently contains CLIP, WD EVA02 Large, its tag CSV, and
`yolo26m-cls.onnx`. These files are ignored by Git but the App project copies
them to output, including during publishing. A local release must therefore not
be described as "model-free" without inspecting its actual contents. Audit any
additional user-installed model separately. Dataset/model-card claims do not
constitute an independent audit of every training image or personality right.

### Test/build-only dependencies and legacy metadata

NUnit 3.14.0, NUnit.Analyzers 3.9.0, NUnit3TestAdapter 4.5.0,
Microsoft.NET.Test.Sdk/TestPlatform/CodeCoverage 17.8.0, and coverlet.collector
6.0.0 have MIT grants. NSubstitute 5.3.0 is BSD-3-Clause; Castle.Core 5.1.1 and
NuGet.Frameworks 6.5.0 are Apache-2.0. No package-level AGPL incompatibility was
identified. These need not be shipped just because they were restored for tests.

HdbscanSharp's legacy license URL was checked against its repository commit
`4f54dd92b69d46c474d9046f860a472aafe10431`:
[MIT text](https://github.com/doxakis/HdbscanSharp/blob/4f54dd92b69d46c474d9046f860a472aafe10431/LICENSE).
NETStandard.Library 2.0.0's actual package `LICENSE.TXT` provides an MIT grant
despite legacy URL-only metadata.

**Exception: Microsoft.NETCore.Platforms 1.1.0 is not MIT in the inspected
package.** Its `dotnet_library_license.txt` contains Microsoft .NET Library
terms, including distribution requirements, reverse-engineering restrictions,
and an "Excluded License" provision concerning source disclosure/modification.
Do not label it permissive or relicense it as AGPL.

The actual graphs place this package only in Tests/ScreenshotTests, pulled by
NETStandard.Library 2.0.0. It supplies `runtime.json` and `_._` placeholders,
not a compiled/runtime assembly, and it is absent from the App/Core graphs.
Its use as test restore metadata is therefore not an established licensing
conflict in the application binary. Do not redistribute its package or metadata
as AGPL-covered code, and review its separate terms if bundling dependency
caches or test tooling. Modernizing that legacy dependency chain is a separate
possible remediation; no package change was made here.

Do not interpret absence of an SPDX expression as absence of a license, or
infer a license solely from the publisher's name.

## Release-compliance checklist

- [x] Include font/glyph attribution and license texts in the repository and
  under `licenses/fonts/` in the publish directory and ZIP.
- [ ] Resolve icon provenance for the tracked Avalonia logo.
- [ ] Keep the legacy Microsoft.NETCore.Platforms test package out of release
  and source-dependency bundles unless its separate distribution terms are reviewed.
- [ ] Create a reviewed, accessible third-party notice/license bundle for the
  actual Release files, preserving upstream authors/copyright and full texts.
- [ ] Include GPLv3 and LGPLv3 texts and prepare matching-source access for FFmpeg,
  its incorporated components, and the generated bindings.
- [ ] Preserve applicable native ONNX/Skia/HarfBuzz/ANGLE and .NET runtime notices;
  map non-permissive optional-provider notices to actual binary contents.
- [ ] Record/resolve FaceONNX per-weight provenance and retain its MIT notice.
- [ ] Decide whether releases contain models; record exact versions, licenses,
  cards, attribution, and corresponding-source/export material where required.
- [ ] Retain Qdrant notices if bundling the server; do not treat a checked
  fallback version as an audit of every future `latest` release.
- [ ] Publish matching Markirator corresponding source with clear directions
  beside every binary release and retain the complete source/build evidence.
- [ ] Rebuild in a clean location and inspect the resulting ZIP rather than
  assuming that the NuGet cache or source tree notices were included.

## Separate restore warning

The audit restore reported these ImageSharp 3.1.12 advisories:
`GHSA-gwg2-r3hj-4w44`, `GHSA-j3p4-wp97-rph4`, `GHSA-j9gm-c75j-xc9q`,
`GHSA-jjfr-hcj7-qf5w`, `GHSA-v76p-62qx-wwq2`, and `GHSA-wmxv-xphr-5c9g`.
This is separate from license compatibility. No security fix or package update
was made as part of this licensing audit.
