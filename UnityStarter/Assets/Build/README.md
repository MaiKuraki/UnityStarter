# Build Pipeline

English | [简体中文](README.SCH.md)

`Assets/Build` is an Editor-only Unity build pipeline for Player builds, asset content, hot-update assemblies, and optional provider integrations. A Build Profile (type `BuildProfile`) supplies the build recipe and product identity. The pipeline validates the request, runs selected build nodes in dependency order, restores temporary Unity state, and makes one commit-or-rollback decision for registered staged publications. It then writes the Result Manifest.

Project integrations can attach bounded machine metadata through
`BuildMetadataContribution`. The Player step freezes those contributions
before writing `PlayerBuildMetadata.asset` and records the same entries in the
Result Manifest. `VersionInfoData` stores display, content, package, and complete
build/source provenance from `BuildVersionContext` (provider, revision, branch,
commit count/date, identity origin, build number, CI provider/run id, and build
date); it never stores provider payloads or machine identity.

The current project uses Unity `2022.3.62f3`. Package versions are defined by `Packages/manifest.json` and `Packages/packages-lock.json`; do not copy versions from this document into another project.

## Contents

- [Quick start](#quick-start)
- [Build scenario recipes](#build-scenario-recipes)
- [Build model](#build-model)
- [Execution](#execution)
- [Built-in steps](#built-in-steps)
- [Integrations](#integrations)
- [Outputs and evidence](#outputs-and-evidence)
- [Recovery](#recovery)
- [Command-line reference](#command-line-reference)
- [Troubleshooting](#troubleshooting)
- [Documentation](#documentation)

## Quick start

### 1. Prepare the project

1. Open the project with the Unity version in `ProjectSettings/ProjectVersion.txt`.
2. Install the target platform module.
3. Install only the optional integrations required by the selected build recipe.
4. Switch Unity to the target platform. The pipeline validates the active target and does not change it during the build.
5. Save all vendor settings and keep build profiles in version control.
6. Use a Clean Source Workspace verified by the VCS provider for Release and CI builds.

### 2. Create a build profile

Choose:

```text
Assets/Create/CycloneGames/Build/Build Profile
```

Save the profile below `Assets/`, for example:

```text
Assets/Settings/Build/Player.asset
```

Use `Player.asset` when the project has one starter Profile. When the project
keeps multiple environments, name them `<Environment>_<BuildGoal>`. The target
platform remains a `-buildTarget` value and is not part of the profile name.

| Profile | Example filename |
| --- | --- |
| Player-only starter | `Player.asset` |
| Development Full Player | `Development_FullPlayer.asset` |
| Release Full Player | `Release_FullPlayer.asset` |
| Focused content validation | `Focused_Content.asset` |
| Focused HotUpdate validation | `Focused_HotUpdate.asset` |
| Release update bundle | `Release_UpdateBundle.asset` |

Profiles used by CI must be persistent main assets. Do not place them in `Packages/` or create them only at runtime.

### 3. Configure the profile

Required Player fields:

| Field | Contract |
| --- | --- |
| `Launch Scene` | First scene in a Player build |
| `Application Version` | Three numeric components, for example `1.2.3` |
| `Application Display Version` | Optional display text; empty uses `Application Version` |
| `Output Base Directory` | Portable project-relative Build Root; default `Build` |
| `Company Name` | Non-empty product identity |
| `Product Name` | Portable artifact name |
| `Application Identifier` | Dot-separated application identifier |
| `Transient Runtime Version Info` | Destination for generated `VersionInfoData` below `Assets/.../Resources/` |

`Transient Runtime Version Info` is project configuration and does not depend on
`Assets/Build` remaining at its current location. A project may select any
directory below `Assets/` that contains an exact `Resources` segment. The
pipeline writes the sibling `PlayerBuildMetadata.asset` to that directory.
`VersionInfoData` is not a persistent authoring asset. It is generated only
during a Player invocation; the previous asset bytes and meta state are
restored afterward, or generated files and folders are removed when they did
not exist before the build.

An existing `VersionInfoData` may be dragged into the Profile Inspector as a
compatibility target. The Profile stores its asset path; generated values
still come from `BuildVersionContext`, and the existing asset is restored
unchanged after the build.

`Require Clean` requires a clean source workspace. `Allow Dirty Development` permits a dirty or unverifiable workspace only for interactive Development builds. `Allow Dirty Local Release` also permits it for interactive Local Release Preview and Local Update Preview builds. Batch mode and qualified Release builds always require verified-clean source.

`Cheat Build Mode` decides whether a build requests `ENABLE_CHEAT`. The global-state scope rewrites the PlayerSettings symbol set before any compilation: the symbol is added when cheat is requested and removed otherwise, and the original set returns when the build ends. Hot-update compilation and the Player build read the same set, so an optional cheat assembly declared with `defineConstraints: ["ENABLE_CHEAT"]` stays out of builds that do not request it. Cheat content groups remain gated by their Capability Gate.

Pipeline builds do not require hand-maintaining the assembly lists in `HybridCLRSettings.asset`; hot-update assemblies are supplied by per-group `HotUpdateAssemblySource` assets referenced from the HybridCLR and HybridCLR + Obfuz hot-update step configurations. For the remaining fields, see [HybridCLR](Editor/BuildPipeline/Integrations/HybridCLR/README.md).

### 4. Choose a build recipe

Quick Setup provides these build presets:

| Preset | Outputs |
| --- | --- |
| `Player Only` | Player |
| `Player + Content` | Content, then Player |
| `Full Player` | Hot Update, Content, then Player |
| `Content Only` | Content |
| `Content + Hot Update` | Hot Update, then Content |
| `Hot Update Only` | Hot Update |

`Build Steps & Routing` is the only build-node editing surface. Use it to assign
configurations and to handle custom step types, multiple provider instances, or
non-standard dependencies.

The common build goals map to these build recipes:

| Goal | Quick Setup path | Final membership |
| --- | --- | --- |
| Player only | `Player Only` | `player` |
| Player with current content | `Player + Content` | `asset-content`, `player` |
| Full Player release | `Full Player` | `hot-update`, `asset-content`, `player` |
| Content package | `Content Only` | `asset-content` |
| HotUpdate package | `Hot Update Only` | `hot-update` |
| Update bundle | `Content + Hot Update` | `hot-update`, `asset-content`, no `player` |

Add `atlas-pipeline` or `data-table-validation` when the project needs those
checks or generated inputs. Add a `Required` dependency from `asset-content`
when content must not build from missing or stale output.

### 5. Assign step configurations

| Step | Configuration | Configuration requirement |
| --- | --- | --- |
| `player` | `PlayerBuildExtensionSelection` | Optional; empty builds a Player without extensions |
| `asset-content` | `AssetContentBuildConfiguration` subtype | Required when enabled |
| `hot-update` | `HotUpdateBuildConfiguration` subtype | Required when enabled |
| `atlas-pipeline` | `AtlasPipelineBuildConfiguration` subtype | Required when enabled |
| `data-table-validation` | `DataTableValidationConfiguration` | Optional; defaults apply when empty |
| `asset-path-audit` | `AssetPathAuditConfiguration` | Optional; empty uses default scopes |

Create configuration assets from the owning build node. The reference and asset
are committed together. See [CONFIGURATION.md](CONFIGURATION.md) for asset
creation, Inspector behavior, and validation.

### 6. Run

Inspector actions:

- **Run Saved Recipe / Distributable** contains `Qualified Release` and platform export actions.
- **Run Saved Recipe / Local Validation** contains `Development`, `Local Release Preview`, and `Local Update Preview` for profiles without a Player invocation.
- **Focused Builds** is collapsed by default and runs a bounded output without modifying the profile.
- **Exact Invocation** expands its `Required` closure and leaves `If Selected` dependencies optional.

**Local Release Preview** runs every enabled invocation in the profile and expands
their `Required` closures. Step membership comes from the profile rather than
hardcoded step types. Its local output directory, fixed local
`BuildNumber`/`PackageVersion` namespace, and source cleanliness policy
distinguish it from CI Release; Batch CI still requires verified-clean source.

**Local Update Preview** runs an Update or Content profile with no Player
invocation. It uses the same Build Root, writes to
`Build/LocalPreview/UpdateBundle`, and never publishes or replaces a HybridCLR
Release Baseline. Incremental HotUpdate requires a Baseline compatible with the
current Application Version, target, backend, HybridCLR settings, Player
settings, and assembly scope.

Unsaved profile or configuration assets block every build action. Save those authoring assets first.

Command-line and CI runner configuration lives in [CI.md](CI.md). Use the
Inspector for the first local build, then move the same saved profile to the CI
entry point.

Check the result manifest and declared output after the first build. The paths
and exit codes are listed in [Outputs and evidence](#outputs-and-evidence).

### Standalone output

Standalone Player builds temporarily disable Unity's **Create Visual Studio Solution** setting and restore the previous value after the build. Publication fails if the declared executable or output folder is not produced.

CI artifact rules should publish only the outputs declared by the selected
profile. Player profiles publish the final Player output; Update, Content, and
HotUpdate profiles publish their own outputs. If the server artifact-count limit
is below the output file count, publish the output directory as one archive.

## Build scenario recipes

This section composes Build Profiles for common commercial release layouts:
standalone Players, standalone Players with add-on content, and full Players
that ship hot-update output and add-on content together. Every recipe uses only
registered build nodes, step configurations, and dependency edges.

A Build Profile owns one saved recipe. Each enabled build node (`Invocation`)
names a step type, an optional configuration asset, incrementality, and
dependencies. The runner executes selected nodes serially in topological order
and publishes staged outputs only after temporary Unity state is restored.

```mermaid
flowchart LR
    P["Build Profile"] --> R["Saved recipe"]
    R --> H["hot-update"]
    R --> C["asset-content"]
    R --> D["dlc-content<br/>asset-content"]
    R --> L["player"]
    H --> C
    C --> L
```

| Scenario | Quick Setup preset | Saved recipe nodes | Extra work |
| --- | --- | --- | --- |
| Standalone Player | `Player Only` | `player` | Assign Player fields and optional Player extensions |
| Standalone Player with content in the Player build | `Player + Content` | `asset-content`, `player` | Assign one content configuration; add `asset-content -> player` dependency |
| Add-on (DLC) content | any base recipe | add `dlc-content = asset-content` | Create a second content configuration with its own output root and provider assets |
| Full Player with hot update | `Full Player` | `hot-update`, `asset-content`, `player` | Assign hot-update and content configurations; keep `hot-update -> asset-content -> player` |
| Content and hot-update update without a Player | `Content + Hot Update` | `hot-update`, `asset-content` | Use `Incremental` to consume a compatible baseline |
| Full Player plus add-on content | `Full Player` plus `dlc-content` | `hot-update`, `asset-content`, `dlc-content`, `player` | Add the `dlc-content` node and its configuration |

`Incremental` requires compatible provider evidence from a previous
publication. When compatibility cannot be proven, the build fails; rebuild the
prerequisite output with `Clean`.

### Standalone Player

Use this recipe when the Player ships with whatever is compiled into it and no
content build is needed.

```mermaid
flowchart LR
    L["player"]
```

1. Create a Build Profile and apply the `Player Only` preset.
2. Fill the required Player fields: `Launch Scene`, `Application Version`,
   `Output Base Directory`, `Company Name`, `Product Name`, and
   `Application Identifier`.
3. Keep `VersionInfoData` pointed at a directory below `Assets/` that contains a
   `Resources` segment.
4. Leave `player` configuration empty unless a Player extension is required. For
   an extension, create `PlayerBuildExtensionSelection` and add the provider
   markers in execution order.
5. Set `Cheat Build Mode` according to the release policy, save the profile, and
   run **Run Saved Recipe / Distributable**.

Focused invocation through the command line:

```powershell
& "<UnityEditorPath>" -batchmode -nographics `
  -projectPath "<UnityProjectPath>" -buildTarget Win64 `
  -executeMethod Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine `
  -pipelineProfile "Assets/Settings/Build/Standalone.asset" `
  -pipelineScriptingBackend IL2CPP -pipelineSelect player `
  -pipelineBuildNumber 100 -pipelineContentVersion "res-1.0.100"
```

Check the Result Manifest `status` and the `player` invocation, confirm the
declared output paths under the Build Root, and confirm the temporary
`VersionInfoData.asset` and `PlayerBuildMetadata.asset` are restored or removed
as described in [Outputs and evidence](#outputs-and-evidence).

### Standalone Player with content

Use `Player + Content` when the Player depends on a content build. The content
build must run before the Player.

```mermaid
flowchart LR
    C["asset-content"] -->|"IfSelected"| L["player"]
```

1. Create a Build Profile and apply `Player + Content`.
2. Create the `asset-content` configuration from the invocation and save it
   below `Assets/`. YooAsset example: follow
   [YooAsset configuration](Editor/BuildPipeline/Integrations/YooAsset3/README.md#setup).
3. Keep the `asset-content -> player` edge as `IfSelected` so focused selections
   remain possible, or `Required` if the Player must never build without it.
4. Save the profile and run the recipe.

`Clean` builds a new content baseline. A Player that consumes content built in
the same run receives the staged publication after the content step passes
validation. If publication fails, the Player step does not publish.

### Add-on (DLC) content

The pipeline has no built-in DLC type. An add-on is another content output with
its own configuration and destination. Choose one of these layouts depending on
who consumes the content.

#### Add-on packaged inside the existing content invocation

Add a package profile to the existing provider configuration and give the
package its own `Package Version Override` when it releases on a different
cadence. This keeps one `asset-content` invocation and one output root.

Use this layout when the base content and add-on content share the same provider
root, the same build cadence, and one publication decision.

#### Separate `asset-content` invocation for add-on content

Use a second content invocation when the add-on has its own output root,
configuration asset, release cadence, or CI publication job.

1. Add a build node with a new invocation id, for example `dlc-content`, and
   step type `asset-content`.
2. Create a separate configuration asset. In YooAsset, use a distinct
   `Build Output Root` and `Bundled File Root` that do not overlap another
   invocation's roots.
3. Do not add a dependency edge from `player` to `dlc-content` when the add-on is
   published as an independent artifact. The node still runs because it is
   enabled in the recipe, and its output is published as its own artifact.
4. Add `IfSelected` edges only when ordering between invocations is required.

```mermaid
flowchart LR
    C["asset-content<br/>base content"] -->|"IfSelected"| L["player"]
    D["dlc-content<br/>add-on content"] -.->|"independent publication"| O["Add-on output root"]
```

After saving the profile with the `dlc-content` node, run the whole saved recipe or
focus that node to publish only the add-on output:

```powershell
& "<UnityEditorPath>" -batchmode -nographics `
  -projectPath "<UnityProjectPath>" -buildTarget Win64 `
  -executeMethod Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine `
  -pipelineProfile "Assets/Settings/Build/Release_WithAddOn.asset" `
  -pipelineScriptingBackend IL2CPP -pipelineSelect dlc-content `
  -pipelineBuildNumber 100 -pipelineContentVersion "res-1.0.100"
```

`-pipelineRecipe` replaces the complete saved recipe, so an explicit recipe must
list every node and every dependency; it cannot be combined with
`-pipelineSelect`. Assign the add-on node's configuration in the profile instead
of rebuilding a multi-node recipe on the command line.

Constraints:

- Provider configurations declare output roots and package names. Duplicate
  package names, overlapping roots, and shared output ownership fail preflight
  or publication.
- Some providers own a process-global Editor session and declare an exclusive
  Player session key. If two content invocations feeding one Player claim the
  same key, preflight fails with both invocation ids. Addressables cannot feed
  two content invocations into one Player build.
- Capability gates (`Enabled` / `Disabled` / `Always`) only accept capability ids
  present in `BuildRequest`. The current Build core registers `cheat`; adding an
  arbitrary Inspector capability id does not register a new capability.
- The Build pipeline publishes files. It does not define download, entitlement,
  or runtime loading. A new provider package name does not become a runtime
  logical package unless the project runtime consumes it.

### Full Player with hot update

Use `Full Player` when the Player ships AOT code and staged hot-update
assemblies plus content. The content step collects hot-update output, and the
Player step runs last.

```mermaid
flowchart LR
    H["hot-update"] -->|"IfSelected"| C["asset-content"]
    H -->|"IfSelected"| L["player"]
    C -->|"IfSelected"| L["player"]
```

1. Create a Build Profile and apply `Full Player`.
2. Assign a `hot-update` configuration. For HybridCLR, set each output group's
   `HotUpdateAssemblySource` and keep output directories disjoint from the AOT
   metadata directory. See [HybridCLR](Editor/BuildPipeline/Integrations/HybridCLR/README.md).
3. Assign the `asset-content` configuration that collects the hot-update output.
4. Assign Player extensions in the required order (for example an Obfuz marker
   after the hot-update provider is configured).
5. For a clean release, keep all nodes `Clean`. Run `Clean` once to publish the
   provider baseline required by later `Incremental` update builds.

To ship an add-on with the same Player, add the `dlc-content` node described
above. If the add-on requires code, place its assemblies in the hot-update
configuration as a separate assembly output group and collect the corresponding
directory and metadata in the matching content configuration.

```mermaid
flowchart LR
    H["hot-update"] -->|"IfSelected"| C["asset-content<br/>base content"]
    H -->|"IfSelected"| L["player"]
    C -->|"IfSelected"| L
    D["dlc-content<br/>add-on content"]
```

### Update-only recipes

Use `Content + Hot Update` or `Hot Update Only` when no Player build is
required. Update builds consume provider evidence from a compatible baseline and
produce the update outputs only.

1. Start from the `Full Player` profile that produced the baseline.
2. Switch the profile to the update preset or disable `player` on a copy of the
   profile.
3. Set `hot-update` and `asset-content` to `Incremental` where compatible.
4. Save the update profile and run **Run Saved Recipe / Local Validation**.

The update profile must keep the same target, scripting backend, Unity version,
assembly scope, and provider inputs that were captured by the baseline.

### Verifying a scenario

| Check | Evidence |
| --- | --- |
| Recipe membership and order | Result Manifest invocations and status per node |
| Outputs and ownership | Result Manifest output paths; each owned output contains its ownership marker |
| Baseline compatibility | Build log baseline validation entries; `Incremental` failures name the mismatched input |
| Unchanged Unity settings | Settings touched by scopes return to their saved values after the run |
| DLC output isolation | Add-on output root differs from base content and Player roots |

When a build fails, keep the Result Manifest and log, fix the reported owner and
constraint, and rerun. Do not edit ownership markers, journals, or baseline files
by hand.

## Build model

| Name | Meaning |
| --- | --- |
| Build Profile | A persistent asset of type `BuildProfile` containing product identity and a build recipe. |
| Build Recipe | The authored build nodes, configurations, incrementality, and dependency edges in a Build Profile. |
| Build Preset | A Quick Setup template used to select standard build nodes. Applying it changes the current build recipe; non-standard nodes are retained and may be disabled. A recipe may not match any preset. |
| Build Step | A registered implementation of `IBuildStep` and `[BuildStepRegistration]`. |
| Build Node (`Invocation`) | A node in the Build Profile that references a step type and its configuration. The serialized field and API names retain `Invocation`. A selected build node runs at most once per build. |
| Staged Publication (`IBuildDeferredPublication`) | A persistent output staged by a step and handed to the runner for publication. Only some steps produce one. |
| Transaction / Journal | Durable state used by specific operations to stage files, record ownership, recover an interrupted process, and commit or roll back. |
| Publication Barrier (`BuildPublicationBarrier`) | The single point where the runner commits or rolls back every staged publication registered for a build. |

### Build Node (`Invocation`)

| Field | Meaning |
| --- | --- |
| `Enabled` | Membership in the saved build recipe |
| `Invocation ID` | Build-node identity used by dependencies, CI, state paths, and evidence |
| `Step Type` | Registered implementation |
| `Configuration` | Optional or required persistent `ScriptableObject` |
| `Incrementality` | `Clean` or `Incremental` |
| `Dependencies` | Ordered producer-to-consumer edges |

`Invocation ID` values are case-insensitively unique and may contain lowercase
ASCII letters, digits, `.`, `_`, or `-`.

### Dependencies

| Mode | Focused selection | Saved selection | Missing target |
| --- | --- | --- | --- |
| `Required` | Adds the dependency and its `Required` closure | Dependency must be enabled | Validation fails |
| `IfSelected` | Does not add membership | Orders the two build nodes when both are selected | Ignored |

List order is authoring order only. The compiler uses dependency edges and a stable topological sort.

```mermaid
flowchart LR
    H["hot-update"] -->|"IfSelected"| C["asset-content"]
    H -->|"IfSelected"| P["player"]
    C -->|"IfSelected"| P
```

Multiple edges may reference the same build node, but that build node executes once.

## Execution

```mermaid
flowchart LR
    A["Build Profile"] --> B["Selection and BuildRequest"]
    B --> C["Preflight"]
    C --> D["Compiled DAG"]
    D --> E["Execute selected build nodes"]
    E --> P["Register staged publications"]
    E --> R["Restore temporary Unity state"]
    P --> F["Publication barrier"]
    R --> F
    F --> G["Result Manifest"]
```

The runner:

1. Resolves the profile, build-node selection, overrides, and immutable request.
2. Acquires the project lease and verifies workspace recovery state.
3. Captures source and authoring provenance.
4. Compiles and validates the dependency graph.
5. Installs only the temporary Unity state required by selected steps.
6. Executes applicable build nodes serially.
7. Restores temporary Unity state.
8. Finalizes registered staged publications through one publication-barrier decision.
9. Writes and validates the terminal result manifest.

Execution is serial because Unity settings, `AssetDatabase`, Player settings, and most provider APIs are process-global or Editor-thread-bound. Run platform or profile matrices in separate Unity workspaces.

Not every Build Step produces a staged publication. A step that stages
persistent output registers `IBuildDeferredPublication` with
`BuildExecutionContext`. The runner publishes or rolls back registered
publications after temporary Unity state is restored.

### Preflight configuration checks

Preflight inspects the configurations selected by the recipe and blocks the build when it finds:

- a deployment group id or YooAsset package name repeated within one build;
- a capability gate that references an id the request cannot expose (only `cheat` today), which can never match;
- a DLL output directory that is unset, outside `Assets/`, shared with another group, or equal to the AOT output directory;
- a hot-update output group whose assembly source does not resolve to valid member asmdefs below `Assets/` or `Packages/`.

The last check is performed by the shared assembly resolver from the
`HotUpdateAssemblySource` assigned to each group. It rejects missing or
non-persistent asmdef paths, duplicate entries, invalid JSON, missing names,
Editor-only or test member assemblies, and reference cycles. References outside
the member set are treated as AOT-resident assemblies and must not resolve to
Editor-only or test asmdefs.

Projects without HybridCLR or YooAsset skip the provider-specific checks, because
the validator reads only selected configurations.

## Built-in steps

| Step | Responsibility |
| --- | --- |
| `player` | Build a Unity Player through `BuildPipeline.BuildPlayer` |
| `asset-content` | Build provider-owned content through an `AssetContentBuildConfiguration` |
| `hot-update` | Build provider-owned hot-update assemblies through a `HotUpdateBuildConfiguration` |
| `atlas-pipeline` | Prepare Atlas content through an `AtlasPipelineBuildConfiguration` |
| `data-table-validation` | Run the DataTable pipeline `check` command before dependent content |
| `asset-path-audit` | Reject names and paths that fail supported Player, CDN, or Windows build hosts |

Player extension markers run in selection order and are disposed in reverse order after `BuildPlayer`.

## Integrations

| Integration | Package | Documentation |
| --- | --- | --- |
| Addressables | `com.unity.addressables` | [Addressables](Editor/BuildPipeline/Integrations/Addressables/README.md) |
| CycloneGames Atlas Pipeline | `com.cyclone-games.atlas-pipeline` | [Atlas Pipeline](Editor/BuildPipeline/Integrations/AtlasPipeline/README.md) |
| DataTable Pipeline | Repository `DataTable/Luban` launcher | [DataTable validation](Editor/BuildPipeline/Integrations/DataTable/README.md) |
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

During a Player invocation, the pipeline also installs these temporary runtime
assets in the configured `Resources` directory:

```text
<VersionInfo directory>/VersionInfoData.asset
<VersionInfo directory>/PlayerBuildMetadata.asset
```

Both files are generated by the build. Their fixed filenames are reserved;
do not create or edit them by hand. A generated asset left by an interrupted
process is handled by workspace recovery or removed on the next Player build.

Evidence is published to CI artifacts, so path fields in the Result Manifest are project-relative and free-form diagnostics drop absolute paths. A path outside the project is replaced by a stable digest, because no portable relative form exists for it.

Exit codes:

| Code | Meaning |
| --- | --- |
| `0` | Build or recovery succeeded |
| `1` | Build failed |
| `2` | Result evidence could not be written or confirmed |
| `3` | Another build owns the workspace lease |

Keep evidence when a build fails. A remaining `started.json` means terminal evidence was not confirmed.

## Recovery

Durable transaction journals and recovery state are stored below
`.buildpipeline/transactions`. A process interruption can leave a pending
state. The next normal build fails until recovery completes.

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
| Provider build metadata | `BuildMetadataContribution` through `BuildExecutionContext.RegisterBuildMetadataContribution` |
| Global Player invariant | `IPlayerBuildEnvironmentGuard` |
| Durable recovery | `IBuildRecoveryParticipant` and `[BuildRecoveryRegistration]` |

Optional providers live in separate Editor assemblies. They may use direct assembly references with `versionDefines`, or reflection when the package is optional. The shared contracts contain no vendor types.

### Provider build metadata

A build step or project integration can register opaque metadata before the
Player step:

```csharp
context.RegisterBuildMetadataContribution(
    new BuildMetadataContribution(
        "project.identity",
        1,
        "{\"identity\":\"provider-owned-value\"}"));
```

Provider ids are lowercase Build identifiers, unique within the run. Schema
versions are positive. Each payload is limited to 16 KiB, a build is limited
to 16 contributions and 64 KiB of total payload, and the set is sorted by
provider id when frozen. Registration after the Player freeze fails closed.

The provider owns payload validation and parsing. Payloads must not contain
secrets, tokens, private keys, user data, or absolute host paths. The Build
Core writes the payload without parsing it and records the same text in
`buildMetadata.contributions` in the Result Manifest.

## Directory layout and naming

`Editor/BuildPipeline` splits by responsibility.

| Directory | Responsibility |
| --- | --- |
| `Authoring` | Editor layer for Build Profiles and configuration assets: Inspector, recipe graph, preset catalog, path fields |
| `Core/Capabilities` | Capability gates and `ENABLE_CHEAT` symbol normalization |
| `Core/Compatibility` | Integration compatibility ranges, qualification catalog, compatibility evidence store |
| `Core/Contracts` | Public interfaces and data contracts; no provider types |
| `Core/Discovery` | Reflection discovery and registries for steps, preflight provisioners, adapters |
| `Core/Execution` | Request construction, node selection, command-line parsing, Runner |
| `Core/Policies` | Stateless decisions and path rules, constructible from a test |
| `Core/Recovery` | Workspace recovery service and recovery participants |
| `Core/Results` | Result Manifest, evidence session, redaction policy |
| `Core/State` | Temporary guards over Unity project settings |
| `Core/Transactions` | Publication barrier, global state transactions, output transactions |
| `Core/Validation` | Cross-asset preflight checks and the asset-path audit plan |
| `EntryPoints` | Command-line and menu entry points |
| `Integrations` | Optional provider integrations, one assembly each |
| `Presentation` | Editor windows and serialized-field mirrors |
| `Steps` | `IBuildStep` implementations |
| `Tests/Editor` | Module tests, assembly `Build.Pipeline.Tests.Editor` |

The suffix on a type name says how that type is discovered and called:

| Suffix | Meaning | Discovery |
| --- | --- | --- |
| `*Step` | `IBuildStep` implementation | `[BuildStepRegistration]`, collected by `BuildPipelineRegistry` |
| `*Validator` | Preflight checker implementing `IBuildPreflightProvisioner` | TypeCache reflection, deduplicated by `ProvisionerId` |
| `*Provisioner` | Integration-side preflight checker, same interface | Same as above |
| `*Policy` | Stateless decision or path rule | Direct call |
| `*Registry` | Lookup over reflection results or candidates | Constructed in `Discovery` |
| `*Transaction` | Persisted state change that must be recoverable | Called serially by the Runner |
| `*Scope` | `IDisposable` state boundary; leaving the `using` restores it | Direct `using` |

Preflight errors are written as `<owner>: <problem>. <action>`. The owner names the asset or build node that failed (for example `Hot-update invocation 'hot-update' package 'base'`), the problem states which convention is unmet, and the action states what to change.

## Application, content, and package versions

The Build Profile contains two application version values:

| Field | Use |
| --- | --- |
| `Application Version` | Native Player version in `major.minor.patch` form; written to `PlayerSettings.bundleVersion` |
| `Application Display Version` | Optional text for game UI, store pages, and support reports; empty uses `Application Version` |

`Application Display Version` does not change the native Player version. The
pipeline stores the configured text without parsing or joining it with another
version value. The project's release policy owns the display format.

The pipeline resolves build and content identity separately:

```text
BuildNumber = CI build number or detected revision number
ContentVersion = CI-allocated resource version (-pipelineContentVersion)
PackageVersion = ContentVersion by default
```

Batch-mode and Release builds require an explicit `-pipelineContentVersion`.
CI allocates the immutable resource version (for example
`res-<major>.<minor>.<build>`); the pipeline no longer derives `ContentVersion`
from Git commit count or from another VCS revision. Detected VCS provider,
revision, branch, commit count, and commit date are recorded as source metadata
(`effectiveIdentity` in the Result Manifest and the `source*` fields of
`VersionInfoData`), not as the resource version.

Interactive local iterations (non-batch `Development`,
`LocalReleasePreview`, and `LocalUpdatePreview`) resolve reserved sentinels
`9000001`, `9000002`, and `9000003`. An explicit `-pipelineContentVersion`
still wins over the sentinel, but local sentinel versions must never be
published.

Batch-mode and Release builds always resolve
`BuildIdentityOrigin.ExplicitOverride`; the retired `VersionControl` origin
cannot be constructed, and terminal Result Manifest `identityOrigin` values are
validated fail-closed.

For CI resource version `res-1.0.42`:

```text
ContentVersion: res-1.0.42
PackageVersion: res-1.0.42
```

The pipeline does not join these values into a new version string. A package configuration may override `PackageVersion` when that package has its own release cadence:

```text
BasePackage:      PackageVersion = <run-content-version>
EventPackage:     PackageVersion = <package-owned-version>
CharacterPackage: PackageVersion = <another-package-owned-version>
```

A release policy may explicitly assign a value such as
`0.1.0.42-abcdef12` to a package override. The pipeline stores that configured
value. It does not derive the string by joining Application, Content, and
revision values.

YooAsset stores the override on each `YooAssetPackageProfile`.
Addressables stores one override on `AddressablesBuildConfiguration`. An empty
override uses the run's `ContentVersion`. Package overrides must be portable
path segments: ASCII letters, digits, `.`, `_`, or `-`, with an alphanumeric
first and last character.

`VersionInfoData.packageVersion` records the run default. Each content result
records the package name and PackageVersion used by that provider.
The HybridCLR Release Baseline does not use PackageVersion because package
naming does not determine AOT compatibility.

Repeated builds of one release may reuse the same `ContentVersion` even when
their `BuildNumber` values differ, but the same `ContentVersion` must never
describe different bytes or a different Player identity. An explicit content
version is also required when VCS metadata is unavailable and source values are
supplied through command-line overrides.

An existing exact Package Version is not overwritten by default. Use
`-pipelineReplaceExactVersion` only for an intentional replacement.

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
| `-pipelineBuildNumber` | Native build and CI build number |
| `-pipelineContentVersion` | Explicit immutable resource version allocated by CI (required for batch/release) |
| `-pipelineSourceProvider` | Explicit source provider |
| `-pipelineSourceRevision` | Explicit source revision |
| `-pipelineSourceBranch` | Explicit source branch |
| `-pipelineCiProvider` | CI provider name |
| `-pipelineCiRunId` | CI run identifier |
| `-pipelineSelect` | Add a build-node ID to the focused selection |
| `-pipelineRecipe` | Define a build node as `<id>=<step-type>` |
| `-pipelineStepConfig` | Override a build-node configuration |
| `-pipelineStepIncrementality` | Override `Clean` or `Incremental` |
| `-pipelineStepDependency` | Add `Required` or `IfSelected` dependency |
| `-pipelineDevelopment` | Enable Development Player options |
| `-pipelineExportAndroidProject` | Export an Android Gradle project |
| `-pipelineEnableCheat` | Request `ENABLE_CHEAT` for the run |
| `-pipelineDisableCheat` | Do not apply `ENABLE_CHEAT` for the run |
| `-pipelineAllowExternalOutput` | Permit a validated external output |
| `-pipelineRecoverOnly` | Run recovery without a normal build |
| `-pipelineReplaceExactVersion` | Permit replacement of an existing exact Package Version |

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
- [DataTable validation](Editor/BuildPipeline/Integrations/DataTable/README.md)
- [YooAsset 3](Editor/BuildPipeline/Integrations/YooAsset3/README.md)
- [HybridCLR](Editor/BuildPipeline/Integrations/HybridCLR/README.md)
- [HybridCLR + Obfuz](Editor/BuildPipeline/Integrations/HybridCLRObfuz/README.md)
- [Obfuz Player](Editor/BuildPipeline/Integrations/Obfuz/README.md)
- [Performance Testing](Editor/BuildPipeline/Integrations/PerformanceTesting/README.md)
