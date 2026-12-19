# HybridCLR + Obfuz Hot-Update Provider

English | [简体中文](README.SCH.md)

This provider combines HybridCLR assembly generation with
Obfuz4HybridCLR hot-update DLL processing. It implements
`IHybridCLRHotUpdateProcessor`.

## Requirements

- `com.code-philosophy.hybridclr` `10.0.0`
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

## Assembly ownership

The active asmdefs in `HybridCLRBuildConfiguration` own the hot-update member
set. Each active assembly output group resolves its members from its
`HotUpdateAssemblySource`; the build writes the complete member set to
HybridCLR settings and does not copy it into Obfuz's obfuscation list.

The Obfuz obfuscation set is explicit in `ProjectSettings/Obfuz.asset`
(`assembliesToObfuscate`, plus `Obfuz.Runtime` when `obfuscateObfuzRuntime` is
enabled). Only hot-update members in that explicit set are obfuscated.
Non-obfuscated hot-update members are copied to the Obfuz output by
Obfuz4HybridCLR. A non-obfuscated hot-update member that directly references an
obfuscated assembly must be explicitly configured in
`nonObfuscatedButReferencingObfuscatedAssemblies`; preflight fails closed and
reports the member and referenced assembly when that passthrough entry is
missing. The integration does not mutate Obfuz assembly settings.

MethodBridge, Reverse PInvoke Wrapper, and AOT Generic Reference generation
cover the complete hot-update member set and select obfuscated or raw inputs by
that same explicit set. Configure assembly groups on the Build configuration
asset. Do not add project assembly names to shared Build source. A name in
`nonObfuscatedButReferencingObfuscatedAssemblies` is passthrough only and does
not satisfy the planned obfuscation set.

## Clean

```mermaid
flowchart LR
    A["HybridCLR generation"] --> B["Obfuz DLL processing"]
    B --> C["MethodBridge and AOT references"]
    C --> D["Verify output"]
    D --> E["Stage publication"]
```

## Baseline

The Baseline strategy runs one compilation and Obfuz processing pass:

1. Compile hot-update DLLs.
2. Obfuscate DLLs.
3. Generate `MethodBridge.inc` and `AOTGenericReferences.cs`.
4. Compare `MethodBridge.inc` with the Player baseline.
5. Compare the AOT assembly, generic-type, and generic-method requirements in
   `AOTGenericReferences.cs` with the Player baseline.

The release baseline stores the structured AOT reference inventory in provider
evidence. A hot-update is compatible when its inventory is a subset of the
Full Player inventory. If it adds an assembly, type, or method, the build fails
with `Full Player rebuild required`.

Compatibility checks are composed from independent rules. The current provider
combines a MethodBridge rule and an AOT reference rule. Each rule owns its
evidence kinds, baseline capture, and incremental validation.

The raw `AOTGenericReferences.cs` file may differ when the hot-update inventory
is a textual subset of the Player inventory. The compatibility decision uses
the normalized inventory rather than the raw file hash.

The inventory reader requires the HybridCLR `AOTGenericReferences` sections for
AOT assemblies, generic types, and reference methods. An unknown writer format
fails before publication.

## Compatibility logs

Successful checks emit:

- baseline AOT inventory counts and checksum;
- MethodBridge baseline/actual length and SHA-256;
- AOT reference baseline/current counts, whether the raw file matched, and both
  inventory checksums.

Incremental failures emit the completed operation list without invoking
`BuildPipeline.BuildPlayer`. Logs contain file lengths, SHA-256 values, and
counts; they do not include secret key material.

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
| MethodBridge changed | Rebuild the Full Player and publish its baseline |
| AOT reference inventory adds entries | Rebuild the Full Player and publish its baseline |
| AOTGenericReferences writer format is unsupported | Align the pinned HybridCLR version and provider implementation |
| Policy missing | Assign `ObfuzBuildPolicy` |
| HotUpdate and Player policies differ | Reference the same policy asset |
| Player assemblies remain unobfuscated | Add the Obfuz Player extension |
| Output ownership mismatch | Recover `HybridCLROutputTransaction` or use a new output root |
| Hot-update DLL was obfuscated unexpectedly | Remove it from `ProjectSettings/Obfuz.asset` `assembliesToObfuscate` |
| Unobfuscated hot-update DLL is missing | Verify it is an active hot-update member and not listed in `assembliesToObfuscate` |
