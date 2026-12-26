# Font and Icon Notices

Markirator includes third-party fonts and icon glyphs. They retain their own
licenses and are not relicensed under Markirator's AGPL-3.0-only license.
The accompanying texts preserve the upstream license terms and notices.
No endorsement by the font or icon authors is implied.

## Fira Code Nerd Font Propo

The bundled Regular and Bold TTF files are from
[Nerd Fonts v3.4.0](https://github.com/ryanoasis/nerd-fonts/releases/tag/v3.4.0),
based on [Fira Code 6.2](https://github.com/tonsky/FiraCode).

- Copyright 2014-2021 The Fira Code Project Authors, as recorded in the fonts.
- Nerd Fonts copyright (c) 2014 Ryan L McIntyre.
- Fira Mono is a trademark of The Mozilla Corporation.
- The base font is licensed under SIL OFL-1.1; Nerd Fonts supplies the patched
  font with additional glyphs from the projects credited below.
- See [FiraCode-LICENSE.txt](FiraCode-LICENSE.txt) and
  [NerdFonts-LICENSE.txt](NerdFonts-LICENSE.txt).

Nerd Fonts performs the upstream glyph selection, conversion, scaling, and
codepoint remapping. Markirator redistributes the patched font files without
further modification. Separate glyph-source terms and attributions are preserved
below; the base font's license does not replace them.

## Glyph sources in Nerd Fonts

The complete font files are distributed, not just the glyphs currently displayed
by the application. This list therefore credits the glyph sets available in
the upstream patched fonts.

| Source | Attribution | License / accompanying notice |
|--------|-------------|-------------------------------|
| [Codicons](https://github.com/microsoft/vscode-codicons) | Microsoft and contributors | [CC-BY-4.0](glyphs/Codicons-LICENSE.txt) |
| [Devicon](https://github.com/devicons/devicon/tree/v2.16.0) | Copyright (c) 2015 konpa; Devicon contributors | [MIT](glyphs/Devicon-LICENSE.txt) |
| [Vorillaz Devicons](https://github.com/vorillaz/devicons) | Theodore Vorillas and contributors | [MIT](glyphs/VorillazDevicons-LICENSE.txt) |
| [Font Awesome](https://github.com/FortAwesome/Font-Awesome/tree/6.5.1) | Fonticons, Inc. | [Upstream notice](glyphs/FontAwesome-LICENSE.txt): CC-BY-4.0 for SVG/JS icons, OFL-1.1 for fonts, MIT for code |
| [Font Awesome Extension](https://github.com/AndreLZGava/font-awesome-extension) | Copyright (c) 2017 André Luiz Gava | [MIT](glyphs/FontAwesomeExtension-LICENSE.txt) |
| [Font Logos](https://github.com/Lukas-W/font-logos) | Copyright (c) 2014-2024 Lukas W, as recorded in the upstream glyph font | [Unlicense](glyphs/FontLogos-LICENSE.txt) |
| [IEC Power Symbols](https://github.com/jloughry/Unicode) | Copyright (c) 2013 Joe Loughry | [MIT](glyphs/IECPowerSymbols-LICENSE.txt) |
| [Material Design Icons](https://pictogrammers.com/library/mdi/) | Pictogrammers and contributors | [Pictogrammers notice](glyphs/MaterialDesign-LICENSE.txt) and [Apache-2.0](Apache-2.0.txt) |
| [Seti UI](https://github.com/jesseweed/seti-ui) and Nerd Fonts original glyphs | Copyright (c) 2014 Jesse Weed; Ryan L McIntyre and Nerd Fonts contributors | [Seti MIT](glyphs/SetiUI-LICENSE.txt) and [Nerd Fonts notice](NerdFonts-LICENSE.txt) |
| [Octicons](https://github.com/primer/octicons) | GitHub, Inc. | [MIT](glyphs/Octicons-LICENSE.txt) |
| [Pomicons](https://github.com/gabrielelana/pomicons) | Copyright (c) 2021 Gabriele Lana; reserved font name Pomicons | [OFL-1.1](glyphs/Pomicons-LICENSE.txt) |
| [Powerline Extra Symbols](https://github.com/ryanoasis/powerline-extra-symbols) | Copyright (c) 2016 Ryan L McIntyre | [MIT](glyphs/PowerlineExtra-LICENSE.txt) |
| [Powerline Symbols](https://github.com/powerline/powerline) | Copyright 2013 Kim Silkebækken and other contributors | [MIT-style notice](glyphs/PowerlineSymbols-LICENSE.txt) |
| [Weather Icons](https://github.com/erikflowers/weather-icons) | Erik Flowers and Lukas Bischoff (v1 artwork), as recorded in the upstream font | [OFL-1.1](glyphs/WeatherIcons-LICENSE.txt) |

Font Awesome in this Nerd Fonts version is assembled upstream from selected
6.5.1 SVG icons; retain the CC-BY-4.0 attribution and license as well as the
upstream font notice. The Codicons file includes the full CC-BY-4.0 terms.
Brand glyphs remain trademarks of their respective owners; inclusion does not
grant trademark rights or imply endorsement.

## Inter

[Inter](https://github.com/rsms/inter), designed by Rasmus Andersson and the Inter
Project contributors, is embedded in `Avalonia.Fonts.Inter` 11.3.12.
The TTF assets in that Avalonia release identify version
`3.019;git-0a5106e0b` and copyright 2020 The Inter Project Authors.

The font is licensed under **SIL OFL-1.1**, separately from the Avalonia wrapper's
MIT license. "Inter" is a trademark of Rasmus Andersson.
See [Inter-LICENSE.txt](Inter-LICENSE.txt), taken from the matching Inter commit.

## Distribution and maintenance

`build-release.ps1` copies this entire notice bundle into `licenses/fonts/`
beside the executable, including in the ZIP and with `-SkipArchive`.
No network access or font downloads are needed to copy these checked-in files.
The original Fira Code license alongside the TTF assets is also retained.

[sources.json](sources.json) records the source URL for each accompanying text.
Nerd Fonts copies are pinned to its v3.4.0 commit; supplemental glyph licenses
come from the named source projects. Keep upstream terms intact, including
their original notices and any placeholders present in upstream copies.
When updating fonts or the Avalonia font package, review and refresh this bundle.
This bundle covers fonts/icons, not every third-party dependency in the application.
