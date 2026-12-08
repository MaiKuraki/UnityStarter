# Addressables Integration

English | [简体中文](README.SCH.md)

The Addressables provider implements the `asset-content` step. It builds
content through Unity's Addressables Editor API, binds the output to the
pipeline content version, and registers the staged publication. It uses
`AddressablesSettingsTransaction` to restore settings and
`AddressablesPublicationTransaction` to manage staged output and interruption
recovery.

The core `Build.Pipeline.Editor` assembly has no compile-time Addressables dependency. Availability is determined from `UnityEditor.AddressableAssets.Settings.AddressableAssetSettings` and the Editor API shapes used by the adapter.

## Setup

1. Install a compatible `com.unity.addressables` package.
2. Create and save Addressables settings, groups, schemas, and profiles.
3. Configure the active profile's local and remote build/load paths.
4. Configure remote catalog paths when remote delivery is enabled.
5. Create `CycloneGames/Build/Content/Addressables`.
6. Assign the configuration to an enabled `asset-content` invocation.
7. Save all Addressables and Build assets before preflight.

## Configuration

| Field | Contract |
| --- | --- |
| `Build Remote Catalog` | Generates a remote catalog; both remote catalog paths must resolve |
| `Package Version Override` | Optional PackageVersion for this content set; empty uses the run `ContentVersion` |
| `Copy To Output Directory` | Publishes the artifact tree; required for Incremental |
| `Publication Root` | Project-relative output root; empty uses the invocation-isolated default |
| `Baseline Asset` | Imported `addressables_content_state.bin` below `Assets/` |
| `Baseline Path` | Project-relative baseline restored by CI |
| `Allow External Profile Sources` | Allows dedicated CI-owned profile output outside the project |
| `Additional Publication Roots` | Maps project-relative source roots to safe destination folders |

`Baseline Asset` and `Baseline Path` are mutually exclusive. Additional destinations cannot reuse `PlayerData`, `RemoteContent`, `BuildMetadata`, or `AddressablesArtifacts.json`.

`Package Version Override` applies to this Addressables content invocation. The
terminal build result records the effective PackageVersion. The value must be a
portable path segment: ASCII letters, digits, `.`, `_`, or `-`, with an
alphanumeric first and last character.

## Capability isolation

The Addressables provider does not currently implement `BuildCapabilityGate`. The adapter calls `AddressableAssetSettings.BuildPlayerContent`, which builds content from the default Addressables settings. YooAsset package gates and collector capability filters do not apply here.

Addressables labels are lookup and loading metadata. A label does not prevent an asset from entering a bundle or catalog. Adding a `cheat` label and building directly can still place the asset in PlayerData or RemoteContent.

Capability isolation requires a separate Addressables integration:

- Whole-content gate: add a Capability Gate to `AddressablesBuildConfiguration` and skip an entire `asset-content` invocation.
- Group-level isolation: disable groups that do not satisfy the active capability before `BuildPlayerContent`, then restore them through `AddressablesSettingsTransaction`.
- Fine-grained filtering: implement a version-compatible custom build script that excludes entries before Gather and bundle generation.

Do not use labels as a substitute for pre-build filtering. Group-level or entry-level support requires API validation, bounded settings mutation, and recovery tests against the installed Addressables version.

## Clean build

```mermaid
flowchart LR
    A["Preflight"] --> B["Acquire build lock"]
    B --> C["Snapshot settings"]
    C --> D["BuildPlayerContent"]
    D --> E["Validate files"]
    E --> F["Stage publication"]
    F --> G["Restore settings"]
    G --> H["Terminal publication decision"]
```

Clean builds create a new content baseline. The adapter temporarily applies requested catalog and player-version settings, clears the active builder cache when required, restores settings, and publishes only files reported by the build result.

## Incremental content update

Incremental builds require:

- `Incremental` invocation mode
- remote catalog enabled
- output publication enabled
- one complete pipeline-owned `addressables_content_state.bin`
- matching target, profile, Unity version, player version, load path, size, and SHA-256 evidence
- no Player dependency

The verified baseline is copied to an invocation-local scratch directory before the vendor API reads it. Incremental output cannot feed a Player build.

## Player build

A Player that directly consumes a Clean Addressables invocation opens an exclusive `addressables-player-session`:

1. Validate package support and content version.
2. Snapshot Addressables settings.
3. Select `DoNotBuildWithPlayer` to prevent an implicit second content build.
4. Build the Player with the already-built Addressables data.
5. Restore the original settings and serialized files.

Two Addressables content invocations cannot feed one Player because the Player session is process-global.

## Publication layout

```text
<PublicationRoot>/<BuildTarget>/
  PlayerData/
  RemoteContent/
  BuildMetadata/
  <AdditionalDestination>/
  AddressablesArtifacts.json
  .buildpipeline-owner.json
```

`AddressablesArtifacts.json` records target, content version, incrementality,
Unity version, active profile, player version, remote catalog path, file sizes,
and SHA-256 hashes. The ownership document records the publication transaction
ID.

## Recovery

Pending recovery state is stored below:

```text
.buildpipeline/transactions/addressables-settings/
.buildpipeline/transactions/addressables/<invocation-id>/
```

After interruption, run **Build > Pipeline > Workspace Health** or:

```text
-pipelineRecoverOnly
```

Do not delete journals, staged output, backups, ownership files, or settings snapshots manually.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Provider unavailable | Install a compatible Addressables package and let Editor compilation finish |
| Unsupported API shape | Restore a supported package version |
| Unsaved settings or groups | Save or revert every reported Addressables asset |
| Active target mismatch | Switch Unity to the requested target before invoking the build |
| Remote catalog missing | Verify both remote catalog paths and the emitted catalog hash |
| Incremental baseline rejected | Restore the exact pipeline-owned publication and matching metadata |
| Multiple Player content sessions | Keep only one Addressables invocation in the Player dependency closure |
| Cheat assets still enter a bundle | Addressables has no capability gate; labels do not filter build input |
| Switching from YooAsset to Addressables | YooAsset capability configuration is not migrated; implement provider-specific filtering |
