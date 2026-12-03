# Performance Testing 构建 Guard

[English](README.md)

Unity Performance Testing 会在 Player Build 前后写入 `Assets/Resources` 下的临时资产。该集成保护这些文件、其 `.meta`、`Assets/Resources.meta` 以及 `PT_ResourcesCleanup` Editor Preference。

Guard 使用共享的[集成兼容](../../../../COMPATIBILITY.SCH.md) Contract。`Active` 挂载 Transaction；`Inert` 与 `Passive` 不挂载 Guard；`Blocked` 在修改前失败。Batch Build 缺少 Agent 资格记录时解析为 `Blocked`；交互式 Editor 缺少资格记录时使用 `Passive`，本地打包不依赖手工恢复机器状态。

## 组件

| 类型 | 职责 |
| --- | --- |
| `PerformanceTestingCompatibility` | 解析并记录 Build Decision |
| `PerformanceTestingBuildAssetTransaction` | Journal、Snapshot、Stage、Restore 和 Recover |
| `PerformanceTestingRecoveryParticipant` | 向 Workspace Recovery 暴露 Pending State |
| `PerformanceTestingBuildProcessor` | 执行 Early Player Build Callback |

## 生命周期

```mermaid
flowchart LR
    A["Early Build Callback"] --> B["解析 Compatibility"]
    B --> C{"Active?"}
    C -->|"否"| D["不写状态，继续构建"]
    C -->|"是"| E["写 Journal 与 State Snapshot"]
    E --> F["Player Build 期间保护 Resources"]
    F --> G["恢复 State"]
    G --> H["确认终态发布"]
```

Processor 使用 `callbackOrder = int.MinValue`。`Active` 要求：

- 没有 Pending Transaction Evidence
- Project State Root 可写
- `PT_ResourcesCleanup` Preference 可读取
- `Assets/Resources` 存在，或不存在状态可恢复

## 受保护状态

- `Assets/Resources/`
- `Assets/Resources.meta`
- 生成的 JSON 文件及其 `.meta`
- `PT_ResourcesCleanup`

未知文件和已变化身份会保留给 Recovery，不会被覆盖。

## 恢复

Transaction State：

```text
.buildpipeline/transactions/performance-testing/
```

Compatibility Evidence：

```text
.buildpipeline/compatibility/active.json
```

中断后使用 **Workspace Health** 或 `-pipelineRecoverOnly`。不要手工删除 Transaction Directory。

## CI

1. 恢复锁定的 Unity 与 Performance Testing Package。
2. 确认 Compatibility Evidence 包含预期 Contract 和 Policy。
3. 调用规范 Batch Mode Build。
4. 归档 Unity Log、Terminal Result Evidence 和 Compatibility Evidence。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| Decision 为 `Passive` | 添加合格规则，或不使用 Guard |
| Pending Evidence 阻止构建 | 恢复 Pending Transaction |
| Resources 文件残留 | 打开 Workspace Health 并执行 Recovery |
| Preference 被意外修改 | 下一次 Player Build 前先恢复 |
| Vendor Callback 失败 | 检查 Vendor Log；Compatibility 不替代 Vendor 验证 |
