# HybridCLR Integration

English | [简体中文](README.SCH.md)

The HybridCLR provider implements the generic `hot-update` step. It compiles the
configured assemblies, publishes their DLL outputs and shared AOT metadata, and
registers the staged output for downstream content and Player steps.

Current package: `com.code-philosophy.hybridclr` `9.1.0`.

## Configuration

Create `CycloneGames/Build/Hot Update/HybridCLR` and assign it to an enabled
`hot-update` invocation.

| Field | Contract |
| --- | --- |
| `Assembly Output Groups` | One or more deployment groups |
| `Deployment Group ID` | Stable identity used by downstream content configuration |
| `Assembly Definitions` | Project asmdef assets below `Assets/` |
| `DLL Output Directory` | Build-exclusive folder below `Assets/` |
| `AOT Metadata Directory` | Shared build-exclusive folder below `Assets/` |
| `Auto-Provision Toolchain` | Allows preflight to install or repair the HybridCLR toolchain |

Group outputs and the AOT directory must not overlap. A non-empty output folder
must contain a valid `.buildpipeline-owner.json`.

Package asmdefs are rejected. The provider does not interpret group IDs.

A Capability Gate selects build content. It does not change Unity asmdef
compilation. A gated assembly must also define matching `defineConstraints`.

## Run-scoped assembly settings

Preflight evaluates the active output groups and updates this Editor session's
HybridCLR settings:

- `hotUpdateAssemblyDefinitions`: active group asmdefs
- `hotUpdateAssemblies`: cleared
- `preserveHotUpdateAssemblies`: cleared

The integration does not call `HybridCLRSettings.Save()`. Normal success and
failure cleanup restore the original arrays. `ScriptingAssemblies.json` in a
Desktop staged Player is checked before publication.

## Artifacts

```text
<group-output>/
  <AssemblyName>.dll.bytes
  HotUpdate.bytes

<aot-output>/
  <AssemblyName>.dll.bytes
  AOT.bytes
```

`HotUpdate.bytes` and `AOT.bytes` are JSON manifests for the binary assembly
payloads beside them.

## Clean

```mermaid
flowchart LR
    A["Validate groups"] --> B["Provision toolchain"]
    B --> C["Generate HybridCLR output"]
    C --> D["Run selected processor"]
    D --> E["Verify manifests and DLLs"]
    E --> F["Stage output publication"]
```

Without a processor, Clean publishes the standard HybridCLR output directly.
An integration may supply `IHybridCLRHotUpdateProcessor` to add provider-specific
generation paths and post-processing.

## Release baseline

A Clean Release publishes a baseline when:

- the request is a qualified Release build
- incrementality is Clean
- exactly one Player invocation directly depends on the hot-update invocation
- all steps and publications succeed

The baseline directory is:

```text
<BuildRoot>/.buildpipeline/baselines/hybridclr/
  <BuildTarget>/<ScriptingBackend>/<release-key>/
    baseline.json
    AOT/*.dll
```

`baseline.json` records target, backend, Unity version, HybridCLR identity,
settings hashes, Player settings, assembly inventory, source provenance, file
sizes, and SHA-256 hashes.

## Incremental

Incremental compiles hot-update DLLs against a validated baseline. Before
compilation, `HybridCLRReleaseBaselineAotScope` replaces the implicit stripped
AOT directory and restores it after the selected processor finishes.

The Provider-neutral processor contract is `IHybridCLRHotUpdateProcessor`:

```text
IncludeVendorOutputPaths
IncludeVendorAotBinding
ConfigureGenerationPlan
ResolveHotUpdateAssemblySourceDirectory
ProcessCleanGeneration
ProcessIncrementalGeneration
```

HybridCLR-only builds pass no processor. Integration-specific behavior is
implemented outside this folder.

## Limits

- One process-global HybridCLR generation session is supported per run.
- Multiple HybridCLR-family invocations in one run are rejected.
- Use Assembly Output Groups for multiple deployment identities.
- HybridCLR and per-build `ENABLE_CHEAT` cannot be combined for a Player build.
- `Auto-Provision Toolchain` requires Git and network access.

## CI

1. Restore the exact Unity Editor, HybridCLR package, settings, platform SDK,
   and generated native data.
2. Provision the toolchain or enable `Auto-Provision Toolchain`.
3. Run the batch-mode build entry point.
4. Archive hot-update output, AOT metadata, result evidence, and a baseline
   when the build qualifies.

## Recovery

**Build > Pipeline > Workspace Health** blocks normal builds while recovery is
pending. Do not delete journals, ownership markers, output folders, or
baselines manually.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Toolchain missing | Provision it or enable Auto-Provision |
| Output ownership mismatch | Use a new output root or recover `HybridCLROutputTransaction` |
| Release baseline not published | Verify Clean Release and one direct Player consumer |
| Incremental baseline rejected | Restore the matching complete baseline |
| Multiple HybridCLR invocations | Consolidate into one invocation with output groups |
| Cheat Player rejected | Disable per-build Cheat |
