# HybridCLR + Obfuz Hot-Update Provider

English | [简体中文](README.SCH.md)

This provider combines HybridCLR assembly generation with
Obfuz4HybridCLR hot-update DLL processing. It implements
`IHybridCLRHotUpdateProcessor`.

## Requirements

- `com.code-philosophy.hybridclr` `9.1.0`
- `com.code-philosophy.obfuz` `4.0.0`
- `com.code-philosophy.obfuz4hybridclr` `4.0.0`
- an `ObfuzBuildPolicy`
- saved `ProjectSettings/Obfuz.asset`
- compiled `Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine`

## Configuration

Create `CycloneGames/Build/Hot Update/HybridCLR + Obfuz`.

The asset extends `HybridCLRBuildConfiguration`. Assign an `ObfuzBuildPolicy`
in **Obfuz Build Policy**. A HotUpdate-only recipe does not require a Player
invocation.

## Integration boundary

HybridCLR owns:

- assembly group validation
- generation transactions
- Baseline AOT directory binding and restoration
- output staging
- baseline publication coordination

Obfuz owns:

- Obfuz and Obfuz4HybridCLR API validation
- Obfuz generation paths in `HybridCLRGenerationPlan`
- DLL obfuscation
- MethodBridge and AOTGenericReferences generation
- Obfuz compatibility fingerprint validation
- Obfuz Editor configuration controls

## Clean

```mermaid
flowchart LR
    A["HybridCLR generation"] --> B["Obfuz DLL processing"]
    B --> C["MethodBridge and AOT references"]
    C --> D["Verify output"]
    D --> E["Stage publication"]
```

## Baseline

The Baseline strategy runs two compilation and processing passes:

1. Compile hot-update DLLs.
2. Obfuscate DLLs.
3. Generate `MethodBridge.inc` and `AOTGenericReferences.cs`.
4. Synchronously import the generated source.
5. Repeat compilation and Obfuz processing.
6. Compare `MethodBridge.inc` and `AOTGenericReferences.cs` with the Player
   baseline.

The second pass is required because the first generated
`AOTGenericReferences.cs` contributes to the final reference closure.

The validated AOT directory remains active through both passes. It is restored
after the processor exits.

## Player assembly obfuscation

Player assembly obfuscation is emitted only when a Player invocation selects
`ObfuzPlayerBuildExtensionConfiguration`.

| Hot-update provider | Player Obfuz extension | Result |
| --- | --- | --- |
| HybridCLR + Obfuz | Not selected | Hot-update DLLs obfuscated |
| HybridCLR + Obfuz | Selected with the same policy | Hot-update DLLs and Player assemblies obfuscated |

Both policy sources must reference the same policy asset.

## Limits

- One HybridCLR-family invocation is supported per run.
- A HotUpdate-only recipe may omit the Player invocation.
- Per-build Cheat cannot be combined with a HybridCLR Player build.
- Incremental generation requires a matching qualified Release baseline.

## CI

1. Restore all three locked packages.
2. Restore Obfuz settings and the generated Encryption VM source.
3. Run provisioning before compilation.
4. Publish a Clean Release baseline from a qualified Player build.
5. Run the batch-mode HotUpdate build.
6. Archive DLLs, AOT metadata, result evidence, and required vendor reports.

## Recovery

Use **Workspace Health** and explicit recovery. Do not delete journals, ownership
markers, generated Encryption VM code, vendor settings, or staged output.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Provider unavailable | Verify the three required packages are installed |
| Encryption VM missing | Run Obfuz provisioning |
| Baseline missing | Run a qualified Clean Release Player build |
| Fingerprint changed | Rebuild the Full Player and publish its baseline |
| Policy missing | Assign `ObfuzBuildPolicy` |
| HotUpdate and Player policies differ | Reference the same policy asset |
| Player assemblies remain unobfuscated | Add the Obfuz Player extension |
| Output ownership mismatch | Recover `HybridCLROutputTransaction` or use a new output root |
