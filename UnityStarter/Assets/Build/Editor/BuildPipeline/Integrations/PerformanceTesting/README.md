# Performance Testing build-asset guard

This integration protects the temporary `Assets/Resources` files that Unity Performance Testing writes around a Player build. A compatibility decision selects the guarded contract; other contracts mount no guard. The decision API is documented in [Integration compatibility](../../../../COMPATIBILITY.md).

## Contents

- [1. Decision](#1-decision)
- [2. Components](#2-components)
- [3. Guarded state](#3-guarded-state)
- [4. Build lifecycle](#4-build-lifecycle)
- [5. Tooling API](#5-tooling-api)
- [6. Persistence and recovery](#6-persistence-and-recovery)
- [7. CI](#7-ci)
- [8. Troubleshooting](#8-troubleshooting)
- [9. Validation boundary](#9-validation-boundary)
- [10. Source index](#10-source-index)

## 1. Decision

There is no authoring switch. `PerformanceTestingCompatibility.ResolveAndRecord` resolves a decision and writes `.buildpipeline/compatibility/active.json`.

| Policy | State writes | Player build | Condition |
| --- | --- | --- | --- |
| `Active` | Yes | Continues | Qualified `pt-editorprefs-resources` contract |
| `Inert` | None | Continues | Package absent, or the vendor owns cleanup |
| `Passive` | None | Continues with a diagnostic | No qualified rule for this environment |
| `Blocked` | None | Fails before mutation | Probe resolution failed |

The matrix lives in `PerformanceTestingIntegrationContract.Rules`. Rules are half-open numeric ranges over the package release and Unity stream. An `Active` rule requires `Qualified` status and a matching entry in the project-owned qualification catalog; otherwise it is downgraded to `Passive`. Unmatched environments do not block Player builds.

## 2. Components

| Component | Responsibility |
| --- | --- |
| `PerformanceTestingIntegrationContract` | Probes the installed package and owns the qualification matrix |
| `PerformanceTestingCompatibility` | Resolves decisions and archives compatibility evidence |
| `PerformanceTestingBuildAssetEarlyProcessor` | Starts protection before the vendor preprocess callback |
| `PerformanceTestingBuildAssetLateProcessor` | Adopts generated assets and restores originals after vendor cleanup |
| `PerformanceTestingBuildAssetTransaction` | Journals, snapshots, verifies, restores, and exposes readiness/recovery APIs |
| `PerformanceTestingBuildAssetRecoveryParticipant` | Registers the transaction directory with Workspace Recovery |
| `PerformanceTestingBuildAssetReadiness` | Read-only status for diagnostics and tooling |

The processors implement Unity's global build callbacks, so a decision is evaluated on every Player build, including builds started outside the composable BuildData pipeline. Only `Active` mounts the transaction. The guard does not create or run tests, configure metadata, select scenes, collect measurements, publish benchmark results, or change the package.

## 3. Guarded state

The transaction protects these paths:

```text
Assets/Resources/PerformanceTestRunInfo.json
Assets/Resources/PerformanceTestRunInfo.json.meta
Assets/Resources/PerformanceTestRunSettings.json
Assets/Resources/PerformanceTestRunSettings.json.meta
Assets/Resources.meta
```

It records whether `Assets/Resources/` existed before the build and whether the `PT_ResourcesCleanup` Editor preference existed, including its Boolean value. The journal records `contractId` and `compatibilityFingerprint`; recovery requires `pt-editorprefs-resources`.

Files are snapshotted with bounded reads and identity evidence. Each protected file is limited to 1 MiB and the aggregate original snapshot to 4 MiB. Reparse points, unsafe roots, invalid journal inventories, changed file identities, and unknown directory entries stop the transaction instead of being overwritten or deleted.

When `Assets/Resources/` did not exist, the transaction creates it with an owned meta GUID and removes it only after restoration proves it is still the owned, empty directory. User-created entries stop cleanup.

`PT_ResourcesCleanup` belongs to the vendor. The guard snapshots, temporarily changes, and restores that key only under `Active`. It is not module configuration or a source of build intent.

## 4. Build lifecycle

```mermaid
sequenceDiagram
    participant E as Early guard (int.MinValue)
    participant P as Performance Testing (order 0)
    participant L as Late guard (int.MaxValue)
    participant U as Unity Player build

    E->>E: Resolve decision; Active only: snapshot original state
    E->>E: Set PT_ResourcesCleanup=false and ensure Resources
    P->>P: Create temporary run-info/settings assets
    L->>L: Verify and adopt generated file identities
    L->>U: Continue BuildPlayer
    U-->>P: Enter postprocess callbacks
    P->>P: Run package cleanup
    L->>L: Restore originals, preference, and owned directory state
    L->>L: Verify restoration and remove journal evidence
```

The early processor uses `callbackOrder = int.MinValue`. It resets the in-memory ownership flag, resolves the decision, archives evidence, and returns without writing project state unless the policy is `Active`. For `Active` it refuses pending evidence, writes a durable journal and snapshots, sets `PT_ResourcesCleanup` to `false`, ensures the Resources directory, refreshes the Asset Database, and marks the build as owned.

The late preprocess callback uses `int.MaxValue`. After the vendor callback it requires both generated JSON files, captures their identities, and advances the journal to `Adopted`.

The late postprocess callback restores the pre-build files, file metadata, Resources-directory state, and vendor preference; refreshes assets; verifies the restored state; and removes transaction-owned evidence. An unexpected image or an unsafe restoration fails the build and retains durable evidence.

## 5. Tooling API

| API | Meaning |
| --- | --- |
| `IntegrationCompatibilityRegistry.Resolve("pt-build-assets")` | Resolved policy for the installed toolchain |
| `IntegrationCompatibilityEvidenceStore.Read(projectRoot)` | Archived decisions with checksum validation |
| `PerformanceTestingBuildAssetTransaction.InspectReadiness(projectRoot)` | Zero-write inspection when no state directory exists |
| `PerformanceTestingBuildAssetReadinessStatus.Clean` | No recovery evidence pending |
| `PerformanceTestingBuildAssetReadinessStatus.RecoveryRequired` | Evidence is valid and explicit recovery can run |
| `PerformanceTestingBuildAssetReadinessStatus.Blocked` | Evidence or files cannot be proven safe to recover |
| `PerformanceTestingBuildAssetTransaction.Recover(projectRoot)` | Explicit recovery entry used by the registered participant |

## 6. Persistence and recovery

| Data | Location | Lifecycle |
| --- | --- | --- |
| Protected files | Paths in section 3 | Restored byte-for-byte with recorded metadata |
| Vendor cleanup preference | `PT_ResourcesCleanup` | Temporarily `false`; original presence and value restored |
| Durable journal root | `.buildpipeline/transactions/performance-testing/` | Journal, lock, owner, and snapshots; removed after verified completion |
| Compatibility evidence | `.buildpipeline/compatibility/active.json` | Diagnostic decisions for each Player build; archived by CI |
| Transaction snapshots | Owned child of the journal root | Temporary recovery inputs |
| Committed artifact | None | The guard publishes no content or Player output |

A normal build never recovers prior evidence implicitly. Pending evidence makes the next `Begin` fail and requires an explicit workspace operation.

After an Editor crash, agent termination, or machine interruption:

1. Stop normal build retries.
2. Open **Build > Pipeline > Workspace Health** and refresh the snapshot.
3. Inspect the participant and evidence path.
4. Run Recovery only when the snapshot reports `RecoveryRequired` and `CanRecover`.
5. Re-run Workspace Health and require `Clean` before building again.

CI performs the same operation through `Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine` with `-pipelineRecoverOnly`. Do not delete the journal or protected files manually. `Blocked` means the file image, preference, journal, or directory inventory cannot be reconciled safely; preserve the workspace.

## 7. CI

1. Restore the Unity project and the locked package set.
2. Confirm `.buildpipeline/compatibility/active.json` reports the expected contract id and policy.
3. Run Workspace Health or a recovery-only job before a Player job.
4. Invoke the canonical Build entry point with a version-controlled `-pipelineProfile` and required `-buildTarget`.
5. Treat protection, adoption, restoration, and terminal evidence failures as failed Player jobs.
6. Confirm no non-lock transaction evidence remains below the journal root.
7. Archive build logs, terminal result evidence, and the compatibility document, not the transient transaction directory.

CI must not create `PerformanceTestRunInfo.json` or `PerformanceTestRunSettings.json`, pre-set `PT_ResourcesCleanup` as a substitute for the transaction, or delete `Assets/Resources` after the build. These rules apply to `Active`; `Inert` and `Passive` do not touch those files.

## 8. Troubleshooting

| Symptom | Action |
| --- | --- |
| Decision is `Passive` | Add a matrix rule and complete the qualification steps in [Integration compatibility](../../../../COMPATIBILITY.md); the build continues |
| Decision is `Inert` | Expected when the vendor owns cleanup; no guard is mounted |
| Build blocked by a compatibility check | Read the decision reason in the evidence document and fix the probe registration |
| Early protection could not start | Inspect pending evidence, reparse points, file size limits, and Resources/meta consistency |
| Generated output is missing | Verify the installed package's callback behavior and stop; do not fabricate the JSON files |
| Generated image is unsafe | Check for concurrent tools changing the protected files between callbacks |
| Restoration fails and evidence is retained | Use Workspace Health; do not retry a normal build first |
| Readiness is `Blocked` | Compare the journal, snapshots, protected files, preference, and unknown directory entries |
| `Assets/Resources.meta` exists without the directory | Repair the orphaned project asset state before building |
| User files appear in a transaction-created Resources directory | Move or review them manually; the guard does not delete the directory |
| Recovery rejects the journal | The journal has a different `contractId` or predates that field; recover pending evidence before replacing the module |

## 9. Validation boundary

EditMode tests cover the qualification matrix, numeric ranges, four policies, decision fingerprints, evidence checksums, refusal to run the transaction under `Inert`, exact round-trip restoration, originally absent Resources ownership, vendor preference restoration, explicit recovery, pending-evidence behavior, unknown concurrent file images, unknown directory entries, callback ordering, participant registration, and zero-write clean inspection.

Transaction tests use temporary file-system fixtures and a fake preference store. They do not prove the vendor callback sequence on a real Player build, test execution, result collection, target-platform behavior, domain reload behavior, or recovery after a real process crash. Each supported Unity stream and package release needs the qualification steps in [Integration compatibility](../../../../COMPATIBILITY.md), including a `Assets/Resources` canary file whose content and `.meta` GUID survive the build unchanged.

## 10. Source index

- [PerformanceTestingIntegrationContract.cs](PerformanceTestingIntegrationContract.cs)
- [PerformanceTestingBuildAssetTransaction.cs](PerformanceTestingBuildAssetTransaction.cs)
- [IntegrationCompatibilityRegistry.cs](../../Core/Compatibility/IntegrationCompatibilityRegistry.cs)
- [IntegrationCompatibilityEvidenceStore.cs](../../Core/Compatibility/IntegrationCompatibilityEvidenceStore.cs)
- [PerformanceTestingBuildAssetTransactionTests.cs](../../../../Tests/Editor/PerformanceTestingBuildAssetTransactionTests.cs)
- [IntegrationCompatibilityTests.cs](../../../../Tests/Editor/IntegrationCompatibilityTests.cs)
- [Integration compatibility](../../../../COMPATIBILITY.md)
- [Build Foundation](../../../../README.md)
