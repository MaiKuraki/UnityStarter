# YooAsset 3 Integration

English | [简体中文](README.SCH.md)

The YooAsset 3 provider implements the `asset-content` step for `com.tuyoogame.yooasset` `[3.0.6,4.0.0)`.

The Editor integration assembly is gated by `BUILD_PIPELINE_HAS_YOOASSET_3`. When the supported package is absent, the assembly and provider are excluded without breaking the core build assembly.

## Setup

1. Install and lock a supported `com.tuyoogame.yooasset` version.
2. Create and save one valid Bundle Collector Settings asset.
3. Add every package used by the Build Profile to the collector catalog.
4. Create `CycloneGames/Build/Content/YooAsset`.
5. Assign the Bundle Collector Settings asset to the configuration's `Bundle Collector Setting` field.
6. Assign the configuration to an enabled `asset-content` invocation.
7. Save the YooAsset settings and Build Profile.

## Configuration

| Field | Contract |
| --- | --- |
| `Bundle Collector Setting` | Required explicit `BundleCollectorSetting` asset reference |
| `Build Output Root` | Project-relative YooAsset build root |
| `Bundled File Root` | Optional project-relative built-in file root |
| `Packages` | Up to 128 package profiles |
| `Cryptography` | Optional typed package cryptography configuration |

`Bundle Collector Setting` must reference the active
`BundleCollectorSettingData.Setting` asset. Build preflight rejects missing,
wrong-type, or mismatched references.

Package profile fields:

| Field | Values |
| --- | --- |
| `Package Name` | Unique package identity |
| `Package Version Override` | Optional version for this package; empty uses the run `ContentVersion` |
| `Capability Gate` | Optional `Always`, `Enabled`, or `Disabled` condition |
| `Build Pipeline` | `Scriptable`, `RawFile`, `ArchiveFile` |
| `Compression` | Provider-supported Scriptable compression |
| `File Name Style` | Provider-supported bundle naming style |
| `Bundled Copy` | `None` or a supported `OnlyCopy...` mode |
| `Bundled Copy Tags` | Tags used by the selected bundled-copy mode |
| `Use Asset Dependency Database` | Enables provider dependency analysis |
| `Enable Share Pack Rule` | Enables provider sharing rules |
| `Verify Building Result` | Runs provider result verification |
| `Version Collision Policy` | `FailIfVersionExists` or `ReplaceExactVersion` |

Package names and effective PackageVersion values are 1-128 portable ASCII
characters. They start and end with an alphanumeric character and reject
reserved Windows names.

`Package Version Override` applies only to the package profile that contains
it. Two YooAsset packages in one build can use different PackageVersion values.
The build result records each package's actual value.

## Capability-based isolation

`Capability Gate` defaults to `Always`, so existing configurations keep their
current behavior. To isolate content for the active Build Profile, set the
package profile to `Enabled` or `Disabled` and enter a Capability ID supplied by
the `BuildRequest`. Cheat package example:

```text
Capability Gate: Enabled
Capability ID: cheat
```

The condition is applied in two places:

1. The adapter skips the complete YooAsset package while creating the build plan.
2. A collector using the `Build Capability Gate` filter rule excludes assets before BuildMap and manifest generation.

Collector `UserData`:

```text
capability=cheat;when=enabled
```

`when` accepts `enabled`, `disabled`, or `always`. Each key may appear once, and the Capability ID must satisfy the Build Identifier policy. Collector `AssetTags` only apply after collection and cannot replace the filter rule.

`ClearAndCopyAll` runs after a package has been built. It never sees assets excluded from the BuildMap and cannot remove manifest references, so capability filtering must happen in the collector.

HybridCLR assembly output groups use the same capability gate. An assembly deployment group and its YooAsset package can both require `cheat Enabled`; disabling that capability skips the Cheat DLL and both package and collector output.

### Capability gate semantics

`Enabled` and `Disabled` are conditions. They do not enable or disable a package directly.

| `Mode` | Capability present in `BuildRequest` | Capability absent |
| --- | --- | --- |
| `Always` | Included | Included |
| `Enabled` | Included | Skipped |
| `Disabled` | Skipped | Included |

