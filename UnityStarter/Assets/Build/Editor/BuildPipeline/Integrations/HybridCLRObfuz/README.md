# HybridCLR + Obfuz Hot-Update Provider

[简体中文](README.SCH.md)

This provider combines HybridCLR assembly generation with Obfuz4HybridCLR hot-update DLL processing. It implements the generic `hot-update` step and inherits the standard HybridCLR output ownership, recovery, and publication contract.

Requirements:

- `com.code-philosophy.hybridclr` `9.1.0`
- `com.code-philosophy.obfuz` `4.0.0`
- `com.code-philosophy.obfuz4hybridclr` `4.0.0`
- saved `ProjectSettings/Obfuz.asset`
- compiled `Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine`

## Configuration

Create `CycloneGames/Build/Hot Update/HybridCLR + Obfuz`.

The asset extends `HybridCLRBuildConfiguration` and uses the same assembly output groups, AOT directory, toolchain provisioning, and output safety rules.

## Execution

```mermaid
flowchart LR
    A["HybridCLR generation"] --> B["Obfuz4HybridCLR processing"]
    B --> C["Verify DLL and manifests"]
    C --> D["Stage output transaction"]
    D --> E["Unified publication decision"]
```

The provider:

1. Validates HybridCLR, Obfuz, and Obfuz4HybridCLR Editor APIs.
2. Verifies the generated Encryption VM.
3. Generates HybridCLR output.
4. Runs Obfuz4HybridCLR post-processing.
5. Verifies each configured group and shared AOT metadata.
6. Registers the output for deferred publication.

## Incrementality

This provider supports `Clean` only. The audited Obfuz4HybridCLR API consumes an implicit stripped-AOT directory and cannot accept the pipeline's validated Release baseline path. Incremental requests fail preflight.

## Player assembly obfuscation

This provider does not enable Player assembly obfuscation. Player obfuscation requires an independent `ObfuzPlayerBuildExtensionConfiguration` in the Player extension selection.

| Hot-update provider | Player Obfuz extension | Result |
| --- | --- | --- |
| HybridCLR + Obfuz | Not selected | Hot-update DLLs obfuscated; Player assemblies unchanged |
| HybridCLR + Obfuz | Selected | Hot-update DLLs and Player assemblies obfuscated |

## Recipe guidance

- Select one HybridCLR-family invocation per run.
- Use Assembly Output Groups for multiple deployment identities.
- Keep the `player` invocation configuration for Player extension selection only.
- Do not combine this provider with another HybridCLR provider in the same run.
- Do not enable per-build Cheat when HybridCLR generation participates in the Player build.

## CI

1. Restore all three locked packages.
2. Restore Obfuz settings and generated Encryption VM source.
3. Run provisioning before Unity compilation.
4. Run the canonical batch-mode build with a Clean hot-update invocation.
5. Archive runtime DLLs, AOT metadata, terminal evidence, and required vendor reports.

## Recovery

After interruption, use **Workspace Health** and explicit recovery. Do not delete journals, ownership markers, generated Encryption VM code, vendor settings, or staged package output while recovery is pending.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Provider unavailable | Verify all three required Editor types are present |
| Encryption VM missing | Run Obfuz provisioning and wait for compilation |
| Incremental rejected | Use Clean |
| Player remains unobfuscated | Add the Obfuz Player extension marker |
| Output ownership mismatch | Recover the owning transaction or choose a new output root |
