# 集成兼容

[English](COMPATIBILITY.md) | 简体中文

可选集成在修改项目状态前解析兼容 Decision。Build Callback 进入受保护代码前必须检查 `BlocksBuild` 与 `AllowsStateMutation`。

## 策略

| 策略 | 状态写入 | 构建 |
| --- | --- | --- |
| `Active` | 允许 | 使用受保护 Contract 继续 |
| `Inert` | 禁止 | 不挂载 Guard，继续 |
| `Passive` | 禁止 | 不挂载 Guard，继续 |
| `Blocked` | 禁止 | 修改前失败 |

未匹配环境解析为 `Passive`。`Active` 规则要求 Agent 资格目录中存在匹配
Contract、Unity Stream 和 Package Release。Batch Build 缺少资格时为 `Blocked`；
交互式 Editor 使用 `Passive`，构建会继续，但不挂载 Guard。

Build Profile 选择执行策略：

| 策略 | Batch 缺少资格 | 交互式缺少资格 |
| --- | --- | --- |
| `RequireQualifiedInBatch` | `Blocked` | `Passive` |
| `AllowPassive` | `Passive` | `Passive` |
| `RequireQualifiedAlways` | `Blocked` | `Blocked` |

`RequireQualifiedInBatch` 是默认值。`AllowPassive` 允许未挂载 Guard 的集成执行。`RequireQualifiedAlways` 在交互式 Editor 中同样要求资格。

## Build Callback

编辑器 Build Callback 在集成修改状态前执行：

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

`BuildPipelineRunner` 在状态修改前解析已注册 Probe，并缓存本次构建的 Decision。Player Build Callback 复用该缓存。

## Probe

Probe 实现 `IIntegrationContractProbe`，通过 `[IntegrationContractProbeRegistration]` 注册，并返回按顺序匹配的规则。首个匹配规则生效。版本范围是数值型半开区间，Prerelease 和 Build Suffix 会被忽略。

Package 可能缺失时，添加 `AppliesWhenPackageMissing = true` 的规则，使缺失场景解析为 `Inert`。Probe ID 重复、构造失败或 Probe 抛异常都会产生 `Blocked`。Probe 实现必须位于 `Build.Pipeline.Editor` Assembly。

实现位置：[IntegrationCompatibilityRegistry](Editor/BuildPipeline/Core/Compatibility/IntegrationCompatibilityRegistry.cs) 与[兼容 Contract](Editor/BuildPipeline/Core/Compatibility/IntegrationCompatibilityContracts.cs)。

## Evidence

```text
.buildpipeline/compatibility/<runId>.json
.buildpipeline/compatibility/active.json
<agent-config>/qualification.json                          # 通过 BUILD_PIPELINE_QUALIFICATION_PATH
<project>/.buildpipeline/compatibility/qualification.json  # 本地回退
```

Qualification Catalog 描述 Build Agent 的能力，不应提交到仓库。CI 应把 `BUILD_PIPELINE_QUALIFICATION_PATH` 设置为 Checkout 之外的绝对路径。变量未设置时使用被忽略的工作区回退路径；配置的路径无效时直接失败。

```json
{
    "documentType": "integration-compatibility-qualification",
    "schemaVersion": 1,
    "entries": [
        {
            "contractId": "<contract id>",
            "unityStream": "2022.3",
            "packageRelease": "<package version>",
            "evidenceSha256": "<归档证据的 sha256>"
        }
    ]
}
```

构建结果 Manifest 记录所选 Build Profile 策略和每个集成 Decision。Evidence 与 Journal 使用无 BOM 的 UTF-8，文档内路径使用 `/`，并拒绝 Symbolic Link 与 Junction。Guarded Journal 恢复时必须提供原始 Contract ID。

## 资格验证

`Active` 规则只有在支持的 Unity Stream 和 Package Release 上完成 Player Build 后才有效：

1. 在 `Assets/Resources` 下添加 Canary 文件及 `.meta`。
2. 执行 Clean Player Build，并通过 Batch Mode Entry Point 执行相同构建。
3. 验证 Canary、`.meta` GUID 和输出树，并测试无 Test Assembly、中断恢复和 Content-only 构建。
4. 归档 Decision Document、Terminal Manifest、Unity Log 和 Package Lock。
5. 在 Build Agent 的 Qualification Catalog 中提供匹配 Entry。

没有 Catalog Entry 时，匹配的 `Active` 规则在 Batch Mode 下为 `Blocked`，在交互式 Editor 下为 `Passive`。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| 兼容检查失败 | 读取 `decision.Reason`，修正 Probe Registration |
| `Active` 规则的 Batch Build 为 `Blocked` | 提供匹配的 Agent Catalog Entry |
| 无 Catalog 时交互式构建为 `Passive` | 提供 Catalog Entry 后启用 Guard |
| `Inert` 集成修改了资产 | 把状态写入移到 `AllowsStateMutation` 之后 |
| Recovery 拒绝 Journal | 恢复所需 Package 或 Contract 后再执行 Recovery |
