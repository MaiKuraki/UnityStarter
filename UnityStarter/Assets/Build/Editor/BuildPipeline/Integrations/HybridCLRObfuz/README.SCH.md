# HybridCLR + Obfuz 热更新 Provider

[English](README.md) | 简体中文

该 Provider 组合 HybridCLR 程序集生成与 Obfuz4HybridCLR 热更新 DLL 处理，实现通用 `hot-update` Step，并复用 HybridCLR 的输出所有权、Recovery 和 Publication Contract。

依赖：

- `com.code-philosophy.hybridclr` `9.1.0`
- `com.code-philosophy.obfuz` `4.0.0`
- `com.code-philosophy.obfuz4hybridclr` `4.0.0`
- 一份 `ObfuzBuildPolicy`
- 已保存的 `ProjectSettings/Obfuz.asset`
- 已编译的 `Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine`

## 配置

创建 `CycloneGames/Build/Hot Update/HybridCLR + Obfuz`。

该资产继承 `HybridCLRBuildConfiguration`，使用相同的 Assembly Output Groups、AOT Directory、Toolchain Provisioning 和 Output Safety 规则。

在 **Obfuz Build Policy** 中分配 `ObfuzBuildPolicy`。仅 HotUpdate 的构建定义
不需要 Player 构建节点。

## 执行

```mermaid
flowchart LR
    A["Strategy Factory"] --> B["Clean 或 Baseline 实现"]
    B --> C["Obfuz4HybridCLR Processing"]
    C --> D["验证 DLL、Manifest 与兼容指纹"]
    D --> E["暂存待发布的输出"]
    E --> F["统一发布决策"]
```

Provider 依次：

1. 验证 HybridCLR、Obfuz 和 Obfuz4HybridCLR Editor API。
2. 验证 Generated Encryption VM。
3. 选择 Run 内实例化的 Clean 或 Baseline Strategy。
4. 生成 HybridCLR Output 并执行 Obfuz4HybridCLR Post-processing。
5. 验证每个 Group 和共享 AOT Metadata。
6. 注册暂存发布项。

## Incrementality

Provider 支持两个实现 Strategy：

| Strategy | 输入 | Player Build |
| --- | --- | --- |
| `Clean` | 当前 HybridCLR Generation 与 Obfuz Settings | 现有 Clean 路径可能执行内部 Player Build |
| `Baseline` | 已验证 Release Baseline 与 HotUpdate-only Compilation | 不调用 `BuildPipeline.BuildPlayer` |

Baseline-backed Incremental Build 需要一次成功的合格 Release Player Build 先生成 Baseline。编译前，Provider 校验 Policy、Package、Active Assembly、Encryption VM、Static Key、Dynamic Key ID、Dynamic Key 的 Target/Backend/Assembly 兼容性和 Obfuscation Configuration Evidence。

Local Update Preview 可使用相同的 Baseline Strategy。它只消费已验证
Baseline，不发布或覆盖 Baseline，并使用 Shared Build 的持久化开发 Seed。

当前 Obfuz4HybridCLR API 读取 HybridCLR 的隐式 Stripped-AOT Directory。Baseline Strategy 使用 Provider-local Scope：

1. 通过 `HybridCLRGenerationTransaction` 快照现有隐式 Directory。
2. 仅在 Scope 生命周期内替换为 Manifest 已验证的 Baseline AOT Assembly。
3. 在成功、异常、取消和已记录 Recovery 路径恢复原 Directory。
4. 不把 Baseline 永久复制到隐式 Directory，也不写 `ProjectSettings`。

生成后，`MethodBridge.inc` 与 `AOTGenericReferences.cs` 必须匹配 Player Baseline 指纹。不一致时以 `Full Player rebuild required` 失败。

若已安装 HybridCLR 或 Obfuz4HybridCLR 的布局没有提供所需 Incremental Seam，Provider 记录不兼容原因并回退 Clean Generation。已安装 Package 必须仍支持 Clean。

## Player 程序集混淆

该 Provider 从 `HybridCLRObfuzBuildConfiguration` 上分配的 Policy 获取 Obfuz
范围。只有 Player 构建节点同时选择
`ObfuzPlayerBuildExtensionConfiguration` 时，构建才会生成 Player 程序集混淆。

| Hot Update Provider | Player Obfuz Extension | 结果 |
| --- | --- | --- |
| HybridCLR + Obfuz | 未选择 | 混淆热更新 DLL；允许 HotUpdate-only Build |
| HybridCLR + Obfuz | 已选择且引用同一 Policy | 混淆热更新 DLL 和 Player 程序集 |

两个来源都选择 `ObfuzBuildPolicy` 时，必须引用同一份 Policy 资产。

## 构建定义约束

- 每次 Run 只选择一个 HybridCLR Family 构建节点。
- 多个部署身份使用 Assembly Output Groups。
- 仅 HotUpdate 的构建定义可以没有 `player` 构建节点。
- 存在 `player` 构建节点时，其 Configuration 只用于 Player Extension Selection。
- 同一 Run 不能组合另一个 HybridCLR Provider。
- HybridCLR 参与 Player Build 时，不要启用单次构建 Cheat。

## CI

1. 恢复三个锁定的 Package。
2. 恢复 Obfuz Settings 和 Generated Encryption VM Source。
3. 在 Unity 编译前执行 Provisioning。
4. 通过合格 Player Build 发布 Clean Release Baseline。
5. 使用 HotUpdate 构建节点调用规范 Batch Mode Build。
6. 归档 Runtime DLL、AOT Metadata、Terminal Evidence 和 Vendor Report。

## 恢复

中断后使用 **Workspace Health** 和显式 Recovery。不要删除 Journal、Ownership Marker、Generated Encryption VM、Vendor Settings 或 Staged Package Output。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| Provider 不可用 | 确认三个必需 Editor Type 均存在 |
| Encryption VM 缺失 | 执行 Obfuz Provisioning 并等待编译 |
| Incremental Baseline 缺失 | 先执行合格的 Clean Release Player Build |
| Incremental 指纹变化 | 执行 Full Player Rebuild 并发布新 Baseline |
| Obfuz Policy 缺失 | 在该 Provider 上分配 `ObfuzBuildPolicy` |
| Player 与 HotUpdate Policy 不同 | 两个配置引用同一份 Policy 资产 |
| Player Build 中 Player 未混淆 | 添加 Obfuz Player Extension Marker |
| Output Ownership 不匹配 | 恢复 `HybridCLROutputTransaction` 或选择新的 Output Root |
