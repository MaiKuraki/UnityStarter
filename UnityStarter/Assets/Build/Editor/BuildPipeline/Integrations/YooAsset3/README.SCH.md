# YooAsset 3 集成

[English](README.md) | 简体中文

YooAsset 3 Provider 为 `com.tuyoogame.yooasset` `[3.0.6,4.0.0)` 实现 `asset-content` Step。

Editor Integration Assembly 由 `BUILD_PIPELINE_HAS_YOOASSET_3` 门控。Package 缺失时，Assembly 与 Provider 会被排除，不影响核心 Build Assembly 编译。

## 配置步骤

1. 安装并锁定受支持的 `com.tuyoogame.yooasset` 版本。
2. 创建并保存有效的 Bundle Collector Settings。
3. 将 Build Profile 使用的 Package 加入 Collector Catalog。
4. 创建 `CycloneGames/Build/Content/YooAsset`。
5. 将 Bundle Collector Settings 资产指定到配置的 `Bundle Collector Setting` 字段。
6. 将配置分配给已启用的 `asset-content` 构建节点。
7. 保存 YooAsset Settings 与 Build Profile。

## 配置字段

| 字段 | 约定 |
| --- | --- |
| `Bundle Collector Setting` | 必填的 `BundleCollectorSetting` 资产显式引用 |
| `Build Output Root` | 项目相对 YooAsset Build Root |
| `Bundled File Root` | 可选的项目相对 Built-in File Root |
| `Packages` | 最多 128 个内容包配置 |
| `Cryptography` | 可选的内容包加密配置 |

`Bundle Collector Setting` 必须引用当前生效的
`BundleCollectorSettingData.Setting` 资产。构建预检会拒绝缺失、类型不符或不
匹配的引用。

各内容包配置字段：

| 字段 | 值 |
| --- | --- |
| `Package Name` | 内容包名称，必须在 YooAsset 中唯一 |
| `Package Version Override` | 可选的内容包版本；留空继承 `ContentVersion` |
| `Capability Gate` | 可选的 `Always`、`Enabled`、`Disabled` 条件 |
| `Build Pipeline` | `Scriptable`、`RawFile`、`ArchiveFile` |
| `Compression` | Provider 支持的 Scriptable Compression |
| `File Name Style` | Provider 支持的 Bundle 命名方式 |
| `Bundled Copy` | `None` 或受支持的 `OnlyCopy...` 模式 |
| `Bundled Copy Tags` | 所选 Copy 模式使用的 Tag |
| `Use Asset Dependency Database` | 启用 Provider 依赖分析 |
| `Enable Share Pack Rule` | 启用 Provider 共享规则 |
| `Verify Building Result` | 启用 Provider 结果验证 |
| `Version Collision Policy` | `FailIfVersionExists` 或 `ReplaceExactVersion` |

内容包名称和实际 `PackageVersion` 必须为 1-128 个可移植 ASCII 字符，首尾为
字母或数字，并拒绝 Windows 保留名称。

`Package Version Override` 只作用于当前 YooAsset 内容包。同一次构建中的两个
内容包可以使用不同的 `PackageVersion`。构建结果会记录每个内容包实际使用的
版本。

## Capability 资源隔离

`Capability Gate` 默认是 `Always`，现有配置不会因升级改变行为。需要按当前
Build Profile 隔离内容时，将 Package Profile 设为 `Enabled` 或 `Disabled`，
并填写 `BuildRequest` 中存在的 Capability ID。例如 Cheat Package：

```text
Capability Gate: Enabled
Capability ID: cheat
```

该条件有两层执行位置：

1. Adapter 在生成 YooAsset Build Plan 时跳过不满足条件的整个 Package。
2. Bundle Collector 使用 `Build Capability Gate` Filter Rule，在 BuildMap 和 Manifest 生成前排除资源。

Collector 的 `UserData` 格式：

```text
capability=cheat;when=enabled
```

`when` 支持 `enabled`、`disabled`、`always`。表达式中每个键只能出现一次，Capability ID 必须符合 Build Identifier 规则。Collector 的 `AssetTags` 只对已收集资源生效，不能代替 Filter Rule。

`ClearAndCopyAll` 只控制 Package 构建完成后的 Bundle 复制。它看不到已经在 BuildMap 中被排除的资源，也不能删除 Manifest 中的资源引用。因此 Cheat 资源必须在 Collector 阶段排除，不能依赖复制完成后删除。

