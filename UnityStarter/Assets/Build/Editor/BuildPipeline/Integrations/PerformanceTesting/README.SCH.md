# Performance Testing 构建集成

[English](README.md) | 简体中文

该集成由 `com.unity.test-framework.performance` 的 Package 版本决定是否挂载
构建资产 Guard。未安装该 Package 的项目不挂载 Guard，也不要求 Qualification
Catalog。

## 兼容规则

`PerformanceTestingIntegrationContract` 当前定义以下版本范围：

| Package 版本 | Decision | Guard |
| --- | --- | --- |
| `3.5.0 <= version < 3.6.0` | `Active` | `PerformanceTestingBuildAssetTransaction` 管理临时 Resources 资产和 `PT_ResourcesCleanup` |
| `3.6.0 <= version < 4.0.0` | `Inert` | 不挂载 Guard |
| `6.0.0 <= version < 7.0.0` | `Inert` | 内置 Package，不挂载 Guard |
| `version < 3.5.0` | `Passive` | 不挂载 Guard |

`Active` 规则在 `RequireQualifiedInBatch` 策略下需要 Agent Qualification。
其他策略和缺少 Catalog 时的行为由
[Integration Compatibility](../../../../COMPATIBILITY.SCH.md)定义。

## Guard 管理的路径

`Active` 规则使用以下目标：

```text
Assets/Resources/PerformanceTestRunInfo.json
Assets/Resources/PerformanceTestRunInfo.json.meta
Assets/Resources/PerformanceTestRunSettings.json
Assets/Resources/PerformanceTestRunSettings.json.meta
Assets/Resources.meta
```

构建事务 Snapshot、写入和恢复这些路径。Journal 位于
`.buildpipeline/transactions/performance-testing`。中断后使用
**Build > Pipeline > Workspace Health** 或 Token-bound Recovery。
