# Obfuz Player Build Integration

[简体中文](README.SCH.md)

The Obfuz Player integration is a Player build extension. Its marker selects the persisted Obfuz BuildPipeline integration. The adapter validates package availability, `buildPipelineSettings.enable`, and the generated Encryption VM before Unity enters `BuildPipeline.BuildPlayer`.

This integration does not obfuscate hot-update DLLs. HybridCLR + Obfuz handles that separate workflow.

## Requirements

- supported `com.code-philosophy.obfuz` package
- saved `ProjectSettings/Obfuz.asset`
- `buildPipelineSettings.enable = true` when the marker is selected
- compiled `Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine`

The Build module does not install Obfuz, edit vendor settings, compile the Encryption VM, choose rules, or manage keys.

## Authoring

1. Open the `player` invocation.
2. Create or select `PlayerBuildExtensionSelection`.
3. Add the **Obfuz** marker.
4. Assign the selection to the `player` invocation.
5. Save BuildData, the selection, the marker, and `ProjectSettings/Obfuz.asset`.

```mermaid
flowchart LR
    A["Player invocation"] --> B["PlayerBuildExtensionSelection"]
    B --> C["Obfuz marker"]
    C --> D["Validate package, setting, VM"]
    D --> E["BuildPlayer"]
```

The marker contains no tunable fields. Obfuz rules and options remain in vendor settings.

## Lifecycle

The Obfuz extension revalidates its contract immediately before the Player build. Extension sessions begin in selection order and are disposed in reverse order.

The environment guard enforces:

| Obfuz BuildPipeline enabled | Obfuz marker selected | Result |
| --- | --- | --- |
| No | No | Allowed |
| Yes | Yes | Allowed after validation |
| Yes | No | Blocked |
| No | Yes | Blocked |

Build never toggles the persisted Obfuz setting.

## CI

1. Restore the exact Unity Editor and Obfuz package.
2. Restore Obfuz settings and generated VM sources.
3. Run provisioning and require a clean Unity compilation.
4. Verify the persisted BuildPipeline setting.
5. Use the version-controlled Player extension selection.
6. Run the canonical batch-mode build.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Obfuz not offered | Install a compatible package and wait for compilation |
| Marker selected, pipeline disabled | Enable and save the Obfuz BuildPipeline setting |
| Pipeline enabled, marker absent | Add the Obfuz marker or disable the setting |
| Encryption VM unavailable | Run vendor provisioning and compile the generated source |
| Build succeeds but runtime fails | Inspect vendor reports, stripping/AOT behavior, and target runtime logs |
