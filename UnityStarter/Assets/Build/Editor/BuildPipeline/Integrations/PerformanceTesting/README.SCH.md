# Performance Testing 构建集成

[English](README.md) | 简体中文

项目在 `Packages/manifest.json` 中将 `com.unity.test-framework.performance` 固定为 3.6.0。不要降低此版本。

## 3.6.0 版本要求

3.5.x 的 Test Player Build 会在 `Assets/Resources` 下写入临时 JSON，并把清理
状态保存到 `PT_ResourcesCleanup` Editor Preference。若该 Preference 在构建
中断后残留，下一次 Cleanup 会递归删除 `Assets/Resources` 及其中的用户文件。
Batch Build 在 `PerformanceTestingBuildAssetTransaction` 运行前必须提供 Agent
Qualification。

3.6.0 在未包含 Test Assembly 的构建中跳过 JSON，把 Cleanup 状态移到 `SessionState` 并删除旧 Preference，只删除当前 Session 创建且为空的 `Assets/Resources` 目录，同时把 `.meta` 缓存到 `Library/PerformanceTesting/MetaCache`。兼容 Decision 为 `Inert`，不需要 Qualification Catalog。

## 保留文件

Test Player Build 使用以下路径：

```text
Assets/Resources/PerformanceTestRunInfo.json
Assets/Resources/PerformanceTestRunInfo.json.meta
Assets/Resources/PerformanceTestRunSettings.json
Assets/Resources/PerformanceTestRunSettings.json.meta
```

不要让项目资产使用这些文件名。Package 不访问 `Assets/UnityStarter/Resources`。
