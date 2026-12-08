# HybridCLR Integration

English | [简体中文](README.SCH.md)

The HybridCLR provider implements the `hot-update` step. It compiles configured
assemblies, stages runtime DLLs and shared AOT metadata, and registers the
staged output for publication.

Current project package: `com.code-philosophy.hybridclr` `9.1.0`.

## Configuration

Create `CycloneGames/Build/Hot Update/HybridCLR` and assign it to an enabled `hot-update` invocation.

| Field | Contract |
| --- | --- |
| `Assembly Output Groups` | One or more deployment groups |
| `Deployment Group ID` | Stable group identity used by downstream content configuration |
| `Assembly Definitions` | Project asmdef main assets below `Assets/` |
| `DLL Output Directory` | Build-exclusive folder below `Assets/` |
| `AOT Metadata Directory` | Shared build-exclusive folder below `Assets/` |
| `Auto-Provision Toolchain` | Allows preflight to install or repair the HybridCLR toolchain |

Every group output and the AOT directory must be different and non-overlapping. Existing non-empty folders require valid `.buildpipeline-owner.json` evidence.

Package asmdefs are rejected. The Build module does not hard-code business group names such as Cheat or LiveContent.

A Capability Gate selects build content; it does not control Unity asmdef compilation. A gated assembly must also declare a matching `defineConstraints` entry. For example, an assembly used only by `ENABLE_CHEAT` builds should declare `defineConstraints: ["ENABLE_CHEAT"]`.

## Run-scoped assembly settings

`Assembly Output Groups` define the hot-update assemblies for each build. Preflight evaluates the current `BuildRequest` Capability Gates, selects the active groups, and synchronizes the following HybridCLR fields for the current Editor session:

- `hotUpdateAssemblyDefinitions`: replaced with the asmdefs referenced by active groups
- `hotUpdateAssemblies`: cleared
- `preserveHotUpdateAssemblies`: cleared

The fields are changed only in the current Editor session. Normal success and failure cleanup restore the original arrays. The integration never calls `HybridCLRSettings.Save()`, so `ProjectSettings/HybridCLRSettings.asset` is not rewritten. If the Editor process terminates, the asset remains unchanged and is loaded from disk after restart.

HybridCLR Player postprocessing reads the same settings object. A disabled group is not added to `ScriptingAssemblies.json` by the HybridCLR patch. Whether Unity compiles the assembly into the Player is still controlled by the asmdef `defineConstraints`. Release baseline hashes use the canonical settings.

After a Desktop `BuildPlayer` completes, the pipeline reads `ScriptingAssemblies.json` from the staged output before publication. The build fails and rolls back Player publication when an active group assembly is missing or an inactive group assembly remains in the startup list. Other targets run the same check when their staged output contains the file.

## Artifacts

```text
<group-output>/
  <AssemblyName>.dll.bytes
  HotUpdate.bytes

<aot-output>/
  <AssemblyName>.dll.bytes
  AOT.bytes
```

`.bytes` identifies a downloadable byte payload. `HotUpdate.bytes` and `AOT.bytes` are JSON manifests listing binary assembly payloads.

## Clean

```mermaid
flowchart LR
    A["Validate groups"] --> B["Provision toolchain"]
    B --> C["Generate HybridCLR output"]
    C --> D["Verify manifests and DLLs"]
    D --> E["Stage output for publication"]
    E --> F["Unified terminal decision"]
```

Clean calls the HybridCLR generation APIs and stages every enabled group.
Output folders are available to dependent content builds and remain owned by
`HybridCLROutputTransaction` until publication completes.

## Release baseline

A successful Clean Release can publish a HybridCLR release baseline only when:

- the request is a qualified Release build
- incrementality is Clean
- exactly one Player invocation directly depends on the hot-update invocation
- all steps, publications, and terminal evidence succeed

Local Release Preview and Local Update Preview never publish a baseline. Local
Update Preview can consume an existing qualified Release baseline and cannot
replace it.

The baseline directory is:

```text
<BuildRoot>/.buildpipeline/baselines/hybridclr/
  <BuildTarget>/<ScriptingBackend>/<release-key>/
    baseline.json
    AOT/*.dll
```

`release-key` binds application ID, application version, and invocation ID. The manifest also binds target, backend, Unity version, HybridCLR identity, settings hashes, Player settings, assembly inventory, source provenance, sizes, and SHA-256 hashes.

## Incremental

Incremental compiles hot-update DLLs against a validated pipeline-owned Release baseline. It never uses the current global stripped-AOT directory as a substitute.

Missing, modified, incomplete, cross-target, or incompatible baseline evidence fails preflight.

Incremental supports a qualified Release build without a Player invocation and
also supports Local Update Preview. Local Update Preview resolves the baseline
from the same Build Root. A dirty source workspace does not bypass baseline
identity or compatibility validation.

## Provider limits

- One process-global HybridCLR generation session is supported per run.
- Multiple HybridCLR-family invocations in one run are rejected.
- Use Assembly Output Groups for multiple deployment identities. Do not create separate HybridCLR invocations for that purpose.
- HybridCLR and per-build `ENABLE_CHEAT` cannot be combined for a Player build with the current provider API.
- `Auto-Provision Toolchain` requires Git and network access to the configured repositories.

## CI

1. Restore the exact Unity Editor, HybridCLR package, settings, platform SDK, and generated native data.
2. Provision the toolchain or enable `Auto-Provision Toolchain`.
3. Run the canonical batch-mode build entry point.
4. Archive hot-update output, AOT metadata, terminal result evidence, and a qualifying baseline.

## Recovery

After interruption, **Build > Pipeline > Workspace Health** blocks normal builds until recovery completes. Do not delete journals, ownership markers, output folders, or baselines manually.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Toolchain missing | Provision it or enable Auto-Provision |
| Output ownership mismatch | Use a new output root or recover `HybridCLROutputTransaction` |
| Release baseline not published | Verify Clean Release and one direct Player consumer |
| Incremental baseline rejected | Restore the matching complete baseline |
| Multiple HybridCLR invocations | Consolidate into one invocation with output groups |
| Cheat Player rejected | Disable per-build Cheat or use a provider supporting invocation defines |
