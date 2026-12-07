# Build Pipeline

[简体中文](README.SCH.md)

`Assets/Build` is an Editor-only Unity build pipeline for Player builds, asset content, hot-update assemblies, and optional provider integrations. One saved `BuildData` profile drives the Inspector, command-line builds, and CI. The pipeline validates the request before changing Unity state, executes selected invocations in dependency order, commits outputs through one publication barrier, and records terminal evidence.

The current project uses Unity `2022.3.62f3`. Package versions are defined by `Packages/manifest.json` and `Packages/packages-lock.json`; do not copy versions from this document into another project.

## Quick start

### 1. Prepare the project

1. Open the project with the Unity version in `ProjectSettings/ProjectVersion.txt`.
2. Install the target platform module.
3. Install only the optional integrations required by the selected recipe.
4. Switch Unity to the target platform. The pipeline validates the active target; it does not switch targets inside a build transaction.
5. Save all vendor settings and keep build profiles in version control.
6. Use a clean worktree for Release and CI builds.

### 2. Create a build profile

Choose:

```text
Assets/Create/CycloneGames/Build/Profiles/Build Profile
```

Save the profile below `Assets/`, for example:

```text
Assets/Settings/Build/WindowsRelease.asset
```

Profiles used by CI must be persistent main assets. Do not place them in `Packages/` or create them only at runtime.

### 3. Configure the profile

Required Player fields:

| Field | Contract |
| --- | --- |
| `Launch Scene` | First scene in a Player build |
| `Application Version` | Three numeric components, for example `1.2.3` |
| `Output Base Directory` | Portable project-relative Build Root; default `Build` |
| `Company Name` | Non-empty product identity |
| `Product Name` | Portable artifact name |
| `Application Identifier` | Dot-separated application identifier |
| `Runtime Version Info` | Temporary `VersionInfoData` path below `Assets/.../Resources/` |

`Source Cleanliness Policy` controls interactive Development exceptions. Batch mode and qualified Release builds always require verified-clean source.

`Cheat Build Mode` controls per-build `ENABLE_CHEAT`. The current HybridCLR provider rejects this define in a Player build. Cheat content groups are controlled separately by their Capability Gate.

### 4. Choose a recipe

Quick Setup creates the common invocation sets:

| Preset | Outputs |
| --- | --- |
| `Player Only` | Player |
| `Player + Content` | Content, then Player |
| `Full Player` | Hot Update, Content, then Player |
| `Content Only` | Content |
| `Content + Hot Update` | Hot Update, then Content |
| `Hot Update Only` | Hot Update |

`Build Steps & Routing` is the only invocation editing surface. Use it to assign configurations and to handle custom step types, multiple provider instances, or non-standard dependencies.

### 5. Assign step configurations

| Step | Configuration | Required |
| --- | --- | --- |
| `player` | `PlayerBuildExtensionSelection` | No |
| `asset-content` | `AssetContentBuildConfiguration` subtype | Yes |
| `hot-update` | `HotUpdateBuildConfiguration` subtype | Yes |
| `asset-path-audit` | `AssetPathAuditConfiguration` | No |

Create configuration assets from the owning invocation card. The reference and asset are committed together. See [CONFIGURATION.md](CONFIGURATION.md) for asset creation, Inspector behavior, and validation.

### 6. Run

Inspector actions:

- **Run Saved Recipe / Distributable** contains `Qualified Release` and platform export actions.
- **Run Saved Recipe / Local Validation** contains `Development` and `Local Release Preview`.
- **Focused Builds** is collapsed by default and runs a bounded output without modifying the profile.
- **Exact Invocation** expands its `Required` closure and leaves `If Selected` dependencies optional.

Unsaved profile or configuration assets block every build action. Save those authoring assets first.

Command-line entry point:

```bat
"<Unity.exe>" ^
  -batchmode -nographics ^
  -projectPath "<UnityProject>" ^
  -executeMethod Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine ^
  -buildTarget Win64 ^
  -pipelineProfile Assets/Settings/Build/WindowsRelease.asset ^
  -pipelineScriptingBackend IL2CPP ^
  -pipelineBuildNumber 1001 ^
  -pipelineCiProvider TeamCity ^
  -pipelineCiRunId "%teamcity.build.id%" ^
  -logFile "<Repository>\artifacts\unity-editor.log"
```

`-buildTarget` is both Unity's startup target and the requested pipeline target. The entry point owns the process exit code, so `-quit` is not required.

### Standalone output

Standalone Player builds temporarily disable Unity's **Create Visual Studio Solution** setting and restore the previous value after the build. Publication fails if the declared executable or output folder is not produced.

CI artifact rules should publish only the final Player output. If the server artifact-count limit is below the output file count, publish the output directory as one archive instead of every file.

## Core model

### Invocation

