# Integration compatibility

[简体中文](COMPATIBILITY.SCH.md)

Optional integrations resolve a compatibility decision before they change project state. Every build callback must check `BlocksBuild` and `AllowsStateMutation` before entering guarded code.

## Policies

| Policy | State writes | Build |
| --- | --- | --- |
| `Active` | Allowed | Continues with the guarded contract |
| `Inert` | None | Continues without the guard |
| `Passive` | None | Continues without the guard |
| `Blocked` | None | Fails before mutation |

Unmatched environments resolve to `Passive`. An `Active` rule requires a matching contract, Unity stream, and package release in the agent qualification catalog. Batch builds without qualification are `Blocked`; interactive Editor builds use `Passive`, so local packaging does not depend on restoring agent state.

The Build Profile selects the enforcement policy:

| Policy | Batch without qualification | Interactive without qualification |
| --- | --- | --- |
| `RequireQualifiedInBatch` | `Blocked` | `Passive` |
| `AllowPassive` | `Passive` | `Passive` |
| `RequireQualifiedAlways` | `Blocked` | `Blocked` |

`RequireQualifiedInBatch` is the default. `AllowPassive` permits unguarded integration execution. `RequireQualifiedAlways` also requires qualification in the interactive Editor.

## Build callback

Editor build callback before the integration modifies state:

```csharp
IntegrationCompatibilityDecision decision =
    IntegrationCompatibilityRegistry.Resolve("probe-id");

if (decision.BlocksBuild)
{
    throw new BuildFailedException(decision.Reason);
}

if (!decision.AllowsStateMutation)
{
    return;
}
```

`BuildPipelineRunner` resolves registered probes before mutation and caches the result for the current build. Player build callbacks reuse that cache.

## Probes

A probe implements `IIntegrationContractProbe`, uses `[IntegrationContractProbeRegistration]`, and returns ordered rules. The first matching rule wins. Version ranges are numeric half-open intervals; prerelease and build suffixes are ignored.

When a package may be absent, add a rule with `AppliesWhenPackageMissing = true` so the absent case resolves to `Inert`. Duplicate probe IDs, construction failures, and probe exceptions produce `Blocked`. Probe implementations belong to the `Build.Pipeline.Editor` assembly.

Implementation: [IntegrationCompatibilityRegistry](Editor/BuildPipeline/Core/Compatibility/IntegrationCompatibilityRegistry.cs) and [compatibility contracts](Editor/BuildPipeline/Core/Compatibility/IntegrationCompatibilityContracts.cs).

## Evidence

```text
.buildpipeline/compatibility/<runId>.json
.buildpipeline/compatibility/active.json
<agent-config>/qualification.json                          # via BUILD_PIPELINE_QUALIFICATION_PATH
<project>/.buildpipeline/compatibility/qualification.json  # local fallback
```

The qualification catalog describes the build agent. Do not commit it. CI should set `BUILD_PIPELINE_QUALIFICATION_PATH` to an absolute path outside the checkout. If the variable is unset, Unity uses the ignored workspace fallback. An invalid configured path fails closed.

```json
{
    "documentType": "integration-compatibility-qualification",
    "schemaVersion": 1,
    "entries": [
        {
            "contractId": "<contract id>",
            "unityStream": "2022.3",
            "packageRelease": "<package version>",
            "evidenceSha256": "<sha256 of archived evidence>"
        }
    ]
}
```

Terminal result manifests record the selected Build Profile policy and each integration decision. Evidence and journals use UTF-8 without BOM, use `/` in document paths, and reject symbolic links and junctions. Guarded journals require the original contract ID for recovery.

## Qualification

An `Active` rule is valid only after a Player build on the supported Unity stream and package release:

1. Add a canary file and `.meta` below `Assets/Resources`.
2. Run a Clean Player build and the same build through the batch-mode entry point.
3. Verify the canary, `.meta` GUID, and output tree. Test no-test-assembly, interruption recovery, and content-only builds.
4. Archive the decision document, terminal manifest, Unity log, and package lock.
5. Provision the matching entry in the build agent's qualification catalog.

Without a catalog entry, matching `Active` rules are `Blocked` in batch mode and `Passive` in the interactive Editor.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Compatibility check failed | Read `decision.Reason` and fix the probe registration |
| Batch build is `Blocked` for an `Active` rule | Provision the matching agent catalog entry |
| Interactive build uses `Passive` without a catalog | Provision a catalog entry to enable the guard |
| `Inert` integration changes assets | Move state writes behind `AllowsStateMutation` |
| Recovery rejects a journal | Restore the required package or contract before recovery |
