# Integration Compatibility

[简体中文](COMPATIBILITY.SCH.md)

Optional integrations resolve a compatibility decision before they mutate project state. A build callback must check `BlocksBuild` and `AllowsStateMutation` before entering guarded code.

## Policies

| Policy | State writes | Build |
| --- | --- | --- |
| `Active` | Allowed | Continues with the guarded contract |
| `Inert` | None | Continues without the guard |
| `Passive` | None | Continues without the guard |
| `Blocked` | None | Fails before mutation |

Unmatched environments resolve to `Passive`. An `Active` rule requires a matching contract, Unity stream, and package release in the agent qualification catalog. Batch-mode builds without qualification resolve to `Blocked`. Interactive Editor builds without qualification use `Passive`, so local packaging does not depend on manually restoring agent state.

The Build Profile selects the enforcement policy:

| Policy | Batch without qualification | Interactive without qualification |
| --- | --- | --- |
| `RequireQualifiedInBatch` | `Blocked` | `Passive` |
| `AllowPassive` | `Passive` | `Passive` |
| `RequireQualifiedAlways` | `Blocked` | `Blocked` |

`RequireQualifiedInBatch` is the default. `AllowPassive` is intended for projects that accept unguarded integration execution. `RequireQualifiedAlways` is intended for teams that require the guard even during interactive builds.

## Build callback

```csharp
public void OnPreprocessBuild(BuildReport report)
{
    IntegrationCompatibilityDecision decision =
        IntegrationCompatibilityRegistry.Resolve("pt-build-assets");

    if (decision.BlocksBuild)
    {
        throw new BuildFailedException(decision.Reason);
    }

    if (!decision.AllowsStateMutation)
    {
        return;
    }

    // Begin the guarded transaction.
}
```

`BuildPipelineRunner` resolves registered probes before mutation and caches the result for the current build. Player build callbacks reuse that cache.

## Probes

A probe implements `IIntegrationContractProbe`, uses `[IntegrationContractProbeRegistration]`, and returns ordered rules. The first matching rule wins.

```csharp
[IntegrationContractProbeRegistration("example-guard", "com.example.package")]
public sealed class ExampleGuardContract : IIntegrationContractProbe
{
    private static readonly IntegrationCompatibilityRule[] QualificationRules =
    {
        new IntegrationCompatibilityRule(
            "guarded-band",
            "example-editorprefs",
            IntegrationCompatibilityPolicy.Active,
            IntegrationQualificationStatus.Qualified,
            "The package writes temporary Resources assets.")
        {
            PackageVersionFrom = "1.0.0",
            PackageVersionBefore = "2.0.0"
        }
    };

    public string ProbeId => "example-guard";
    public string PackageName => "com.example.package";
    public IReadOnlyList<IntegrationCompatibilityRule> Rules => QualificationRules;

    public IntegrationCapabilityEvidence Probe(
        BuildEnvironmentSnapshot environment)
    {
        bool registered = environment.TryGetPackage(
            PackageName,
            out InstalledPackageSnapshot package);
        return new IntegrationCapabilityEvidence
        {
            PackageName = PackageName,
            PackageRegistered = registered,
            PackageVersion = registered ? package.Version : string.Empty,
            PackageSource = registered ? package.Source : string.Empty,
            UnityVersion = environment.UnityVersion,
            UnityStream = environment.UnityStream,
            ActiveBuildTarget = environment.ActiveBuildTarget
        };
    }
}
```

Version ranges are numeric half-open intervals. Prerelease and build suffixes are ignored; missing patch components are zero. When a package may be absent, add a rule with `AppliesWhenPackageMissing = true` so the absent case resolves to `Inert`.

Probe implementations belong to the `Build.Pipeline.Editor` assembly because evidence setters are internal.

Duplicate probe IDs, construction failures, and probe exceptions produce `Blocked`.

## Evidence

```text
.buildpipeline/compatibility/<runId>.json
.buildpipeline/compatibility/active.json
<agent-config>/qualification.json                          # via BUILD_PIPELINE_QUALIFICATION_PATH
<project>/.buildpipeline/compatibility/qualification.json  # local fallback
```

`Write(projectRoot, decisions, runId)` serializes one document and publishes identical bytes to the archived and active paths. Documents contain a `documentType`, one entry per probe, an aggregate fingerprint, and a canonical checksum.

The qualification catalog describes capabilities of the build agent. It is not project source and should not be committed. CI agents should set `BUILD_PIPELINE_QUALIFICATION_PATH` to an absolute path outside the checkout. When the variable is unset, the ignored workspace fallback is used for local development. A configured but invalid path fails closed without falling back.

Example TeamCity build configuration:

```text
BUILD_PIPELINE_QUALIFICATION_PATH=E:\Software\TeamCity\BuildAgent\conf\build-pipeline\qualification.json
```

Catalog shape:

```json
{
    "documentType": "integration-compatibility-qualification",
    "schemaVersion": 1,
    "entries": [
        {
            "contractId": "<contract id>",
            "unityStream": "2022.3",
            "packageRelease": "<package version>",
            "evidenceSha256": "<sha256 of archived qualification evidence>"
        }
    ]
}
```

The `.buildpipeline` fallback is already ignored by Source Qualification.

The BuildData Inspector shows every registered integration as `ACTIVE`, `PASSIVE / GUARD OFF`, `INERT`, or `BLOCKED`. Terminal result manifests record the selected policy and each integration decision under `integrations`.

Evidence and journals use UTF-8 without BOM. Paths inside documents use `/`. Symbolic links and junctions are rejected before guarded writes.

Guarded journals record `contractId` and `compatibilityFingerprint`. Recovery requires the contract ID that created the journal.

## Qualification

An `Active` rule is valid only after a real Player build on the supported Unity stream and package release.

1. Add a canary file and `.meta` below `Assets/Resources`.
2. Run a Clean Player build with the integration selected.
3. Run the same build through the batch-mode entry point.
4. Verify the canary content, `.meta` GUID, and output tree.
5. For `Active`, test a build without test assemblies, interruption recovery, and a content-only build.
6. Archive the decision document, terminal manifest, Unity log, and package lock.
7. Provision the matching entry through the build agent's qualification catalog.

Without a catalog entry, matching `Active` rules resolve to `Blocked` in batch mode and `Passive` in the interactive Editor.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Compatibility check failed | Read `decision.Reason` and fix the probe registration |
| Batch build is `Blocked` for an `Active` rule | Provision the matching agent catalog entry |
| Interactive build uses `Passive` without a catalog | Local packaging continues without the guard; provision a catalog entry to enable it |
| Decision is `Inert` but assets change | Move state writes behind `AllowsStateMutation` |
| Evidence validation fails | Keep the file and reproduce with the same inputs |
| Recovery rejects a journal | Restore the required package or contract before recovery |
