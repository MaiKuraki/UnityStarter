# Performance Testing build integration

English | [简体中文](README.SCH.md)

The project pins `com.unity.test-framework.performance` to 3.6.0 in `Packages/manifest.json`. Do not lower this version.

## 3.6.0 requirement

In 3.5.x, test Player builds write temporary JSON files below `Assets/Resources`
and store cleanup state in the `PT_ResourcesCleanup` Editor preference. If that
preference survives an aborted build, the next cleanup can recursively delete
`Assets/Resources` and its user files. Batch builds therefore require agent
qualification before `PerformanceTestingBuildAssetTransaction` runs.

3.6.0 skips the JSON files for builds without test assemblies, moves cleanup state to `SessionState`, removes the legacy preference, deletes only an empty session-created `Assets/Resources` directory, and caches `.meta` files in `Library/PerformanceTesting/MetaCache`. The compatibility decision is `Inert`, so no qualification catalog is needed.

## Reserved files

Test Player builds use these paths:

```text
Assets/Resources/PerformanceTestRunInfo.json
Assets/Resources/PerformanceTestRunInfo.json.meta
Assets/Resources/PerformanceTestRunSettings.json
Assets/Resources/PerformanceTestRunSettings.json.meta
```

Do not use these filenames for project assets. The package does not access `Assets/UnityStarter/Resources`.