| Field | Meaning |
| --- | --- |
| `Enabled` | Membership in the saved recipe |
| `Invocation ID` | Stable identity used by dependencies, CI, state paths, and evidence |
| `Step Type` | Registered implementation |
| `Configuration` | Optional or required persistent `ScriptableObject` |
| `Incrementality` | `Clean` or `Incremental` |
| `Dependencies` | Ordered producer-to-consumer edges |

Invocation IDs are case-insensitively unique and may contain lowercase ASCII letters, digits, `.`, `_`, or `-`.

### Dependencies

| Mode | Focused selection | Saved selection | Missing target |
| --- | --- | --- | --- |
| `Required` | Adds the dependency and its `Required` closure | Dependency must be enabled | Validation fails |
| `IfSelected` | Does not add membership | Orders the two invocations when both are selected | Ignored |

List order is authoring order only. The compiler uses dependency edges and a stable topological sort.

```mermaid
flowchart LR
    H["hot-update"] -->|"IfSelected"| C["asset-content"]
    H -->|"IfSelected"| P["player"]
    C -->|"IfSelected"| P
```

Multiple edges may reference the same invocation, but that invocation executes once.

## Execution

```mermaid
flowchart LR
    A["BuildData"] --> B["Selection and BuildRequest"]
    B --> C["Preflight"]
    C --> D["Compiled DAG"]
    D --> E["Transactional steps"]
    E --> F["Publication barrier"]
    F --> G["Terminal evidence"]
```

The runner:

1. Resolves the profile, invocation selection, overrides, and immutable request.
2. Acquires the project lease and verifies workspace recovery state.
3. Captures source and authoring provenance.
4. Compiles and validates the dependency graph.
5. Installs only the temporary Unity state required by selected steps.
6. Executes applicable invocations serially.
7. Restores temporary Unity state.
8. Commits or rolls back deferred publications as one decision.
9. Writes and validates the terminal result manifest.

Execution is serial because Unity settings, `AssetDatabase`, Player settings, and most provider APIs are process-global or Editor-thread-bound. Run platform or profile matrices in separate Unity workspaces.

## Built-in steps

| Step | Responsibility |
| --- | --- |
| `player` | Build a Unity Player through `BuildPipeline.BuildPlayer` |
| `asset-content` | Build provider-owned content through an `AssetContentBuildConfiguration` |
| `hot-update` | Build provider-owned hot-update assemblies through a `HotUpdateBuildConfiguration` |
| `atlas-pipeline` | Prepare Atlas content through an `AtlasPipelineBuildConfiguration` |
| `asset-path-audit` | Reject names and paths that fail supported Player, CDN, or Windows build hosts |

Player extension markers run in selection order and are disposed in reverse order after `BuildPlayer`.

## Integrations

| Integration | Package | Documentation |
| --- | --- | --- |
| Addressables | `com.unity.addressables` | [Addressables](Editor/BuildPipeline/Integrations/Addressables/README.md) |
| CycloneGames Atlas Pipeline | `com.cyclone-games.atlas-pipeline` | [Atlas Pipeline](Editor/BuildPipeline/Integrations/AtlasPipeline/README.md) |
| YooAsset 3 | `com.tuyoogame.yooasset` `[3.0.6,4.0.0)` | [YooAsset 3](Editor/BuildPipeline/Integrations/YooAsset3/README.md) |
| HybridCLR | `com.code-philosophy.hybridclr` | [HybridCLR](Editor/BuildPipeline/Integrations/HybridCLR/README.md) |
| HybridCLR + Obfuz | HybridCLR, Obfuz, Obfuz4HybridCLR | [HybridCLR + Obfuz](Editor/BuildPipeline/Integrations/HybridCLRObfuz/README.md) |
| Obfuz Player assembly obfuscation | `com.code-philosophy.obfuz` | [Obfuz Player](Editor/BuildPipeline/Integrations/Obfuz/README.md) |
| Performance Testing integration | `com.unity.test-framework.performance` | [Performance Testing](Editor/BuildPipeline/Integrations/PerformanceTesting/README.md) |

Optional integrations that require compile-time package types are isolated by assembly references and version defines. `atlas-pipeline` is provider-neutral. The CycloneGames provider is resolved through reflection, so the step remains available when that package is absent and reports a validation error only when the provider is enabled.

## Outputs and evidence

Default Player output:

```text
<BuildRoot>/<Platform>/<Release|Development>/<Artifact>
```

Command-line runs write:

```text
<Project>/.buildpipeline/results/<run-id>.started.json
<Project>/.buildpipeline/results/<run-id>.log
<Project>/.buildpipeline/results/<run-id>.json
```

Exit codes:

| Code | Meaning |
| --- | --- |
| `0` | Build or recovery succeeded |
| `1` | Build failed |
| `2` | Result evidence could not be written or confirmed |
| `3` | Another build owns the workspace lease |

Keep evidence when a build fails. A remaining `started.json` means terminal evidence was not confirmed.

## Recovery