`Always` ignores the Capability ID and hides it in the Inspector. `Enabled` and `Disabled` require a valid ID. `Disabled` is useful for content that should exist only when a capability is absent.

Package `enabled` and capability gating are separate:

- `enabled=false` always disables the package.
- `cheat Disabled` includes the package only when `cheat` is absent.
- If every package is gated out, the `asset-content` step fails. An empty content build is not accepted as success.

### Capability IDs

The current code defines one capability:

```csharp
BuildCapabilityIds.Cheat = "cheat"
```

`BuildRequest` includes `cheat` according to `BuildProfile.CheatBuildMode` and command-line overrides. An arbitrary Inspector string does not create a new capability.

Capability IDs follow the Build Identifier rules:

- 1-64 characters.
- Lowercase ASCII letters, digits, `.`, `_`, or `-`.
- The first character must be a letter or digit.

Project configuration should use `cheat` consistently:

```text
PKG_Example.Cheat     -> cheat Enabled
example-content.cheat -> cheat Enabled
Cheat Collector      -> capability=cheat;when=enabled
```

Validation currently checks the ID format, not whether the ID exists in a capability registry. `cheatx Enabled` resolves as unsatisfied and skips content; when another package remains active, the build may still succeed. `cheatx Disabled` is always satisfied because that capability never exists. Inspect build logs and gate configuration before publishing.

### Package names

`Package Name` is a stable name from YooAsset Bundle Collector Settings, not a Unity object reference. The Inspector reads YooAsset's active `BundleCollectorSetting` package catalog and caches it for about one second.

| YooAsset change | Result |
| --- | --- |
| Add, remove, or rename a package | The dropdown refreshes |
| Change groups, collectors, filter rules, or assets | Referenced packages use the latest settings on the next build |
| Add a package | No Build Profile is added automatically |
| Remove or rename a package | Existing profile strings are not migrated |

After adding a package, add a package profile in the assigned
`YooAssetBuildConfiguration` and select the name. Removing a referenced package
fails preflight for active package profiles. Package profiles disabled by
`enabled=false` or skipped by their capability gate do not require the package
to exist.

Deleting and recreating a package with the same name is treated as a configuration change to the same logical package. The pipeline does not store a YooAsset object identity or package-definition fingerprint, so the new groups and collectors are used without an identity warning. Reusing an existing package version is guarded by `FailIfVersionExists`; publish a new version, or use `ReplaceExactVersion` only when the replacement is intentional.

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

Before creating a publication journal,
`YooAsset3PublicationTransaction` reconciles the configured bundled package set
with the direct package directories below `Bundled File Root`. A directory
omitted from the current plan is deleted with its sibling `.meta` only when its
`.yoo-pub.json` marker proves build ownership. A non-empty directory without
valid ownership evidence fails the build and is left untouched.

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
3. Recover the pending `YooAsset3PublicationTransaction` before starting another build.

Do not delete journals, backups, staged package folders, or `.yoo-pub.json` ownership files manually.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Provider unavailable | Install the supported YooAsset package and recompile |
| Collector reference missing or mismatched | Assign the active Bundle Collector Settings asset to `Bundle Collector Setting` |
| Package missing from catalog | Add the exact package name to Bundle Collector Settings |
| Version collision | Use a new version or enable guarded exact-version replacement |
| Incremental rejected | Restore the matching publication or run Clean |
| Bundled Files missing | Verify the package profile and bundled-copy mode |
| Cryptography unavailable | Restore the provider adapter and matching runtime decryptor |
| Recovery blocked | Restore the package version that created the journal |
| Cheat bundle still exists | Set the Cheat collector filter to `Build Capability Gate` and verify `UserData` |
| Capability gate never skips | Verify that the active Build Profile supplies the expected capability |
| Capability ID typo | Use a code-defined ID; the current provider only supplies `cheat` |
| Package Name shows Missing | Restore the package in Bundle Collector or select a valid name |
| Same-name package reuses a version | Publish a new package version; Release rejects replacement by default |

## Source

- `YooAssetBuildConfiguration.cs`
- `YooAsset3BuildAdapter.cs`
- `YooAsset3BuildPlan.cs`
- `YooAsset3PublicationTransaction.cs`
- `YooAsset3CapabilityFilter.cs`
- `Publication/`
- `Tests/`
