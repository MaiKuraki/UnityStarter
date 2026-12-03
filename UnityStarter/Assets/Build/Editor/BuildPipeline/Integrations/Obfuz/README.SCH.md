# Obfuz Player 构建集成

[English](README.md)

Obfuz Player Integration 是 Player Build Extension。Marker 选择持久化的 Obfuz BuildPipeline 集成；Adapter 在 Unity 进入 `BuildPipeline.BuildPlayer` 前验证 Package、`buildPipelineSettings.enable` 与 Generated Encryption VM。

该集成不混淆 Hot Update DLL。HybridCLR + Obfuz 负责独立的 Hot Update Workflow。

## 依赖

- 受支持的 `com.code-philosophy.obfuz` Package
- 已保存的 `ProjectSettings/Obfuz.asset`
- 选择 Marker 时 `buildPipelineSettings.enable = true`
- 已编译的 `Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine`

Build 模块不安装 Obfuz、不编辑 Vendor Settings、不编译 Encryption VM、不选择规则，也不管理 Key。

## Authoring

1. 打开 `player` Invocation。
2. 创建或选择 `PlayerBuildExtensionSelection`。
3. 添加 **Obfuz** Marker。
4. 将 Selection 分配给 `player` Invocation。
5. 保存 BuildData、Selection、Marker 与 `ProjectSettings/Obfuz.asset`。

```mermaid
flowchart LR
    A["Player Invocation"] --> B["PlayerBuildExtensionSelection"]
    B --> C["Obfuz Marker"]
    C --> D["验证 Package、Setting、VM"]
    D --> E["BuildPlayer"]
```

Marker 不包含可调字段。Obfuz Rule 与 Option 保留在 Vendor Settings。

## 生命周期

Obfuz Extension 在 Player Build 前再次验证 Contract。Extension Session 按 Selection 顺序开始，并按相反顺序释放。

Environment Guard 执行以下一致性检查：

| Obfuz BuildPipeline 已启用 | 已选择 Obfuz Marker | 结果 |
| --- | --- | --- |
| 否 | 否 | 允许 |
| 是 | 是 | 验证通过后允许 |
| 是 | 否 | 阻止 |
| 否 | 是 | 阻止 |

Build 不会切换持久化的 Obfuz Setting。

## CI

1. 恢复精确 Unity Editor 与 Obfuz Package。
2. 恢复 Obfuz Settings 和 Generated VM Source。
3. 执行 Provisioning，并要求 Unity 编译干净。
4. 验证持久化 BuildPipeline Setting。
5. 使用版本控制中的 Player Extension Selection。
6. 调用规范 Batch Mode Build。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| 未提供 Obfuz | 安装兼容 Package 并等待编译 |
| 已选 Marker 但 Pipeline 禁用 | 启用并保存 Obfuz BuildPipeline Setting |
| Pipeline 已启用但缺少 Marker | 添加 Obfuz Marker 或禁用 Setting |
| Encryption VM 不可用 | 执行 Vendor Provisioning 并编译生成代码 |
| Build 成功但 Runtime 失败 | 检查 Vendor Report、Stripping/AOT 行为和目标 Runtime Log |