Pending transaction state is stored below `.buildpipeline/transactions`. A process interruption leaves pending recovery state. The next normal build fails until recovery completes.

Use one of:

- **Build > Pipeline > Workspace Health**
- `-executeMethod Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine -pipelineRecoverOnly`

Do not delete journals, ownership markers, backups, or output sidecars manually. Recovery only mutates paths whose ownership and identity match persisted evidence.

## Extensions

| Extension | Seam |
| --- | --- |
| New build step | `IBuildStep` and `[BuildStepRegistration]` |
| Asset-content provider | `AssetContentBuildConfiguration` and `IAssetContentBuildAdapter` |
| Hot-update provider | `HotUpdateBuildConfiguration` and `IHotUpdateBuildAdapter` |
| Hot-update Player artifact validation | `IHotUpdatePlayerBuildArtifactValidator` |
| Atlas Pipeline provider | `AtlasPipelineBuildConfiguration` and `IAtlasPipelineBuildAdapter` |
| Player build extension | `PlayerBuildExtensionConfiguration` and `IPlayerBuildExtensionAdapter` |
| Global Player invariant | `IPlayerBuildEnvironmentGuard` |
| Durable recovery | `IBuildRecoveryParticipant` and `[BuildRecoveryRegistration]` |

Optional providers live in separate Editor assemblies. They may use direct assembly references with `versionDefines`, or reflection when the package is optional. The core contracts contain no vendor types.

## Command-line reference

| Option | Contract |
| --- | --- |
| `-buildTarget` | `Win64`, `OSXUniversal`, `Linux64`, `Android`, `iOS`, or `WebGL` |
| `-pipelineProfile` | Persistent `Assets/.../*.asset` profile |
| `-pipelineScriptingBackend` | `Mono2x` or `IL2CPP` |
| `-pipelineOutput` | Explicit artifact path |
| `-pipelineOutputRoot` | Build Root override |
| `-pipelineVersion` | `major.minor.patch` |
| `-pipelineVersionInfo` | Temporary VersionInfo asset path |
| `-pipelineBuildNumber` | Native build number |
| `-pipelineSourceProvider` | Explicit source provider |
| `-pipelineSourceRevision` | Explicit source revision |
| `-pipelineSourceBranch` | Explicit source branch |
| `-pipelineCiProvider` | CI provider name |
| `-pipelineCiRunId` | CI run identifier |
| `-pipelineSelect` | Add an invocation ID to the focused selection |
| `-pipelineRecipe` | Define an invocation as `<id>=<step-type>` |
| `-pipelineStepConfig` | Override an invocation configuration |
| `-pipelineStepIncrementality` | Override `Clean` or `Incremental` |
| `-pipelineStepDependency` | Add `Required` or `IfSelected` dependency |
| `-pipelineDevelopment` | Enable Development Player options |
| `-pipelineExportAndroidProject` | Export an Android Gradle project |
| `-pipelineEnableCheat` | Enable per-build `ENABLE_CHEAT` |
| `-pipelineDisableCheat` | Disable per-build `ENABLE_CHEAT` |
| `-pipelineAllowExternalOutput` | Permit a validated external output |
| `-pipelineRecoverOnly` | Run recovery without a normal build |

Unknown `-pipeline*` options, duplicate non-repeatable options, incomplete values, and conflicting options fail command-line parsing.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| `SAVE REQUIRED` | Save the profile and selected configuration assets |
| Provider unavailable | Install the compatible package and Editor integration |
| Missing configuration | Create and assign the required typed asset |
| Missing dependency | Fix the `Required` edge or enable the dependency |
| Dependency cycle | Remove or redirect an edge |
| Exit `3` | Wait for the owning build or inspect Workspace Health; do not delete a live lock |
| `Recovery Required` | Run token-bound recovery |
| Output ownership mismatch | Select a new output root; do not adopt unknown files |
| Incremental rejected | Run `Clean` and restore compatible provider evidence |
| Exit `2` | Preserve evidence and fix disk, permission, or capacity failures before retrying |

## Documentation

- [Configuration assets](CONFIGURATION.md)
- [CI command and artifact profiles](CI.md)
- [Integration compatibility](COMPATIBILITY.md)
- [Addressables](Editor/BuildPipeline/Integrations/Addressables/README.md)
- [Atlas Pipeline](Editor/BuildPipeline/Integrations/AtlasPipeline/README.md)
- [YooAsset 3](Editor/BuildPipeline/Integrations/YooAsset3/README.md)
- [HybridCLR](Editor/BuildPipeline/Integrations/HybridCLR/README.md)
- [HybridCLR + Obfuz](Editor/BuildPipeline/Integrations/HybridCLRObfuz/README.md)
- [Obfuz Player](Editor/BuildPipeline/Integrations/Obfuz/README.md)
- [Performance Testing](Editor/BuildPipeline/Integrations/PerformanceTesting/README.md)
