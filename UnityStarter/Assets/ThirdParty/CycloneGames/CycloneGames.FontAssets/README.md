# CycloneGames.FontAssets

[English](README.md) | [简体中文](README.SCH.md)

`CycloneGames.FontAssets` contains text assets for building bounded
TextMeshPro font atlases. The package has no C# assembly and does not create or
own font assets at runtime.

## Features

The `CharacterCollection/` directory contains UTF-8 files for Latin,
Simplified Chinese, Traditional Chinese, Japanese, and Korean text.

| File | Intended coverage |
| --- | --- |
| `latin.txt` | Latin letters, digits, and common punctuation |
| `chinese_amount_3500_with_symbols.txt` | Common Simplified Chinese text |
| `chinese_amount_7000_with_symbols.txt` | Broader Simplified Chinese coverage |
| `chinese_all_with_symbols.txt` | Largest bundled Simplified Chinese set |
| `chinese-traditional.txt` | Traditional Chinese coverage |
| `ja.txt` | Japanese coverage |
| `ko.txt` | Korean coverage |

The files contain no BOM. Most are stored as one line; `ja.txt` contains line
breaks. Treat these files as curated input data, not as a complete Unicode
database.

## Installation

The package manifest is `com.cyclone-games.fontassets` with package version
`1.0.0`. Install it as a local UPM package or keep the package directory in
the Unity project's `Assets/`.

There is no asmdef reference to add. Import the package before opening
TextMeshPro's Font Asset Creator.

## Quick start

1. Open **Window > TextMeshPro > Font Asset Creator** in Unity `2022.3.62f3`.
2. Set **Source Font File** to an imported OTF or TTF that contains the target
   scripts.
3. Set **Character Set** to **Characters from File**.
4. Set **Character File** to one file under `CharacterCollection/`.
5. Choose atlas settings, generate the atlas, and inspect the missing-glyph
   report before saving the `TMP_FontAsset`.

The source font and generated font asset belong to the project. This package
only supplies the character file.

## Core concepts

### Source font

The source font determines which glyphs can be rasterized. A collection cannot
add coverage that the font does not contain. Check the font license and the
target language before using it in a build.

### Character collection

A collection limits atlas population to a curated input set. It does not
normalize text, replace game text, or guarantee that every player-entered
character is present.

For custom text, copy a collection into a project-owned path, add the required
characters, and keep that copy under the project's normal asset review.

### Atlas population

Static atlases contain glyphs added at authoring time. Dynamic atlases can add
glyphs from a source font later. A dynamic atlas therefore has different
runtime loading and memory behavior from a static atlas; measure the produced
asset in the target Unity build rather than inferring memory from text-file
size.

## First workflow: create a localized font asset

For English UI, start with `latin.txt`. For Simplified Chinese, choose the
smallest bundled collection that covers the reviewed game strings. Use the
same source font and sampling settings across all language assets that must
share metrics.

After generation:

1. Confirm the preview contains the expected script.
2. Check TextMeshPro's missing-character output.
3. Save the generated asset in a project-owned directory.
4. Assign it to the `TMP_FontAsset` field used by the matching UI context.
5. Test long strings, punctuation, and player-entered text in Play Mode.

## Progressive workflows

### Add project-specific characters

Copy the closest collection into a project-owned editor or content directory.
Append the required characters, regenerate the font asset, and add a regression
string containing those characters.

### Combine collections

A multi-language atlas can be generated from a project-owned combined file.
Build the combined set as a `HashSet<char>` during an Editor workflow, then
choose an atlas size that fits the actual font and target platform. Keep
per-language assets when a combined atlas is not justified.

### Validate game text

Collect all localized strings used by the feature and compare their characters
with the generated font asset. Treat missing characters as an authoring error.
TextMeshPro warnings in Play Mode are a last check; they should not be the only
coverage test.

## Lifecycle and threading

Font asset creation is an Editor workflow. The package does not load files,
create textures, or mutate assets at Runtime. Unity owns import, asset
serialization, atlas textures, and their lifetime.

## Diagnostics and limitations

| Symptom | Check |
| --- | --- |
| Missing-glyph warning | The source font or selected collection lacks the character |
| Atlas generation is incomplete | Atlas size, sampling size, padding, or multi-atlas settings are insufficient |
| Wrong glyph shape or no glyph | The selected source font does not cover the script |
| Build differs from the Editor | Generated asset placement, import settings, or loading owner differs |

This package does not provide a runtime loader, fallback font chain, text table,
or automatic atlas regeneration.

## Validation

For this data-only package:

1. Confirm every `CharacterCollection/*.txt` file exists and is imported as a
   `TextAsset`.
2. Confirm the package has no C# or asmdef and therefore no EditMode test
   assembly.
3. Open each target collection in Font Asset Creator and inspect the generated
   missing-character output.
4. Run Markdown link, code-fence, and package-path checks from the repository
   quality review.

## References

- [TextMeshPro documentation](https://docs.unity3d.com/Packages/com.unity.textmeshpro@3.0/manual/index.html)
