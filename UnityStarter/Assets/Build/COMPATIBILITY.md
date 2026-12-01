# Integration compatibility

[简体中文](COMPATIBILITY.SCH.md)

Optional integrations in `Assets/Build` resolve one execution decision before they write project state. This covers consuming a decision, registering a new integration, and the evidence and qualification rules.

## Contents

- [1. Consume a decision](#1-consume-a-decision)
- [2. Policies](#2-policies)
- [3. Rules and probes](#3-rules-and-probes)
- [4. Evidence](#4-evidence)
- [5. Qualification](#5-qualification)
- [6. Troubleshooting](#6-troubleshooting)

## 1. Consume a decision

A build callback resolves once and branches. Guarded code runs only under `Active`.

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

    // Start your guarded transaction here.
}
```

`BuildPipelineRunner` resolves every registered probe before build-state mutation and caches the result for that build. Global Player build callbacks reuse the cache, so a build started outside the composable pipeline gets the same policy.

## 2. Policies

| Policy | State writes | Build | Condition |
| --- | --- | --- | --- |
| `Active` | Allowed | Continues | Contract the integration guards, with qualification evidence |
| `Inert` | None | Continues | Package absent, or the vendor owns the guarded state |
| `Passive` | None | Continues with a diagnostic | No qualified rule |
| `Blocked` | None | Fails before mutation | Probe resolution failed |

Unmatched environments resolve to `Passive`. An `Active` rule is downgraded to `Passive` unless the project-owned qualification catalog has an entry for that contract, Unity stream and package release. Adding a version range does not enable a guard.

## 3. Rules and probes

A probe implements `IIntegrationContractProbe`, carries `[IntegrationContractProbeRegistration]`, and returns its rules in order. The first matching rule wins. Probe ids use lowercase ASCII letters, digits, `.`, `_` or `-`.

```csharp
[IntegrationContractProbeRegistration("example-guard", "com.example.package")]
public sealed class ExampleGuardContract : IIntegrationContractProbe
{
    private static readonly IntegrationCompatibilityRule[] QualificationRules =
    {
        new IntegrationCompatibilityRule(
            "guarded-band", "example-editorprefs",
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

    public IntegrationCapabilityEvidence Probe(BuildEnvironmentSnapshot environment)
    {
        bool registered = environment.TryGetPackage(
            PackageName, out InstalledPackageSnapshot package);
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

`Probe` reads observable facts only: `TryGetPackage`, `HasEditorType` and snapshot fields. It does not instantiate vendor types or write state. Probe types live in the `Build.Pipeline.Editor` assembly, so evidence setters stay internal and declared rules stay immutable at runtime. When the package can be absent, add a rule with `AppliesWhenPackageMissing = true` so the absent case resolves to `Inert` instead of falling through to `Passive`.

Bounds are numeric and half-open; empty means unbounded. Prerelease and build suffixes are ignored, and a missing patch component is zero. Use a contract id for the capability rather than a release number, so rules can change without changing the contract.

Every build callback of the integration must branch on `AllowsStateMutation` and `BlocksBuild`. Duplicate probe ids, construction failures and probe exceptions produce a `Blocked` decision.

## 4. Evidence

```text
.buildpipeline/compatibility/<runId>.json          archived decisions
.buildpipeline/compatibility/active.json           latest decisions
.buildpipeline/compatibility/qualification.json   project-owned qualification evidence
```

`Write(projectRoot, decisions, runId)` serializes once and publishes the same bytes to both files. `Read(projectRoot, runId)` returns the archived document; `Read(projectRoot)` returns the latest. Each document has a `documentType`, one entry per probe, an aggregate fingerprint and a checksum over the canonical payload. `Read` and `Validate` reject malformed headers, checksum mismatches, unknown policies, and entries claiming state writes without `Active`.

Put `aggregateFingerprint` into release provenance so a toolchain change invalidates incremental baselines. Guarded transaction journals record `contractId` and `compatibilityFingerprint`; recovery requires the contract id that created the journal. Clear pending recovery evidence before replacing the module.

Evidence and journal files use UTF-8 without BOM. Disk paths use `Path.Combine`; paths inside documents use `/`. Path comparison is case-insensitive on Windows and case-sensitive elsewhere. Symlinks and junctions are rejected before a guarded write, and files are created with the process umask. Journal phases are separate writes because each phase is a crash-recovery barrier.

## 5. Qualification

A rule counts as `Qualified` only after a real Player build on that Unity stream with that package release. EditMode tests and source inspection do not qualify vendor behaviour.

For each combination you support:

1. Put a user canary file and its `.meta` under `Assets/Resources` in a clean workspace.
2. Run a Clean Player build with the integration selected, then one through the batch-mode entry point.
3. Assert the canary content and `.meta` GUID are unchanged, and that no unexpected files remain. For `Active` rules, add a build without test assemblies, a hard-interruption recovery, and a content-only build.
4. Archive the decision document, terminal manifest, Unity log and package lock evidence, then add one catalog entry per qualified combination.

`.buildpipeline/compatibility/qualification.json`:

```json
{
  "documentType": "integration-compatibility-qualification",
  "schemaVersion": 1,
  "entries": [
    {
      "contractId": "example-editorprefs",
      "unityStream": "6000.0",
      "packageRelease": "1.0.0",
      "evidenceSha256": "<64 hex characters>"
    }
  ]
}
```

`evidenceSha256` is the SHA-256 of the archived decision document. Without a catalog entry every `Active` rule resolves to `Passive`. The module ships no project-specific version list.

## 6. Troubleshooting

| Symptom | Action |
| --- | --- |
| Build fails with `Integration compatibility check failed` | Read `decision.Reason` in the evidence document and fix the probe registration |
| Decision is `Passive` | Add a matching rule, complete section 5, and commit the catalog |
| Decision is `Inert` but assets change | Move every state write behind `AllowsStateMutation` |
| Evidence fails validation | Keep the file as a diagnostic artifact and rerun the build; do not edit it |
| Recovery rejects a journal | The `contractId` does not match; recover pending evidence before replacing the module |
