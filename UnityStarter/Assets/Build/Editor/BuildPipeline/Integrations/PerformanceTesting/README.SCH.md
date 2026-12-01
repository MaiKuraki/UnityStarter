# Performance Testing 构建资产 Guard

本集成保护 Unity Performance Testing 在 Player Build 前后写入 `Assets/Resources` 的临时文件。兼容决策选出受保护契约；其他契约不挂载 Guard。决策 API 见[集成兼容](../../../../COMPATIBILITY.SCH.md)。

## 目录

- [1. 决策](#1-决策)
- [2. 组件](#2-组件)
- [3. 受保护状态](#3-受保护状态)
- [4. 构建生命周期](#4-构建生命周期)
- [5. Tooling API](#5-tooling-api)
- [6. 持久化与恢复](#6-持久化与恢复)
- [7. CI](#7-ci)
- [8. 故障排查](#8-故障排查)
- [9. 验证边界](#9-验证边界)
- [10. 源码索引](#10-源码索引)

## 1. 决策

没有 Authoring 开关。`PerformanceTestingCompatibility.ResolveAndRecord` 解析决策并写出 `.buildpipeline/compatibility/active.json`。

| 策略 | 状态写入 | Player Build | 条件 |
| --- | --- | --- | --- |
| `Active` | 是 | 继续 | 已验证的 `pt-editorprefs-resources` 契约 |
| `Inert` | 无 | 继续 | 包缺失，或 vendor 自己管理清理 |
| `Passive` | 无 | 继续，附诊断 | 该环境没有已验证规则 |
| `Blocked` | 无 | 改动前失败 | Probe 解析失败 |

矩阵位于 `PerformanceTestingIntegrationContract.Rules`。规则是对包发布号与 Unity Stream 的数值半开区间。`Active` 规则要求 `Qualified` 状态，且项目自有的资格目录中存在匹配记录，否则降级为 `Passive`。未匹配环境不阻塞 Player Build。

## 2. 组件

| 组件 | 职责 |
| --- | --- |
| `PerformanceTestingIntegrationContract` | 探测已安装包，持有资格矩阵 |
| `PerformanceTestingCompatibility` | 解析决策并归档兼容证据 |
| `PerformanceTestingBuildAssetEarlyProcessor` | 在 vendor Preprocess Callback 前启动保护 |
| `PerformanceTestingBuildAssetLateProcessor` | 接管 Generated Asset，并在 vendor Cleanup 后恢复原始状态 |
| `PerformanceTestingBuildAssetTransaction` | Journal、Snapshot、Verify、Restore，以及 Readiness/Recovery API |
| `PerformanceTestingBuildAssetRecoveryParticipant` | 向 Workspace Recovery 注册 Transaction Directory |
| `PerformanceTestingBuildAssetReadiness` | 面向 Diagnostics 与 Tooling 的只读状态 |

Processor 实现 Unity 全局 Build Callback，因此每次 Player Build 都会求值决策，包括从可组合 BuildData Pipeline 之外发起的构建。只有 `Active` 会挂载 Transaction。Guard 不创建或运行测试、不配置元数据、不选择 Scene、不采集测量值、不发布 Benchmark Result，也不修改包。

## 3. 受保护状态

Transaction 保护以下路径：

```text
Assets/Resources/PerformanceTestRunInfo.json
Assets/Resources/PerformanceTestRunInfo.json.meta
Assets/Resources/PerformanceTestRunSettings.json
Assets/Resources/PerformanceTestRunSettings.json.meta
Assets/Resources.meta
```

它记录构建前 `Assets/Resources/` 是否存在，以及 `PT_ResourcesCleanup` Editor Preference 是否存在及其 Boolean Value。Journal 记录 `contractId` 与 `compatibilityFingerprint`；Recovery 要求 `pt-editorprefs-resources`。

文件通过有界读取与 Identity Evidence 快照。每个受保护文件上限 1 MiB，原始 Snapshot 总量上限 4 MiB。遇到 Reparse Point、不安全 Root、无效 Journal Inventory、已变化 File Identity 或未知 Directory Entry 时，Transaction 会停止，而不是覆盖或删除。

当 `Assets/Resources/` 原本不存在时，Transaction 用自有 Meta GUID 创建它；只有恢复证明它仍是自有的空目录时才删除。User-created Entry 会阻止 Cleanup。

`PT_ResourcesCleanup` 属于 vendor。Guard 只在 `Active` 下快照、临时修改并恢复该键。它不是模块配置，也不是 Build Intent 来源。

## 4. 构建生命周期

```mermaid
sequenceDiagram
    participant E as Early Guard (int.MinValue)
    participant P as Performance Testing (order 0)
    participant L as Late Guard (int.MaxValue)
    participant U as Unity Player Build

    E->>E: 解析决策；仅 Active 时快照原始状态
    E->>E: 设置 PT_ResourcesCleanup=false 并确保 Resources
    P->>P: 创建临时 Run-info/Settings Asset
    L->>L: 验证并接管 Generated File Identity
    L->>U: 继续 BuildPlayer
    U-->>P: 进入 Postprocess Callback
    P->>P: 执行 Package Cleanup
    L->>L: 恢复原始文件、Preference 与 Owned Directory State
    L->>L: 验证恢复并移除 Journal Evidence
```

Early Processor 使用 `callbackOrder = int.MinValue`。它重置 In-memory Ownership Flag、解析决策、归档 Evidence；除非策略为 `Active`，否则不写项目状态。`Active` 时拒绝 Pending Evidence、写入 Durable Journal 与 Snapshot、把 `PT_ResourcesCleanup` 设为 `false`、确保 Resources Directory、刷新 Asset Database，并把当前 Build 标记为 Owned。

Late Preprocess Callback 使用 `int.MaxValue`。在 vendor Callback 之后，它要求两个 Generated JSON 都存在，捕获其 Identity，并把 Journal 推进到 `Adopted`。

Late Postprocess Callback 恢复 Pre-build File、File Metadata、Resources-directory State 与 Vendor Preference；刷新 Asset；验证 Restored State；最后删除 Transaction-owned Evidence。出现意外 Image 或无法证明恢复安全时，Build 失败并保留 Durable Evidence。

## 5. Tooling API

| API | 含义 |
| --- | --- |
| `IntegrationCompatibilityRegistry.Resolve("pt-build-assets")` | 已安装工具链对应的策略 |
| `IntegrationCompatibilityEvidenceStore.Read(projectRoot)` | 带校验和的已归档决策 |
| `PerformanceTestingBuildAssetTransaction.InspectReadiness(projectRoot)` | State Directory 不存在时的 Zero-write Inspection |
| `PerformanceTestingBuildAssetReadinessStatus.Clean` | 没有待处理 Recovery Evidence |
| `PerformanceTestingBuildAssetReadinessStatus.RecoveryRequired` | Evidence 有效，可执行显式 Recovery |
| `PerformanceTestingBuildAssetReadinessStatus.Blocked` | 无法证明 Evidence 或文件可安全恢复 |
| `PerformanceTestingBuildAssetTransaction.Recover(projectRoot)` | Registered Participant 使用的显式 Recovery Entry |

## 6. 持久化与恢复

| 数据 | 位置 | 生命周期 |
| --- | --- | --- |
| Protected File | 第 3 节列出的路径 | 按记录 Metadata 逐字节恢复 |
| Vendor Cleanup Preference | `PT_ResourcesCleanup` | 临时设为 `false`；恢复原始存在性与 Value |
| Durable Journal Root | `.buildpipeline/transactions/performance-testing/` | Journal、Lock、Owner 与 Snapshot；验证完成后删除 |
| 兼容证据 | `.buildpipeline/compatibility/active.json` | 每次 Player Build 的诊断决策；由 CI 归档 |
| Transaction Snapshot | Journal Root 下的自有 Child | 临时 Recovery Input |
| Committed Artifact | 无 | Guard 不发布 Content 或 Player Output |

正常构建不会隐式恢复之前的 Evidence。Pending Evidence 会让下一个 `Begin` 失败，并要求显式 Workspace Operation。

Editor Crash、Agent Termination 或机器中断后：

1. 停止正常 Build Retry。
2. 打开 **Build > Pipeline > Workspace Health** 并刷新 Snapshot。
3. 检查 Participant 与 Evidence Path。
4. 只有 Snapshot 报告 `RecoveryRequired` 且 `CanRecover` 时才运行 Recovery。
5. 再次运行 Workspace Health，重新构建前要求 `Clean`。

CI 通过 `Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine` 加 `-pipelineRecoverOnly` 执行相同操作。不要手动删除 Journal 或 Protected File。`Blocked` 表示 File Image、Preference、Journal 或 Directory Inventory 无法安全协调，应保留 Workspace。

## 7. CI

1. 恢复 Unity Project 与锁定的包集。
2. 确认 `.buildpipeline/compatibility/active.json` 报告预期的 Contract ID 与策略。
3. 在 Player Job 前运行 Workspace Health 或 Recovery-only Job。
4. 使用版本控制的 `-pipelineProfile` 与必需 `-buildTarget` 调用规范 Build Entry Point。
5. 将 Protection、Adoption、Restoration 与 Terminal Evidence Failure 视为 Player Job 失败。
6. 确认 Journal Root 下没有非 Lock Transaction Evidence。
7. 归档 Build Log、Terminal Result Evidence 与兼容证据文档，不归档临时 Transaction Directory。

CI 不得自行创建 `PerformanceTestRunInfo.json` 或 `PerformanceTestRunSettings.json`，不得预设 `PT_ResourcesCleanup` 替代 Transaction，也不得在构建后删除 `Assets/Resources`。这些约束针对 `Active`；`Inert` 与 `Passive` 不触碰这些文件。

## 8. 故障排查

| 现象 | 处理方式 |
| --- | --- |
| 决策为 `Passive` | 添加矩阵规则并完成[集成兼容](../../../../COMPATIBILITY.SCH.md)中的资格验证；构建继续 |
| 决策为 `Inert` | vendor 自己管理清理时的预期结果，不挂载 Guard |
| 构建被兼容检查阻止 | 读取证据文档中的决策原因，修正 Probe 注册 |
| Early Protection 无法启动 | 检查 Pending Evidence、Reparse Point、File Size Limit 与 Resources/meta 一致性 |
| Generated Output 缺失 | 验证已安装包的 Callback 行为并停止；不要伪造 JSON File |
| Generated Image 不安全 | 检查 Callback 之间是否有并发 Tool 修改受保护文件 |
| Restoration 失败并保留 Evidence | 使用 Workspace Health；不要先 Retry 正常 Build |
| Readiness 为 `Blocked` | 对比 Journal、Snapshot、Protected File、Preference 与未知 Directory Entry |
| `Assets/Resources.meta` 存在但目录不存在 | 构建前修复 Orphaned Project Asset State |
| Transaction-created Resources 中出现 User File | 手动移动或审查；Guard 不删除该目录 |
| Recovery 拒绝 Journal | Journal 的 `contractId` 不一致或产生于该字段引入之前；替换模块前先恢复未完成证据 |

## 9. 验证边界

EditMode Test 覆盖资格矩阵、数值区间、四种策略、决策指纹、证据校验和、`Inert` 下拒绝运行 Transaction、精确 Round-trip Restoration、原本不存在的 Resources Ownership、Vendor Preference Restoration、Explicit Recovery、Pending-evidence Behavior、Unknown Concurrent File Image、Unknown Directory Entry、Callback Ordering、Participant Registration 与 Zero-write Clean Inspection。

Transaction 测试使用临时文件系统 Fixture 与 Fake Preference Store，不证明真实 Player Build 上的 Vendor Callback Sequence、测试执行、Result Collection、Target-platform Behavior、Domain Reload Behavior 或真实进程 Crash 后的 Recovery。每个受支持的 Unity Stream 与包发布号都需要执行[集成兼容](../../../../COMPATIBILITY.SCH.md)中的资格验证，包括确认 `Assets/Resources` 下 canary 文件的内容与 `.meta` GUID 在构建后未改变。

## 10. 源码索引

- [PerformanceTestingIntegrationContract.cs](PerformanceTestingIntegrationContract.cs)
- [PerformanceTestingBuildAssetTransaction.cs](PerformanceTestingBuildAssetTransaction.cs)
- [IntegrationCompatibilityRegistry.cs](../../Core/Compatibility/IntegrationCompatibilityRegistry.cs)
- [IntegrationCompatibilityEvidenceStore.cs](../../Core/Compatibility/IntegrationCompatibilityEvidenceStore.cs)
- [PerformanceTestingBuildAssetTransactionTests.cs](../../../../Tests/Editor/PerformanceTestingBuildAssetTransactionTests.cs)
- [IntegrationCompatibilityTests.cs](../../../../Tests/Editor/IntegrationCompatibilityTests.cs)
- [集成兼容](../../../../COMPATIBILITY.SCH.md)
- [Build 构建底座](../../../../README.SCH.md)
