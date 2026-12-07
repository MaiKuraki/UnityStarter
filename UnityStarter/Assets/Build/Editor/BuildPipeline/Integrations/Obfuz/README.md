# Obfuz Player Build Integration

[简体中文](README.SCH.md)

The Obfuz Player integration is a Player build extension. Its marker selects the persisted Obfuz BuildPipeline integration. The adapter validates package availability, `buildPipelineSettings.enable`, and the generated Encryption VM before Unity enters `BuildPipeline.BuildPlayer`.

This integration does not obfuscate hot-update DLLs. HybridCLR + Obfuz handles that separate workflow.

## Requirements

- supported `com.code-philosophy.obfuz` package
- saved `ProjectSettings/Obfuz.asset`
- `buildPipelineSettings.enable = true` when the marker is selected
- compiled `Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine`
- generated VM source whose `SecretKey` and `OpCodeCount` headers match the current Obfuz settings

The Build module does not install Obfuz, choose rules, or regenerate the Encryption VM source during a Player build.
When an `ObfuzProvisioningProfile` is assigned, the Build module applies run-scoped secret seeds and regenerates the
runtime key `.bytes` files before the first invocation.

## Authoring

1. Open the `player` invocation.
2. Create or select `PlayerBuildExtensionSelection`.
3. Add the **Obfuz** marker.
4. Assign the selection to the `player` invocation.
5. Assign an `ObfuzProvisioningProfile` to the marker when automatic development or CI key provisioning is required.
6. Save BuildData, the selection, the marker, the profile, and `ProjectSettings/Obfuz.asset`.

```mermaid
flowchart LR
    A["Player invocation"] --> B["PlayerBuildExtensionSelection"]
    B --> C["Obfuz marker"]
    C --> D["Validate package, setting, VM"]
    D --> E["BuildPlayer"]
```

The marker contains only the optional provisioning profile reference. Obfuz rules and options remain in vendor settings.

## Secret provisioning profile

Create the profile in the consuming project with
`Create > CycloneGames > Build > Obfuz > Provisioning Profile`. The Build integration does not ship a default profile
asset because non-Obfuz projects do not need one.

`ObfuzProvisioningProfile` stores environment variable names, never secret values:

| Field | Default |
| --- | --- |
| `Profile Id` | `release` |
| `Activation Environment Variable` | `OBFUZ_KEY_PROFILE` |
| `Activation Value` | `release` |
| `Static Secret Environment Variable` | `OBFUZ_STATIC_SECRET_SEED` |
| `Dynamic Secret Environment Variable` | `OBFUZ_DYNAMIC_SECRET_SEED` |
| `Require Dynamic Secret` | Off |

Development and Local Release Preview may use the persisted `ProjectSettings/Obfuz.asset` seeds when the activation
value is absent. Release builds fail closed unless the activation variable matches and all required secret variables
are present.

The provisioner applies the selected seeds in memory, runs Obfuz's `GenerateSecretKeyFile` operation, imports the
generated `.bytes` files synchronously, and restores the original in-memory settings and file bytes after all build
steps. The terminal clean-source check therefore sees the original source-controlled files.
The key output directories, `.bytes` files, and adjacent `.meta` files must already be source-controlled. A mismatched
file/meta pair blocks preflight instead of letting AssetDatabase repair mutate the workspace.

The provisioner does not write secret values into `ObfuzProvisioningProfile`, `ProjectSettings/Obfuz.asset`, logs,
or build evidence. Evidence uses hashes only.

The Build log emits `[Obfuz] Provisioned profile ... StaticKeyFingerprint=<16-hex>`, using the first eight bytes of
the runtime key's SHA-256 hash. `ObfuzRuntimeBootstrap` emits the same fingerprint for installed Static and Dynamic
scopes so Player logs can be matched to the provisioning run without exposing seeds or key bytes.

## Encryption VM contract

The Encryption VM source is a compile-time artifact. It is not regenerated inside a build because the new C# would
require a domain reload before Obfuz4HybridCLR or Player builds could use it.

The Build integration verifies that the committed `GeneratedEncryptionVirtualMachine.cs` header matches
`Code Generation Secret Key` and `Encryption Op Code Count`. When the VM contract changes, run
`Obfuz > GenerateEncryptionVM` once, wait for Unity compilation, commit the generated source, and rebuild both Player
and hot-update outputs.

## Lifecycle

The Obfuz extension revalidates its contract immediately before the Player build. Extension sessions begin in selection order and are disposed in reverse order.

The environment guard enforces:

| Obfuz BuildPipeline enabled | Obfuz marker selected | Result |
| --- | --- | --- |
| No | No | Allowed |
| Yes | Yes | Allowed after validation |
| Yes | No | Blocked |
| No | Yes | Blocked |

Build never saves or toggles the persisted Obfuz setting. A provisioning profile changes in-memory values only.

## CI

1. Restore the exact Unity Editor and Obfuz package.
2. Restore the persisted development Obfuz settings, committed VM source, and key output directories including `.meta` files.
3. Configure protected environment variables:
   - `OBFUZ_KEY_PROFILE=release`
   - `OBFUZ_STATIC_SECRET_SEED`
   - `OBFUZ_DYNAMIC_SECRET_SEED` when dynamic secrets are required
4. Assign the version-controlled `ObfuzProvisioningProfile` to the Obfuz marker.
5. Invoke the canonical batch-mode build once; key provisioning runs automatically before the first step.
6. Keep the CI workspace ephemeral because generated runtime key files temporarily contain release values.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Obfuz not offered | Install a compatible package and wait for compilation |
| Marker selected, pipeline disabled | Enable and save the Obfuz BuildPipeline setting |
| Pipeline enabled, marker absent | Add the Obfuz marker or disable the setting |
| Encryption VM unavailable | Run vendor provisioning and compile the generated source |
| Release build rejects persisted secrets | Set `OBFUZ_KEY_PROFILE=release` and the required secret variables |
| VM source does not match settings | Run `Obfuz/GenerateEncryptionVM`, wait for compilation, and commit the generated source |
| Build succeeds but runtime fails | Inspect vendor reports, stripping/AOT behavior, and target runtime logs |
