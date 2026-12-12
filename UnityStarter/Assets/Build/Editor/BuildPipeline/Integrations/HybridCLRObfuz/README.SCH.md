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
`ObfuzBuildPolicy`。仅构建 HotUpdate 的构建定义不需要 Player 构建节点。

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

## Assembly 所有权

Hot Update Assembly 名称由 `HybridCLRBuildConfiguration` 中启用的 asmdef
决定。集成层冻结这份计划，在每次 Obfuz Operation 期间把缺少的名称临时加入
`ObfuzSettings.AssemblySettings.assembliesToObfuscate`，操作结束后以及构建
结束后恢复原始列表。

在 Build Configuration 资产中配置 Assembly Group，不要向共享 Build 源码
加入项目 Assembly 名称。位于
`nonObfuscatedButReferencingObfuscatedAssemblies` 的名称只用于 Passthrough，
不能代替计划中的混淆集合。

## Clean

```mermaid
flowchart LR
    A["HybridCLR Generation"] --> B["Obfuz DLL Processing"]
    B --> C["MethodBridge 与 AOT References"]
    C --> D["验证 Output"]
    D --> E["暂存发布"]
```

## Baseline

Baseline Strategy 执行一轮编译与 Obfuz 处理：

1. 编译 Hot Update DLL。
2. 混淆 DLL。
3. 生成 `MethodBridge.inc` 与 `AOTGenericReferences.cs`。
4. 将 `MethodBridge.inc` 与 Player Baseline 比较。
5. 将 `AOTGenericReferences.cs` 中的 AOT Assembly、Generic Type 与 Generic
   Method 需求与 Player Baseline 比较。

Release Baseline 在 Provider Evidence 中保存结构化的 AOT Reference
Inventory。只有 Hot Update 的需求是 Full Player 需求的子集时才兼容。若新增
Assembly、Type 或 Method，则构建以 `Full Player rebuild required` 失败。

兼容性检查由独立规则组合。当前 Provider 组合 MethodBridge 规则与 AOT
Reference 规则；每条规则自行声明 Evidence Kind、Baseline 捕获与增量校验。

当 Hot Update Inventory 是 Player Inventory 的文本子集时，
`AOTGenericReferences.cs` 原始文件可以不同。兼容性判断使用规范化 Inventory，
不使用原始文件哈希作为发布条件。

Inventory Reader 支持 HybridCLR `9.1.0` 的 `AOTGenericReferences` Writer
格式。遇到未知格式时在发布前失败。

## 兼容性日志

成功校验输出：

- Baseline AOT Inventory 的数量与 checksum；
- MethodBridge 的 Baseline/Actual 长度与 SHA-256；
- AOT Reference 的 Baseline/Current 数量、原始文件是否一致，以及两份
  Inventory checksum。

Incremental 失败时输出已完成的 Operation 列表，并确认未调用
`BuildPipeline.BuildPlayer`。日志包含文件长度、SHA-256 与计数，不包含密钥内容。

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
- 仅构建 HotUpdate 的构建定义可以没有 Player 构建节点。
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
| MethodBridge 变化 | 重建 Full Player 并发布其 Baseline |
| AOT Reference Inventory 新增条目 | 重建 Full Player 并发布其 Baseline |
| `AOTGenericReferences` Writer 格式不支持 | 使用与锁定 HybridCLR 版本匹配的 Provider 实现 |
| Policy 缺失 | 分配 `ObfuzBuildPolicy` |
| HotUpdate 与 Player Policy 不同 | 引用同一 Policy Asset |
| Player Assembly 未混淆 | 添加 Obfuz Player Extension |
| Output Ownership 不匹配 | 恢复 `HybridCLROutputTransaction` 或使用新的输出根 |