HybridCLR 的 Assembly Output Group 也使用同一 Capability Gate。Assembly Deployment Group 与对应的 YooAsset Package 可以都绑定 `cheat Enabled`；Cheat 能力关闭时不会生成 Cheat DLL，也不会创建 Cheat Bundle。

### Capability Gate 语义

`Enabled` 和 `Disabled` 只用于描述 `BuildRequest` 条件。它们不会直接修改
Package 的 `enabled` 字段：

| `Mode` | `BuildRequest` 包含 Capability | `BuildRequest` 不包含 Capability |
| --- | --- | --- |
| `Always` | 参与构建 | 参与构建 |
| `Enabled` | 参与构建 | 跳过 |
| `Disabled` | 跳过 | 参与构建 |

`Always` 不读取 Capability ID，Inspector 会隐藏该字段。`Enabled` 和 `Disabled` 必须填写有效 ID。`Disabled` 适合只在能力关闭时生成的内容，例如普通构建专用的补充资源。

Package 的 `enabled` 与 Capability Gate 不同：

- `enabled=false` 永远不构建该 Package。
- `cheat Disabled` 只在当前 Build Profile 不提供 `cheat` 时构建。
- 所有 Package 都被 Gate 排除时，`asset-content` Step 会失败。空内容构建不视为成功。

### Capability ID

当前代码只定义了一个能力：

```csharp
BuildCapabilityIds.Cheat = "cheat"
```

`BuildRequest` 根据当前 `BuildProfile.CheatBuildMode` 和命令行覆盖项决定是否包含 `cheat`。当前不能通过只修改 Inspector 字符串来增加一个新能力。

Capability ID 必须符合 Build Identifier 规则：

- 1-64 个字符。
- 使用 lowercase ASCII 字母、数字、`.`、`_`、`-`。
- 首字符必须是字母或数字。

项目配置应统一使用 `cheat`：

```text
PKG_Example.Cheat     → cheat Enabled
example-content.cheat → cheat Enabled
Cheat Collector      → capability=cheat;when=enabled
```

当前 Validate 会检查 ID 格式，但尚不检查 ID 是否存在于能力注册表。拼写为 `cheatx Enabled` 时，Gate 找不到对应能力并按不满足处理，内容会被跳过；如果仍有其他 Package，构建可能继续成功。`cheatx Disabled` 则因为能力永远不存在而始终满足。发布前应检查构建日志和 Gate 配置，不能只依赖格式校验。

### Package Name

`Package Name` 保存 YooAsset Bundle Collector Settings 中的稳定名称，不保存
Unity 资产引用。Inspector 从 YooAsset 当前生效的 `BundleCollectorSetting` 读取
Package 列表，并缓存约一秒。

自动同步范围：

| YooAsset 变化 | 结果 |
| --- | --- |
| 新增、删除或重命名 Package | 下拉列表刷新 |
| 修改 Group、Collector、Filter Rule 或资源 | 已引用的 Package 下次按最新设置构建 |
| 新增 Package | 不会自动新增 Build Profile |
| 删除或重命名 Package | 不会自动修改已有 Profile |

新增 Package 后，在被引用的 `YooAssetBuildConfiguration` 中新增 Package
Profile 并选择名称。删除 Package 后，Active Package Profile 会在预检失败；
已被 `enabled=false` 或 Capability Gate 跳过的 Profile 不要求 Package 存在。

删除后用相同名称重建 Package，会被视为同一个逻辑内容包的配置变化。管线
不保存 YooAsset Package 对象身份或定义指纹，因此不会报告“这是另一个
Package”。新的 Group 和 Collector 配置会用于下一次构建。若复用已有内容包
版本，`FailIfVersionExists` 会阻止 Release 替换；需要新构建时应使用新的
内容包版本，只有明确允许时才使用 `ReplaceExactVersion`。

## 构建流程

```mermaid
flowchart LR
    A["验证 Collector Catalog"] --> B["生成 Build Plan"]
    B --> C["清理失效的 Bundled Package"]
    C --> D["YooAsset Build"]
    D --> E["验证 Package 输出"]
    E --> F["Stage Publication"]
    F --> G["统一终态发布决策"]
```

