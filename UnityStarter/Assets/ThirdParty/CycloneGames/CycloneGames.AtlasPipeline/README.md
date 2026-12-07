# CycloneGames.AtlasPipeline

English | [简体中文](README.SCH.md)

Editor pipeline for data-driven sprite import and `SpriteAtlas` (V2) generation in Unity 2022.3+. It supports incremental indexing, batched asset editing, deterministic output, and build validation.

## Features

- **Data-driven rules** — `AtlasImportRule` maps a source folder to sprite import settings (per-platform formats, compression, mipmaps, pixel art) and an atlas strategy (`PerSourceFolder` / `PerChildFolder` / `PerSprite` / `None`). Rules live in a project-owned `AtlasPipelineSettings` asset, not in code.
- **Single-pass import** — settings are applied in `OnPreprocessTexture`; the postprocessor never force-reimports, so there is no import loop.
- **GUID-tracked folders** — rule source folders are stored by GUID; renaming a folder in the Project window keeps every rule pointed at it. Path-only configurations are healed automatically.
- **Deterministic output** — rule resolution order is stable (longest folder first, keyword rank, configuration-index tiebreak); atlas keys are validated for uniqueness; packable identity is compared by `assetPath + spriteName`.
- **Incremental index** — postprocessor events update only affected atlases; full scans run only on explicit rebuilds. Editor auto-processing is time-budgeted (8 ms/frame) instead of count-based.
- **Batch-friendly** — bulk import and atlas generation run inside `AssetDatabase.StartAssetEditing`; self-triggered `projectChanged` events are suppressed to avoid full-rescan feedback loops; all dialogs degrade to `LogWarning` in batch mode.
- **Safety rails** — output folder / source folder overlap is rejected at validation; oversized sprites are reported instead of silently dropped by Unity; orphan `.spriteatlasv2` files are swept; expected atlases are verified after generation and fail the build when missing.
- **ASCII-name policy** — optional strict naming (ASCII letters/digits/`_`/`-`), enforced through a rename review flow and build validation.

## Installation

In this repository the package is stored at:

```text
Assets/ThirdParty/CycloneGames/CycloneGames.AtlasPipeline
```

Consume it as a Git UPM dependency or copy the package folder into `Packages/`. The package depends on `com.cyclone-games.logging`. Source under `Assets/` is also supported. Do not keep both an `Assets/` copy and a `Packages/` copy because duplicate assembly names conflict.

## Getting Started

The pipeline is opt-in. An unconfigured project applies no import rules, generates no atlases and
skips the build step; the package writes nothing under `Assets/`.

1. Open `Tools/CycloneGames/Atlas Pipeline/Open Atlas Pipeline`.
2. Press **Create Default Configuration** in the setup panel, or use
   `Tools/CycloneGames/Atlas Pipeline/Create Default Configuration`. Use
   **Create at Custom Path...** when the settings asset must live elsewhere under `Assets/`.
3. A default setup writes `Assets/Editor/AtlasPipeline/AtlasPipelineSettings.asset` and stores
   `Assets/Editor/AtlasPipeline/AtlasPipelineManifest.txt` and
   `Assets/Editor/AtlasPipeline/AtlasRules` in that asset. A custom settings path derives adjacent
   defaults. Commit the settings asset, manifest, and rule assets.
4. Configure import rules (drag source folders from the Project view).
5. Use `Apply Importers` to write import settings, `Rebuild Index` to rescan, and `Regenerate Atlases` to (re)build every configured atlas.

Select the settings asset to edit pipeline behavior, project paths, naming, packing defaults, rule assets, and exclusions in its custom Inspector. Use the pipeline window for per-rule authoring.

Atlases are written below `Output Atlas Folder` in the settings asset.

Delete the settings asset to disable the pipeline.

## Core Concepts

`AtlasPipelineSettings` owns project-wide generation policy and the ordered list of
`AtlasRuleAsset` references. Each `AtlasImportRule` maps a source folder to sprite import settings
and an atlas strategy. Source folders are stored by GUID with a project-relative fallback path.

Rule resolution is deterministic: the longest matching source folder wins, followed by keyword
rank and configuration order. Generated atlas identity is validated for uniqueness. Runtime
Extraction rules require rectangular, unrotated, uncompressed source pages so a runtime atlas can
copy sprite regions without repacking.

## Project Paths

The project must contain exactly one `AtlasPipelineSettings` asset. The package finds it by type
anywhere under `Assets/`, so it can be moved without breaking the pipeline.

Settings, rule assets, and the manifest are editor-only configuration. Keep them below an `Editor`
folder; the default is `Assets/Editor/AtlasPipeline`. The generated atlas output is separate and
may be shipped by the Player or a content provider.

Manifest and folder paths are selected through the Inspector. Each path is stored as a GUID plus a
project-relative fallback path, so moving or renaming a referenced asset updates the resolved path.
Paths must remain under `Assets/`.

`Output Atlas Folder` uses a Folder ObjectField. If the selected folder does not exist yet,
`Create Current Folder` creates it immediately. Atlas generation also creates it on demand so a
fresh CI workspace does not require committed empty folders.

| Path | Configuration |
| --- | --- |
| Settings asset | Any path under `Assets/`; default `Assets/Editor/AtlasPipeline/AtlasPipelineSettings.asset` |
| Manifest | `Manifest Path` in the settings asset; default `Assets/Editor/AtlasPipeline/AtlasPipelineManifest.txt` |
| Rule assets | Any path under `Assets/`; `Default Rule Folder` only controls new-rule creation and inline-rule migration |

## Workflow

1. Create one `AtlasPipelineSettings` asset.
2. Add `AtlasRuleAsset` entries and assign their source folders.
3. Apply import settings, rebuild the index, then regenerate atlases.
4. Enable Runtime Extraction only on rules whose sprites must also be consumed by `DynamicAtlas`.
5. Run build validation before producing a player or content package.

## Runtime Extraction (DynamicAtlas)

Most atlases are purely static content and should keep the render-optimal defaults: rotation on, tight packing on, and a compressed per-platform format. A small number of atlases need their sprites consumed by a runtime `DynamicAtlas` (see the [CycloneGames.DynamicAtlas package documentation](../CycloneGames.DynamicAtlas/Documentation~/DynamicAtlas.md)), which requires rectangular, unrotated, uncompressed source geometry. Enabling **Runtime Extraction (DynamicAtlas)** on a rule applies that requirement as a one-click preset instead of hand-tuning three separate fields.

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

```text
Assets/Build/Editor/BuildPipeline/Integrations/AtlasPipeline/
```

It registers the CycloneGames provider for the generic `atlas-pipeline` step. The adapter resolves
this package by reflection, so the integration assembly does not reference
`CycloneGames.AtlasPipeline.Editor`. Add the invocation to `BuildData.asset` and make the
consuming `asset-content` or `player` invocation depend on it.

## Testing

EditMode tests (NUnit) live under `Tests/Editor/` and cover the pure logic: naming policy, rule matching, platform format mapping, PNG/JPEG header parsing, GUID-following folder references, and rotation policy. Run them from `Window > General > Test Runner`.

## Naming Conventions

- Assembly: `CycloneGames.AtlasPipeline.Editor`
- Namespace: `CycloneGames.AtlasPipeline`
- Settings asset (project-owned): exactly one anywhere under `Assets/`; default path is
  `Assets/Editor/AtlasPipeline/AtlasPipelineSettings.asset`
