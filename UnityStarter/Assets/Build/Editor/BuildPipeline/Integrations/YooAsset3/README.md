# YooAsset 3 Integration

[简体中文](README.SCH.md)

The YooAsset 3 provider implements the `asset-content` step for `com.tuyoogame.yooasset` `[3.0.6,4.0.0)`.

The Editor integration assembly is gated by `BUILD_PIPELINE_HAS_YOOASSET_3`. When the supported package is absent, the assembly and provider are excluded without breaking the core build assembly.

## Setup

1. Install and lock a supported `com.tuyoogame.yooasset` version.
2. Create and save one valid Bundle Collector Settings asset.
3. Add every package used by BuildData to the collector catalog.
4. Create `CycloneGames/Build/Content/YooAsset`.
5. Assign the configuration to an enabled `asset-content` invocation.
6. Save the YooAsset settings and BuildData profile.

## Configuration

| Field | Contract |
| --- | --- |
| `Build Output Root` | Project-relative YooAsset build root |
| `Bundled File Root` | Optional project-relative built-in file root |
| `Packages` | Up to 128 package profiles |
| `Cryptography` | Optional typed package cryptography configuration |

Package profile fields:

| Field | Values |
| --- | --- |
| `Package Name` | Unique package identity |
| `Build Pipeline` | `Scriptable`, `RawFile`, `ArchiveFile` |
| `Compression` | Provider-supported Scriptable compression |
| `File Name Style` | Provider-supported bundle naming style |
| `Bundled Copy` | `None` or a supported `OnlyCopy...` mode |
| `Bundled Copy Tags` | Tags used by the selected bundled-copy mode |
| `Use Asset Dependency Database` | Enables provider dependency analysis |
| `Enable Share Pack Rule` | Enables provider sharing rules |
| `Verify Building Result` | Runs provider result verification |
| `Version Collision Policy` | `FailIfVersionExists` or `ReplaceExactVersion` |

Package and version tokens are 1-128 portable ASCII characters. They start and end with an alphanumeric character and reject reserved Windows names.

## Build flow

```mermaid
flowchart LR
    A["Validate collector catalog"] --> B["Create build plan"]
    B --> C["Prune obsolete bundled packages"]
    C --> D["YooAsset build"]
    D --> E["Verify package output"]
    E --> F["Stage publication"]
    F --> G["Terminal publication decision"]
```

Output layout:

```text
<BuildOutputRoot>/<BuildTarget>/<Package>/<PackageVersion>/
```

Before creating a publication journal, the transaction reconciles the configured bundled package set with the direct package directories below `Bundled File Root`. A directory omitted from the current plan is deleted with its sibling `.meta` only when its `.yoo-pub.json` marker proves build ownership. A non-empty directory without valid ownership evidence fails the build and is left untouched.

This reconciliation changes only built-in copies below `Assets/StreamingAssets`. It does not delete historical versions below `Build Output Root`.

An enabled `OnlyCopy...` profile can open a temporary Player session. The session stages bundled files below `Assets/StreamingAssets`, and restores the prior state when the Player build fails.

## Clean and Incremental

Both modes keep YooAsset's native build cache. The adapter always passes `ClearBuildCacheFiles = false`; that option is tied to deleting the package root and all historical versions.

`Clean` creates a new package version. `Incremental` reuses a compatible pipeline-owned publication created with the same native parameters. Incremental eligibility depends on the provider compatibility fingerprint; it is not a native delta guarantee.

Both modes remove obsolete build-owned bundled packages that are no longer present in the current configuration. This keeps the Player StreamingAssets tree aligned with the active package plan without deleting retained package-version history.

## Cryptography

Cryptography is selected per package through a `YooAssetCryptographyConfiguration`. The Build module does not provide encryption algorithms, keys, or runtime decryption.

The runtime must ship the decryptor identified by the cryptography configuration's `RuntimeDecryptContractId`. Do not store secrets in a Build configuration asset.

## CI

1. Restore the locked YooAsset package and Bundle Collector Settings.
2. Restore the required previous package publication for Incremental.
3. Run the canonical batch-mode build entry point.
4. Archive the complete current package-version and bundled-package directories.
5. Archive the terminal result manifest and provider ownership evidence.

## Recovery

YooAsset staging and publication use durable journals below `.buildpipeline/transactions`. After interruption:

1. Run **Build > Pipeline > Workspace Health**.
2. Keep the compatible YooAsset package installed.
3. Recover the pending transaction before starting another build.

Do not delete journals, backups, staged package folders, or `.yoo-pub.json` ownership files manually.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Provider unavailable | Install the supported YooAsset package and recompile |
| Package missing from catalog | Add the exact package name to Bundle Collector Settings |
| Version collision | Use a new version or enable guarded exact-version replacement |
| Incremental rejected | Restore the matching publication or run Clean |
| Bundled Files missing | Verify the package profile and bundled-copy mode |
| Cryptography unavailable | Restore the provider adapter and matching runtime decryptor |
| Recovery blocked | Restore the package version that created the journal |

## Source

- `YooAssetBuildConfiguration.cs`
- `YooAsset3BuildAdapter.cs`
- `YooAsset3BuildPlan.cs`
- `YooAsset3PublicationTransaction.cs`
- `Publication/`
- `Tests/`