输出布局：

```text
<BuildOutputRoot>/<BuildTarget>/<Package>/<PackageVersion>/
```

创建 Publication Journal 前，`YooAsset3PublicationTransaction` 会比较当前配置
的 Bundled Package 集合与 `Bundled File Root` 下的直接包子目录。当前 Build
Plan 未声明的目录，只有在 `.yoo-pub.json` 能证明其归构建管线所有时，才会连同
同级 `.meta` 一起删除。没有有效 Ownership Evidence 的非空目录会使构建失败，
并保持原样。

该清理只修改 `Assets/StreamingAssets` 下的内置副本，不会删除 `Build Output Root` 下的历史版本。

启用 `OnlyCopy...` 的 Profile 可以打开临时 Player Session。Session 会把 Bundled Files 暂存到 `Assets/StreamingAssets`，并在 Player 构建失败时恢复原状态。

## Clean 与 Incremental

两种模式都保留 YooAsset 原生 Build Cache。Adapter 始终传入 `ClearBuildCacheFiles = false`，因为该选项会删除 Package Root 及全部历史版本。

`Clean` 创建新的内容包版本。`Incremental` 复用兼容且由管线所有的既有
Publication；资格由 Provider Compatibility Fingerprint 决定，不保证
Provider 原生 Delta。

两种模式都会移除当前配置已不再声明、且归构建管线所有的内置内容包。这样
Player StreamingAssets 目录会与有效 Package Plan 保持一致，同时保留内容包
版本历史。

## Cryptography

Cryptography 按 Package 通过 `YooAssetCryptographyConfiguration` 选择。Build 模块不提供加密算法、Key 或 Runtime 解密实现。

Runtime 必须提供 `RuntimeDecryptContractId` 对应的解密实现。不要把 Secret 写入 Build 配置资产。

## CI

1. 恢复锁定的 YooAsset Package 与 Bundle Collector Settings。
2. Incremental 构建恢复所需的既有 Package Publication。
3. 调用规范 Batch Mode Entry Point。
4. 归档当前完整的内容包版本目录与内置内容包目录。
5. 归档 Terminal Result Manifest 与 Provider Ownership Evidence。

## 恢复

YooAsset Staging 与 Publication 使用 `.buildpipeline/transactions` 下的 Durable Journal。中断后：

1. 打开 **Build > Pipeline > Workspace Health**。
2. 保持兼容 YooAsset Package 已安装。
3. 在开始下一次构建前恢复待处理的 `YooAsset3PublicationTransaction`。

不要手工删除 Journal、Backup、Staged Package Directory 或 `.yoo-pub.json`。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| Provider 不可用 | 安装受支持的 YooAsset Package 并重新编译 |
| Collector 引用缺失或不匹配 | 将当前生效的 Bundle Collector Settings 资产指定到 `Bundle Collector Setting` |
| Catalog 缺少 Package | 将精确 Package Name 加入 Bundle Collector Settings |
| Version Collision | 使用新 Version，或启用受保护的精确版本替换 |
| Incremental 被拒绝 | 恢复匹配 Publication 或执行 Clean |
| Bundled Files 缺失 | 检查 Package Profile 与 Bundled Copy Mode |
| Cryptography 不可用 | 恢复 Provider Adapter 与匹配的 Runtime Decryptor |
| Recovery 被阻止 | 恢复创建 Journal 时使用的内容包版本 |
| Cheat Bundle 仍存在 | 将 Cheat Collector 的 Filter Rule 设为 `Build Capability Gate`，并检查 `UserData` |
| 有 Capability Gate 但未跳过 | 检查当前 Build Profile 是否提供对应 Capability |
| Capability ID 拼写错误 | 统一改回代码已提供的 ID；当前只提供 `cheat` |
| Package Name 显示 Missing | 在 Bundle Collector 中恢复 Package，或重新选择有效名称 |
| 同名 Package 重建后复用版本 | 使用新的内容包版本；Release 默认拒绝覆盖 |

## 源码

- `YooAssetBuildConfiguration.cs`
- `YooAsset3BuildAdapter.cs`
- `YooAsset3BuildPlan.cs`
- `YooAsset3PublicationTransaction.cs`
- `YooAsset3CapabilityFilter.cs`
- `Publication/`
- `Tests/`
