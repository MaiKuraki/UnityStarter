# Performance Testing Build Guard

[简体中文](README.SCH.md)

Unity Performance Testing writes temporary assets below `Assets/Resources` around Player builds. This integration protects those files, their `.meta` files, `Assets/Resources.meta`, and the `PT_ResourcesCleanup` Editor preference.

The guard uses the shared [integration compatibility](../../../../COMPATIBILITY.md) contract. `Active` mounts the transaction; `Inert` and `Passive` mount no guard; `Blocked` fails before mutation. Batch builds without agent qualification are `Blocked`; interactive Editor builds without qualification use `Passive`, allowing local packaging to continue without manually restoring machine state.

## Components

| Type | Responsibility |
| --- | --- |
| `PerformanceTestingCompatibility` | Resolves and records the build decision |
| `PerformanceTestingBuildAssetTransaction` | Journals, snapshots, stages, restores, and recovers guarded state |
| `PerformanceTestingRecoveryParticipant` | Exposes pending state to Workspace Recovery |
| `PerformanceTestingBuildProcessor` | Runs the early Player build callback |

## Lifecycle

```mermaid
flowchart LR
    A["Early build callback"] --> B["Resolve compatibility"]
    B --> C{"Active?"}
    C -->|"No"| D["Continue without writes"]
    C -->|"Yes"| E["Write journal and snapshot state"]
    E --> F["Guard Resources during Player build"]
    F --> G["Restore state"]
    G --> H["Confirm terminal publication"]
```

The processor uses `callbackOrder = int.MinValue`. `Active` requires:

- no pending transaction evidence
- a writable project state root
- a readable `PT_ResourcesCleanup` preference
- `Assets/Resources` or a recoverable absent state

## Protected state

- `Assets/Resources/`
- `Assets/Resources.meta`
- generated JSON files and their `.meta` files
- `PT_ResourcesCleanup`

Unknown files and changed identities are retained for recovery rather than overwritten.

## Recovery

Transaction state:

```text
.buildpipeline/transactions/performance-testing/
```

Compatibility evidence:

```text
.buildpipeline/compatibility/active.json
```

After interruption, use **Workspace Health** or `-pipelineRecoverOnly`. Do not delete the transaction directory manually.

## CI

1. Restore the locked Unity and Performance Testing packages.
2. Confirm the compatibility evidence reports the expected contract and policy.
3. Run the canonical batch-mode build.
4. Archive Unity log, terminal result evidence, and compatibility evidence.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Decision is `Passive` | Add a qualified rule or expect no guard |
| Pending evidence blocks build | Recover the pending transaction |
| Resources files remain | Inspect Workspace Health and run recovery |
| Preference changed unexpectedly | Recover before another Player build |
| Vendor callbacks fail | Inspect the vendor log; compatibility does not replace vendor validation |
