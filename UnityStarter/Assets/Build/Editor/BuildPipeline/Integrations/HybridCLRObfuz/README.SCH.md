# HybridCLR + Obfuz 热更新 Provider

[English](README.md) | 简体中文

该 Provider 组合 HybridCLR Assembly Generation 与 Obfuz4HybridCLR Hot Update
DLL Processing，实现 `IHybridCLRHotUpdateProcessor`。

## 依赖

- `com.code-philosophy.hybridclr` `9.1.0`
- `com.code-philosophy.obfuz` `4.0.0`
- `com.code-philosophy.obfuz4hybridclr` `4.0.0`
- 一份 `ObfuzBuildPolicy`
- 已保存的 `ProjectSettings/Obfuz.asset`
- 已编译的 `Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine`

## 配置

创建 `CycloneGames/Build/Hot Update/HybridCLR + Obfuz`。

该资产继承 `HybridCLRBuildConfiguration`。在 **Obfuz Build Policy** 中分配
`ObfuzBuildPolicy`。仅 HotUpdate 的 Recipe 不需要 Player 构建节点。

## 集成边界

HybridCLR 负责：

- Assembly Group 校验
- Generation Transaction
- Baseline AOT Directory 的绑定与恢复
- Output 暂存
- Baseline 发布协调

Obfuz 负责：

- Obfuz 与 Obfuz4HybridCLR API 校验
- `HybridCLRGenerationPlan` 中的 Obfuz Generation Path
- DLL 混淆
- MethodBridge 与 AOTGenericReferences 生成
- Obfuz Compatibility Fingerprint 校验
- Obfuz Editor 配置控件

## Clean

```mermaid
flowchart LR
    A["HybridCLR Generation"] --> B["Obfuz DLL Processing"]
    B --> C["MethodBridge 与 AOT References"]
    C --> D["验证 Output"]
    D --> E["暂存发布"]
```

## Baseline

Baseline Strategy 执行两轮编译与处理：

1. 编译 Hot Update DLL。
2. 混淆 DLL。
3. 生成 `MethodBridge.inc` 与 `AOTGenericReferences.cs`。
4. 同步导入生成的 Source。
5. 再执行一轮编译与 Obfuz Processing。
6. 将 `MethodBridge.inc` 与 `AOTGenericReferences.cs` 和 Player Baseline
   比较。

执行第二轮的原因是第一轮生成的 `AOTGenericReferences.cs` 会参与最终引用闭包。

已验证 AOT Directory 在两轮处理期间保持绑定，Processor 退出后恢复。

## Player Assembly 混淆

只有 Player 构建节点选择 `ObfuzPlayerBuildExtensionConfiguration` 时，才生成
Player Assembly 混淆。

| Hot Update Provider | Player Obfuz Extension | 结果 |
| --- | --- | --- |
| HybridCLR + Obfuz | 未选择 | 混淆 Hot Update DLL |
| HybridCLR + Obfuz | 选择且 Policy 相同 | 混淆 Hot Update DLL 与 Player Assembly |

两个 Policy 来源必须引用同一资产。

## 限制

- 每次 Run 支持一个 HybridCLR Family 构建节点。
- 仅 HotUpdate 的 Recipe 可以没有 Player 构建节点。
- 单次构建 Cheat 不能与 HybridCLR Player Build 组合。
- Incremental Generation 需要匹配的 Qualified Release Baseline。

## CI

1. 恢复三个锁定 Package。
2. 恢复 Obfuz Settings 与 Generated Encryption VM Source。
3. 编译前执行 Provisioning。
4. 通过 Qualified Player Build 发布 Clean Release Baseline。
5. 执行 Batch Mode HotUpdate Build。
6. 归档 DLL、AOT Metadata、Result Evidence 与所需 Vendor Report。

## Recovery

使用 **Workspace Health** 与显式 Recovery。不要删除 Journal、Ownership Marker、
Generated Encryption VM Code、Vendor Settings 或 Staged Output。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| Provider 不可用 | 检查三个必需 Package |
| Encryption VM 缺失 | 执行 Obfuz Provisioning |
| Baseline 缺失 | 执行 Qualified Clean Release Player Build |
| Fingerprint 变化 | 重建 Full Player 并发布其 Baseline |
| Policy 缺失 | 分配 `ObfuzBuildPolicy` |
| HotUpdate 与 Player Policy 不同 | 引用同一 Policy Asset |
| Player Assembly 未混淆 | 添加 Obfuz Player Extension |
| Output Ownership 不匹配 | 恢复 `HybridCLROutputTransaction` 或使用新的输出根 |
