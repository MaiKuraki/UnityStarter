# HybridCLR + Obfuz Hot-Update Provider

English | [简体中文](README.SCH.md)

This provider combines HybridCLR assembly generation with Obfuz4HybridCLR hot-update DLL processing. It implements the generic `hot-update` step and inherits the standard HybridCLR output ownership, recovery, and publication contract.

Requirements:

- `com.code-philosophy.hybridclr` `9.1.0`
- `com.code-philosophy.obfuz` `4.0.0`
- `com.code-philosophy.obfuz4hybridclr` `4.0.0`
- an `ObfuzBuildPolicy`
- saved `ProjectSettings/Obfuz.asset`
- compiled `Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine`

## Configuration

Create `CycloneGames/Build/Hot Update/HybridCLR + Obfuz`.

The asset extends `HybridCLRBuildConfiguration` and uses the same assembly output groups, AOT directory, toolchain provisioning, and output safety rules.

Assign `ObfuzBuildPolicy` in **Obfuz Build Policy**. A HotUpdate-only build
recipe does not require a Player invocation.

## Execution

```mermaid
flowchart LR
    A["Strategy factory"] --> B["Clean or baseline-backed implementation"]
    B --> C["Obfuz4HybridCLR processing"]
    C --> D["Verify DLL, manifests, and compatibility fingerprints"]
    D --> E["Stage output for publication"]
    E --> F["Unified publication decision"]
```

The provider:

1. Validates HybridCLR, Obfuz, and Obfuz4HybridCLR Editor APIs.
2. Verifies the generated Encryption VM.
3. Selects a run-local Clean or Baseline strategy.
4. Generates HybridCLR output and runs Obfuz4HybridCLR post-processing.
5. Verifies each configured group and shared AOT metadata.
6. Registers the output as a staged publication.

## Incrementality

The provider supports two implementation strategies:

| Strategy | Input | Player build |
| --- | --- | --- |
| `Clean` | Current HybridCLR generation and Obfuz settings | The existing Clean generation path may invoke its internal Player build |
| `Baseline` | A validated Release baseline plus HotUpdate-only compilation | No `BuildPipeline.BuildPlayer` call |

Baseline-backed Incremental builds require a baseline created by a successful qualified Release Player build. Before compilation, the provider checks policy, package, active assembly, Encryption VM, static key, Dynamic Key ID, Dynamic Key target/backend/assembly compatibility, and obfuscation configuration evidence.

Local Update Preview can use the same Baseline strategy. It consumes a validated
baseline without publishing or replacing it and uses the shared Build persisted
development seed mode.

The audited Obfuz4HybridCLR API reads HybridCLR's implicit stripped-AOT directory. The Baseline strategy therefore uses a provider-local Scope that:

1. snapshots the existing implicit directory through `HybridCLRGenerationTransaction`;
2. replaces its contents only for the Scope lifetime with the manifest-validated baseline AOT assemblies;
3. restores the original directory on success, exception, cancellation, and recorded recovery paths;
4. never permanently copies baseline files into the implicit directory and never writes `ProjectSettings`.

After generation, `MethodBridge.inc` and `AOTGenericReferences.cs` must match the Player baseline fingerprints. A mismatch fails with `Full Player rebuild required`.

If the installed HybridCLR or Obfuz4HybridCLR layout does not expose the required incremental seam, the provider logs the incompatibility and falls back to Clean generation. Clean must remain supported by the installed packages.

## Player assembly obfuscation

This provider obtains its Obfuz scope from the policy assigned to `HybridCLRObfuzBuildConfiguration`. Player assembly obfuscation is emitted only when a Player invocation also selects `ObfuzPlayerBuildExtensionConfiguration`.

| Hot-update provider | Player Obfuz extension | Result |
| --- | --- | --- |
| HybridCLR + Obfuz | Not selected | Hot-update DLLs obfuscated; HotUpdate-only build allowed |
| HybridCLR + Obfuz | Selected with the same policy | Hot-update DLLs and Player assemblies obfuscated |

If both sources select an `ObfuzBuildPolicy`, they must reference the same policy asset.

## Build recipe guidance

- Select one HybridCLR-family invocation per run.
- Use Assembly Output Groups for multiple deployment identities.
- A `player` invocation is optional for HotUpdate-only build recipes.
- When a `player` invocation is present, keep its configuration for Player extension selection only.
- Do not combine this provider with another HybridCLR provider in the same run.
- Do not enable per-build Cheat when HybridCLR generation participates in the Player build.

## CI

1. Restore all three locked packages.
2. Restore Obfuz settings and generated Encryption VM source.
3. Run provisioning before Unity compilation.
4. Publish a Clean Release baseline from a qualified Player build.
5. Run the canonical batch-mode build with the HotUpdate invocation.
6. Archive runtime DLLs, AOT metadata, terminal evidence, and required vendor reports.

## Recovery

After interruption, use **Workspace Health** and explicit recovery. Do not delete journals, ownership markers, generated Encryption VM code, vendor settings, or staged package output while recovery is pending.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Provider unavailable | Verify all three required Editor types are present |
| Encryption VM missing | Run Obfuz provisioning and wait for compilation |
| Incremental baseline missing | Run a qualified Clean Release Player build first |
| Incremental fingerprint changed | Run a Full Player rebuild and publish a new baseline |
| Obfuz policy missing | Assign `ObfuzBuildPolicy` on this provider |
| Player and HotUpdate policies differ | Reference the same policy asset from both configurations |
| Player remains unobfuscated in a Player build | Add the Obfuz Player extension marker |
| Output ownership mismatch | Recover `HybridCLROutputTransaction` or choose a new output root |
