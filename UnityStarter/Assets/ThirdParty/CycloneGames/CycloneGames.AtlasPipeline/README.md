# CycloneGames.AtlasPipeline

[English | 简体中文](README.SCH.md)

Data-driven sprite import and `SpriteAtlas` (V2) generation pipeline for Unity 2022.3+. Designed for large 2D projects: deterministic output, incremental indexing, batch-friendly asset editing, zero-allocation hot paths, and build-time validation.

## Highlights

- **Data-driven rules** — `AtlasImportRule` maps a source folder to sprite import settings (per-platform formats, compression, mipmaps, pixel art) and an atlas strategy (`PerSourceFolder` / `PerChildFolder` / `PerSprite` / `None`). Rules live in a project-owned `AtlasPipelineSettings` asset, not in code.
- **Single-pass import** — settings are applied in `OnPreprocessTexture`; the postprocessor never force-reimports, so there is no import loop.
- **GUID-tracked folders** — rule source folders are stored by GUID; renaming a folder in the Project window keeps every rule pointed at it. Legacy path-only configs are healed automatically.
- **Deterministic output** — rule resolution order is stable (longest folder first, keyword rank, configuration-index tiebreak); atlas keys are validated for uniqueness; packable identity is compared by `assetPath + spriteName`.
- **Incremental index** — postprocessor events update only affected atlases; full scans run only on explicit rebuilds. Editor auto-processing is time-budgeted (8 ms/frame) instead of count-based.
- **Batch-friendly** — bulk import and atlas generation run inside `AssetDatabase.StartAssetEditing`; self-triggered `projectChanged` events are suppressed to avoid full-rescan feedback loops; all dialogs degrade to `LogWarning` in batch mode.
- **Safety rails** — output folder / source folder overlap is rejected at validation; oversized sprites are reported instead of silently dropped by Unity; orphan `.spriteatlasv2` files are swept; expected atlases are verified after generation and fail the build when missing.
- **ASCII-name policy** — optional strict naming (ASCII letters/digits/`_`/`-`), enforced through a rename review flow and build validation.

## Installation

This repository embeds the package in `Packages/`:

```json
"com.cyclone-games.atlas-pipeline": "file:CycloneGames.AtlasPipeline"
```

For a standalone UPM distribution, copy the `CycloneGames.AtlasPipeline` folder into your project's `Packages/` directory or host it as a git dependency. The package has no external dependencies.

**Using the folder directly under `Assets/`** is also supported: place the pipeline folder (including its asmdef) anywhere under `Assets/`, then add `BUILD_PIPELINE_HAS_ATLAS_PIPELINE` to *Scripting Define Symbols* so the build integration compiles. The UPM form needs no such step — see the build integration README for the full conditional-compilation matrix. Do not keep both an `Assets/` copy and a `Packages/` copy at the same time (duplicate assembly names conflict).

## Getting Started

The pipeline is opt-in. An unconfigured project applies no import rules, generates no atlases and
skips the build step; the package writes nothing under `Assets/`.

1. Open `Tools/CycloneGames/Atlas Pipeline/Open Atlas Pipeline`.
2. Press **Create Default Configuration** in the setup panel, or use
   `Tools/CycloneGames/Atlas Pipeline/Create Default Configuration`.
3. The setup writes `Assets/Settings/AtlasPipelineSettings.asset` and the default `UI` / `Scene`
   rules under `Assets/Settings/AtlasRules/`. Commit them so CI and teammates use the same
   configuration.
4. Configure import rules (drag source folders from the Project view).
5. Use `Apply Importers` to write import settings, `Rebuild Index` to rescan, and `Regenerate Atlases` to (re)build every configured atlas.

Atlases are generated into `Assets/Settings`-adjacent content folders — the exact location is configured by `Output Atlas Folder` in the settings asset.

Delete the settings asset to disable the pipeline.

## Runtime Extraction (DynamicAtlas)

Most atlases are purely static content and should keep the render-optimal defaults: rotation on, tight packing on, and a compressed per-platform format. A small number of atlases need their sprites consumed by a runtime `DynamicAtlas` (see the [CycloneGames.DynamicAtlas package documentation](../CycloneGames.DynamicAtlas/Documents~/DynamicAtlas.md)), which requires rectangular, unrotated, uncompressed source geometry. Enabling **Runtime Extraction (DynamicAtlas)** on a rule applies that requirement as a one-click preset instead of hand-tuning three separate fields.

### Choosing an atlas strategy

| Content | Recommended path |
| --- | --- |
| Static UI known at build time | Build-time `SpriteAtlas` with default settings (rotation, tight packing, compression) |
| Runtime-downloaded or live-service images | Feed loose or remote textures directly to `DynamicAtlasService` at runtime (`CycloneGames.DynamicAtlas` package) |
| Mixed: authored sprites that must also enter a runtime atlas | Enable the Runtime Extraction preset on the rule |

### Runtime Extraction preset

Enable **Runtime Extraction (DynamicAtlas)** in the rule Inspector. The preset hard-forces rotation off, tight packing off, and the platform format `RGBA32`; the managed fields become read-only (labeled *Managed by preset*). When the preset is off but the current configuration would be rejected by a runtime atlas, the Inspector shows a hint with a one-click fix button. `pixelArt` rules behave the same way: they disable both rotation and tight packing.

### Atlas readability

The global **Atlas Readable** setting (Packing panel, *Runtime Access* section) keeps every generated atlas texture readable from CPU code. It is off by default so atlases stay GPU-only on the fast path; enable it only for projects that explicitly need CPU readback of atlas pages.

### Build-time validation

`RunForBuild` validates the rotation-off / tight-packing-off / `RGBA32` triplet for every atlas whose rule enables Runtime Extraction and fails the build on any violation, so a misconfigured atlas surfaces at build time instead of at the first runtime acquisition.

## Build Integration

The package itself has no dependency on the project's Build module. A thin `IBuildStep` adapter lives at:

```
Assets/Build/Editor/BuildPipeline/Integrations/AtlasPipeline/
```

It registers the `cyclonegames-atlas-pipeline` build step and compiles only while the package is present (guarded by a `versionDefines` on `com.cyclone-games.atlas-pipeline`). Add it to your `BuildData.asset` recipe as a prerequisite of `asset-content`.

## Testing

EditMode tests (NUnit) live under `Tests/Editor/` and cover the pure logic: naming policy, rule matching, platform format mapping, PNG/JPEG header parsing, GUID-following folder references, and rotation policy. Run them from `Window > General > Test Runner`.

## Naming Conventions

- Assembly: `CycloneGames.AtlasPipeline.Editor`
- Namespace: `CycloneGames.AtlasPipeline`
- Settings asset (project-owned): `Assets/Settings/AtlasPipelineSettings.asset`
