# Obfuz Player 构建集成

[English](README.md)

Obfuz Player Integration 是 Player Build Extension。Marker 选择持久化的 Obfuz BuildPipeline 集成；Adapter 在 Unity 进入 `BuildPipeline.BuildPlayer` 前验证 Package、`buildPipelineSettings.enable` 与 Generated Encryption VM。

该集成不混淆 Hot Update DLL。HybridCLR + Obfuz 负责独立的 Hot Update Workflow。

## 依赖

- 受支持的 `com.code-philosophy.obfuz` Package
- 已保存的 `ProjectSettings/Obfuz.asset`
- 选择 Marker 时 `buildPipelineSettings.enable = true`
- 已编译的 `Obfuz.EncryptionVM.GeneratedEncryptionVirtualMachine`
- Generated VM Source 的 `SecretKey` 与 `OpCodeCount` Header 与当前 Obfuz Settings 一致

Build 模块不安装 Obfuz、不选择规则，也不会在 Player Build 中重新生成 Encryption VM Source。
分配 `ObfuzProvisioningProfile` 后，Build 会在首个 Invocation 前应用 Run-scoped Secret Seed，并重新生成 Runtime Key `.bytes` 文件。

## Authoring

1. 打开 `player` Invocation。
2. 创建或选择 `PlayerBuildExtensionSelection`。
3. 添加 **Obfuz** Marker。
4. 将 Selection 分配给 `player` Invocation。
5. 需要自动 Development 或 CI Key Provisioning 时，为 Marker 分配 `ObfuzProvisioningProfile`。
6. 保存 BuildData、Selection、Marker、Profile 与 `ProjectSettings/Obfuz.asset`。

```mermaid
flowchart LR
    A["Player Invocation"] --> B["PlayerBuildExtensionSelection"]
    B --> C["Obfuz Marker"]
    C --> D["验证 Package、Setting、VM"]
    D --> E["BuildPlayer"]
```

Marker 只包含可选的 Provisioning Profile 引用。Obfuz Rule 与 Option 保留在 Vendor Settings。

## Secret Provisioning Profile

在采用 Obfuz 的项目中通过
`Create > CycloneGames > Build > Obfuz > Provisioning Profile` 创建 Profile。
Build Integration 不默认提供 Profile Asset，因为使用其他加密方案的项目不需要它。

`ObfuzProvisioningProfile` 只保存环境变量名，不保存 Secret 值：

| 字段 | 默认值 |
| --- | --- |
| `Profile Id` | `release` |
| `Activation Environment Variable` | `OBFUZ_KEY_PROFILE` |
| `Activation Value` | `release` |
| `Static Secret Environment Variable` | `OBFUZ_STATIC_SECRET_SEED` |
| `Dynamic Secret Environment Variable` | `OBFUZ_DYNAMIC_SECRET_SEED` |
| `Require Dynamic Secret` | 关闭 |

Development 与 Local Release Preview 在激活值缺失时可使用 `ProjectSettings/Obfuz.asset` 中持久化的 Seed。
Release Build 必须提供匹配的激活值以及全部必需 Secret 环境变量，否则预检失败。

Provisioner 在内存中应用 Seed，调用 Obfuz 的 `GenerateSecretKeyFile`，同步导入生成的 `.bytes`，并在全部 Build Step 完成后恢复原始内存设置与文件字节。
因此最终 Clean-source 检查看到的仍是版本控制中的原始文件。
Key 输出目录、`.bytes` 文件及相邻 `.meta` 必须预先纳入版本控制。缺少任一侧时预检直接失败，避免 AssetDatabase 自动修复改动 Workspace。

Provisioner 不会把 Secret 值写入 `ObfuzProvisioningProfile`、`ProjectSettings/Obfuz.asset`、日志或 Build Evidence。
Evidence 只记录 Hash。

Build 日志使用 `[Obfuz] Provisioned profile ... StaticKeyFingerprint=<16-hex>` 输出运行时 Key 的
SHA-256 前 8 字节。Player 的 `ObfuzRuntimeBootstrap` 使用同一算法输出 Static/Dynamic Scope 指纹，
用于核对实际打包的 Key 是否与 Build Provisioning 一致。日志不包含 Seed 或 Key 原文。

## Encryption VM Contract

Encryption VM Source 是编译期产物，不会在一次 Build 过程中重新生成，因为新的 C# 代码需要 Domain Reload 后才能被 Obfuz4HybridCLR 或 Player Build 使用。

Build Integration 会验证已提交的 `GeneratedEncryptionVirtualMachine.cs` Header 与 `Code Generation Secret Key` 和 `Encryption Op Code Count` 一致。
VM Contract 变化时，执行一次 `Obfuz > GenerateEncryptionVM`，等待 Unity 编译，提交生成源码，并同时重建 Player 与 Hot Update 产物。

## 生命周期

Obfuz Extension 在 Player Build 前再次验证 Contract。Extension Session 按 Selection 顺序开始，并按相反顺序释放。

Environment Guard 执行以下一致性检查：

| Obfuz BuildPipeline 已启用 | 已选择 Obfuz Marker | 结果 |
| --- | --- | --- |
| 否 | 否 | 允许 |
| 是 | 是 | 验证通过后允许 |
| 是 | 否 | 阻止 |
| 否 | 是 | 阻止 |

Build 不会保存或切换持久化的 Obfuz Setting。Provisioning Profile 只修改当前 Build Process 中的内存值。

## CI

1. 恢复精确 Unity Editor 与 Obfuz Package。
2. 恢复持久化的 Development Obfuz Settings、已提交 VM Source，以及包含 `.meta` 的 Key 输出目录。
3. 配置受保护环境变量：
   - `OBFUZ_KEY_PROFILE=release`
   - `OBFUZ_STATIC_SECRET_SEED`
   - 需要动态密钥时配置 `OBFUZ_DYNAMIC_SECRET_SEED`
4. 为 Obfuz Marker 分配版本控制中的 `ObfuzProvisioningProfile`。
5. 调用一次规范 Batch Mode Build；Key Provisioning 会在首个 Step 前自动执行。
6. CI Workspace 必须是一次性环境，因为生成的 Runtime Key 文件会临时包含 Release 值。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| 未提供 Obfuz | 安装兼容 Package 并等待编译 |
| 已选 Marker 但 Pipeline 禁用 | 启用并保存 Obfuz BuildPipeline Setting |
| Pipeline 已启用但缺少 Marker | 添加 Obfuz Marker 或禁用 Setting |
| Encryption VM 不可用 | 执行 Vendor Provisioning 并编译生成代码 |
| Release Build 拒绝使用持久化密钥 | 设置 `OBFUZ_KEY_PROFILE=release` 与所需 Secret 环境变量 |
| VM Source 与 Settings 不匹配 | 执行 `Obfuz/GenerateEncryptionVM`，等待编译并提交生成源码 |
| Build 成功但 Runtime 失败 | 检查 Vendor Report、Stripping/AOT 行为和目标 Runtime Log |
