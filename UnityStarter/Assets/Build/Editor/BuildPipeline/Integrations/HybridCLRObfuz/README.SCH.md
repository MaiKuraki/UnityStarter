# HybridCLR + Obfuz 热更新 Provider

[English](README.md)

该 Provider 组合 HybridCLR 程序集生成与 Obfuz4HybridCLR 热更新 DLL 处理，实现通用 `hot-update` Step，并复用 HybridCLR 的输出所有权、Recovery 和 Publication Contract。

依赖：

- `com.code-philosophy.hybridclr` `9.1.0`
- `com.code-philosophy.obfuz` `4.0.0`
- `com.code-philosophy.obfuz4hybridclr` `4.0.0`
- 已保存的 `ProjectSettings/Obfuz.asset`
- 已编译的 `Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine`

## 配置

创建 `CycloneGames/Build/Hot Update/HybridCLR + Obfuz`。

该资产继承 `HybridCLRBuildConfiguration`，使用相同的 Assembly Output Groups、AOT Directory、Toolchain Provisioning 和 Output Safety 规则。

## 执行

```mermaid
flowchart LR
    A["HybridCLR Generation"] --> B["Obfuz4HybridCLR Processing"]
    B --> C["验证 DLL 与 Manifest"]
    C --> D["Stage Output Transaction"]
    D --> E["统一发布决策"]
```

Provider 依次：

1. 验证 HybridCLR、Obfuz 和 Obfuz4HybridCLR Editor API。
2. 验证 Generated Encryption VM。
3. 生成 HybridCLR Output。
4. 执行 Obfuz4HybridCLR Post-processing。
5. 验证每个 Group 和共享 AOT Metadata。
6. 注册 Deferred Publication。

## Incrementality

只支持 `Clean`。当前 Obfuz4HybridCLR API 使用隐式 Stripped-AOT Directory，不能接收管线验证过的 Release Baseline Path，因此 Incremental 请求会在 Preflight 失败。

## Player 程序集混淆

该 Provider 不启用 Player 程序集混淆。Player 混淆需要在 Player Extension Selection 中单独添加 `ObfuzPlayerBuildExtensionConfiguration`。

| Hot Update Provider | Player Obfuz Extension | 结果 |
| --- | --- | --- |
| HybridCLR + Obfuz | 未选择 | 混淆热更新 DLL；Player 程序集不变 |
| HybridCLR + Obfuz | 已选择 | 混淆热更新 DLL 和 Player 程序集 |

## Recipe 约束

- 每次 Run 只选择一个 HybridCLR Family Invocation。
- 多个部署身份使用 Assembly Output Groups。
- `player` Configuration 只用于 Player Extension Selection。
- 同一 Run 不能组合另一个 HybridCLR Provider。
- HybridCLR 参与 Player Build 时，不要启用单次构建 Cheat。

## CI

1. 恢复三个锁定的 Package。
2. 恢复 Obfuz Settings 和 Generated Encryption VM Source。
3. 在 Unity 编译前执行 Provisioning。
4. 使用 Clean Hot Update Invocation 调用规范 Batch Mode Build。
5. 归档 Runtime DLL、AOT Metadata、Terminal Evidence 和 Vendor Report。

## 恢复

中断后使用 **Workspace Health** 和显式 Recovery。不要删除 Journal、Ownership Marker、Generated Encryption VM、Vendor Settings 或 Staged Package Output。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| Provider 不可用 | 确认三个必需 Editor Type 均存在 |
| Encryption VM 缺失 | 执行 Obfuz Provisioning 并等待编译 |
| Incremental 被拒绝 | 使用 Clean |
| Player 未混淆 | 添加 Obfuz Player Extension Marker |
| Output Ownership 不匹配 | 恢复所属 Transaction 或选择新的 Output Root |
