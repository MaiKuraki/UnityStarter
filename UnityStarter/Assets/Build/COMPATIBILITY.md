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

Unmatched environments resolve to `Passive`. An `Active` rule becomes `Passive` unless the project qualification catalog contains a matching contract, Unity stream, and package release.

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
.buildpipeline/compatibility/qualification.json
```

`Write(projectRoot, decisions, runId)` serializes one document and publishes identical bytes to the archived and active paths. Documents contain a `documentType`, one entry per probe, an aggregate fingerprint, and a canonical checksum.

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
7. Add the matching entry to `qualification.json`.

Without a catalog entry, every `Active` rule resolves to `Passive`.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Compatibility check failed | Read `decision.Reason` and fix the probe registration |
| Decision is `Passive` | Add a matching rule and complete qualification |
| Decision is `Inert` but assets change | Move state writes behind `AllowsStateMutation` |
| Evidence validation fails | Keep the file and reproduce with the same inputs |
| Recovery rejects a journal | Restore the required package or contract before recovery |
