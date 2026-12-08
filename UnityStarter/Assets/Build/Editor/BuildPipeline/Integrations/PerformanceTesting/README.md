# Performance Testing build integration

English | [简体中文](README.SCH.md)

This integration mounts a build-asset guard according to the installed
`com.unity.test-framework.performance` version. Projects without that package
mount no guard and require no qualification catalog.

## Compatibility rules

`PerformanceTestingIntegrationContract` defines these version ranges:

| Package version | Decision | Guard |
| --- | --- | --- |
| `3.5.0 <= version < 3.6.0` | `Active` | `PerformanceTestingBuildAssetTransaction` owns temporary Resources assets and `PT_ResourcesCleanup` |
| `3.6.0 <= version < 4.0.0` | `Inert` | No guard |
| `6.0.0 <= version < 7.0.0` | `Inert` | Core package; no guard |
| `version < 3.5.0` | `Passive` | No guard |

The `Active` rule requires agent qualification when the profile uses
`RequireQualifiedInBatch`. See
[Integration Compatibility](../../../../COMPATIBILITY.md) for the other policies and the
behavior when a catalog entry is absent.

## Paths managed by the guard

The `Active` rule uses these targets:

```text
Assets/Resources/PerformanceTestRunInfo.json
Assets/Resources/PerformanceTestRunInfo.json.meta
Assets/Resources/PerformanceTestRunSettings.json
Assets/Resources/PerformanceTestRunSettings.json.meta
Assets/Resources.meta
```

The transaction snapshots, writes, and restores these paths. Its journal is
stored below `.buildpipeline/transactions/performance-testing`. After an
interruption, use **Build > Pipeline > Workspace Health** or token-bound
recovery.
