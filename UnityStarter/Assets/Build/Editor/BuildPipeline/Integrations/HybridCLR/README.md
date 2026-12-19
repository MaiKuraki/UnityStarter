# HybridCLR Integration

English | [简体中文](README.SCH.md)

The HybridCLR provider implements the generic `hot-update` step. It compiles the
configured assemblies, publishes their DLL outputs and shared AOT metadata, and
registers the staged output for downstream content and Player steps.

Current package: `com.code-philosophy.hybridclr` `10.0.0`.

## Configuration

Create `CycloneGames/Build/Hot Update/HybridCLR` and assign it to an enabled
`hot-update` invocation.

| Field | Contract |
| --- | --- |
| `Assembly Output Groups` | One or more deployment groups |
| `Deployment Group ID` | Stable identity used by downstream content configuration |
| `Assembly Source` | `HotUpdateAssemblySource` asset resolving asmdefs below `Assets/` or `Packages/` |
| `DLL Output Directory` | Build-exclusive folder below `Assets/` |
| `AOT Metadata Directory` | Shared build-exclusive folder below `Assets/` |
| `Auto-Provision Toolchain` | Allows preflight to install or repair the HybridCLR toolchain |

Group outputs and the AOT directory must not overlap. A non-empty output folder
must contain a valid `.buildpipeline-owner.json`.

The provider does not interpret group IDs.

## Assembly source and ordering

Each output group references a `HotUpdateAssemblySource` ScriptableObject.
`HotUpdateAssemblyDefinitionSource` is the shared project-neutral source that
stores explicit asmdef references. A project may provide its own
`HotUpdateAssemblySource` implementation, for example one backed by stable asset
identities; sources only supply asmdef paths and do not bypass shared resolution.

`HotUpdateAssemblyResolver` resolves every member asmdef below `Assets/` or
`Packages/` and fails closed when a path is not a persistent `.asmdef` main
asset, names are missing, entries are duplicated, JSON is invalid, or a member
is Editor-only or a test assembly. References outside the member set are treated
as AOT-resident assemblies and must not resolve to Editor-only or test asmdefs.

Members are sorted into a dependency graph. In-set dependencies precede their
dependents in generated `HotUpdate.bytes` manifests and staging order; cycles
fail the build.

A Capability Gate selects build content. It does not change Unity asmdef
compilation. A gated assembly must also define matching `defineConstraints`.

Assembly scope is configured in the HybridCLR and HybridCLR + Obfuz hot-update
step configurations: the Assembly Output Groups of
`HybridCLRBuildConfiguration`, each backed by a `HotUpdateAssemblySource`. Each
build writes the active groups into HybridCLR's own settings asset
(`HybridCLRSettings.asset`), so no asmdef entries are needed there. A list
hand-written into HybridCLR settings applies only to manual generation, and the
two disagree as soon as either side changes.

## Run-scoped assembly settings

Preflight evaluates the active output groups and updates this Editor session's
HybridCLR settings:

- `hotUpdateAssemblyDefinitions`: active group asmdefs
- `hotUpdateAssemblies`: cleared
- `preserveHotUpdateAssemblies`: cleared

The integration does not call `HybridCLRSettings.Save()`. Normal success and
failure cleanup restore the original arrays. `ScriptingAssemblies.json` in a
Desktop staged Player is checked before publication.

## Which settings still need authoring

Through the pipeline, these are the only fields in `HybridCLRSettings.asset` that
still need authoring. The assembly lists are written by the build.

| Field | Ownership |
| --- | --- |
| `hotUpdateAssemblyDefinitions` | Overwritten per run, restored afterwards |
| `hotUpdateAssemblies`, `preserveHotUpdateAssemblies` | Cleared per run |
| `outputLinkFile`, `outputAOTGenericReferenceFile` | Authored; the only source for the whole pipeline. Update `.gitignore` when moving them below `Assets/` |
| `enable`, `useGlobalIl2cpp`, both repository URLs | Authored; provider and toolchain resolution |
| `linkPreserveLevel`, both iteration limits | Authored; affect the preserve surface and generation cost |

The persisted list applies only to a manual `HybridCLR/Generate/*` run and should
match the release-minimal set. To produce artifacts that include Cheat, run a
profile with `cheatBuildMode: Enabled`. Editing the list by hand puts Cheat types
into the local `link.xml`; incremental builds do not regenerate that file, so the
stale entries reach later artifacts through il2cpp.

Changing any field changes `hybridCLRSettingsHash`, which invalidates existing
baselines. The next incremental build needs a Clean run first.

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
payloads beside them. `HotUpdate.bytes` lists members in dependency-first
topological order.

Managed output publication replaces the complete active inventory. An existing
owned directory may contain paired stale `*.dll.bytes` and `.meta` files that
are absent from the current owner manifest; these are treated as generated
cleanup candidates. The transaction archives the whole previous directory,
removes the stale pair on commit, and restores the same bytes on rollback. Any
other undeclared file fails closed.

Generated `.meta` files use `\n` line endings with a fixed field layout, so
their recorded size and SHA-256 identity are identical on Windows and Unix
build hosts.

CI staging copies only files listed by the owner marker. An unlisted file in a
source output directory never enters a Code package or remote release artifact.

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
- The global-state scope normalizes `ENABLE_CHEAT` before compilation, so hot-update DLLs and the Player share one symbol set; whether cheat ships is decided by the Build Profile and the Output Group capability gate.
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
