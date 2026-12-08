# Addressables 集成

[English](README.md) | 简体中文

Addressables Provider 实现 `asset-content` Step。它调用 Unity Addressables
Editor API 构建内容，把输出绑定到当前构建的 `ContentVersion`，并登记暂存
发布项。`AddressablesSettingsTransaction` 负责保存和恢复
Settings；`AddressablesPublicationTransaction` 负责暂存输出和中断恢复。

核心 `Build.Pipeline.Editor` 没有 Addressables 编译期依赖。可用性由 `UnityEditor.AddressableAssets.Settings.AddressableAssetSettings` 和 Adapter 使用的 Editor API 形状决定。

## 配置步骤

1. 安装兼容的 `com.unity.addressables` Package。
2. 创建并保存 Addressables Settings、Group、Schema 与 Profile。
3. 配置 Active Profile 的 Local/Remote Build Path 与 Load Path。
4. 启用 Remote Delivery 时配置 Remote Catalog Path。
5. 创建 `CycloneGames/Build/Content/Addressables` 配置。
6. 将配置分配给已启用的 `asset-content` 构建节点。
7. Preflight 前保存 Addressables 与 Build 资产。

## 配置字段

| 字段 | 约定 |
| --- | --- |
| `Build Remote Catalog` | 生成 Remote Catalog；两个 Remote Catalog Path 必须可解析 |
| `Package Version Override` | 可选的内容包版本；留空继承 `ContentVersion` |
| `Copy To Output Directory` | 发布 Artifact Tree；Incremental 必须开启 |
| `Publication Root` | 项目相对输出根；留空使用构建节点隔离的默认目录 |
| `Baseline Asset` | `Assets/` 下已导入的 `addressables_content_state.bin` |
| `Baseline Path` | CI 恢复的项目相对 Baseline |
| `Allow External Profile Sources` | 允许 CI 专用的项目外 Profile 输出 |
| `Additional Publication Roots` | 将项目相对 Source Root 映射到安全的目标文件夹 |

`Baseline Asset` 与 `Baseline Path` 只能设置一个。附加目标不能使用 `PlayerData`、`RemoteContent`、`BuildMetadata` 或 `AddressablesArtifacts.json`。

`Package Version Override` 只作用于当前 Addressables 内容包。构建结果清单
会记录实际使用的 `PackageVersion`。该值必须能作为可移植路径段，只允许
ASCII 字母、数字、`.`、`_` 和 `-`，首尾必须是字母或数字。

## Capability 隔离

当前 Addressables Provider 没有 `BuildCapabilityGate`。Adapter 通过 `AddressableAssetSettings.BuildPlayerContent` 构建默认 Settings 中的全部内容，因此 YooAsset 的 Package Gate 和 Collector Capability Filter 不会作用于 Addressables。

Addressables Label 是资源查询和加载元数据，不会阻止资源进入 Bundle 或 Catalog。给资源设置 `cheat` Label 后直接构建，资源仍可能进入 PlayerData 或 RemoteContent。

使用 Addressables 时，Capability 隔离必须作为独立集成实现：

- 整体内容开关：在 `AddressablesBuildConfiguration` 上增加 Capability Gate，跳过一个完整的 `asset-content` 构建节点。
- Group 级隔离：在 `BuildPlayerContent` 前按 Capability 禁用不满足条件的
  Group，并通过 `AddressablesSettingsTransaction` 恢复配置。
- 更细粒度过滤：实现地址版本对应的自定义 Build Script，必须在 Gather 和 Bundle 生成前排除资源。

不要用标签代替构建前过滤。增加 Group 级或资源级隔离前，需要在目标 Addressables 版本上校验 API、Settings 修改范围和恢复测试。

## Clean 构建

```mermaid
flowchart LR
    A["Preflight"] --> B["获取 Build Lock"]
    B --> C["快照 Settings"]
    C --> D["BuildPlayerContent"]
    D --> E["验证文件"]
    E --> F["Stage Publication"]
    F --> G["恢复 Settings"]
    G --> H["统一终态发布决策"]
```

Clean 构建创建新的 Content Baseline。Adapter 临时应用请求中的 Catalog 与 Player Version 设置，必要时清理 Active Builder Cache，随后恢复 Settings，只发布 Build Result 报告的文件。

## Incremental Content Update

Incremental 构建要求：

- 构建节点使用 `Incremental`
- 启用 Remote Catalog
- 启用 Output Publication
- 存在一份完整的、由管线所有的 `addressables_content_state.bin`
- Target、Profile、Unity Version、Player Version、Load Path、Size 与 SHA-256 全部匹配
- 不直接供 Player 使用

验证后的 Baseline 会复制到构建节点本地 Scratch Directory，再交给 Vendor API 使用。Incremental 输出不能进入 Player Build。

## Player 构建

直接消费 Clean Addressables 构建节点的 Player 会打开独占 `addressables-player-session`：

1. 验证 Package 支持情况和 `ContentVersion`。
2. 快照 Addressables Settings。
3. 临时选择 `DoNotBuildWithPlayer`，防止隐式二次内容构建。
4. 使用已构建的 Addressables Data 构建 Player。
5. 恢复原始 Settings 与序列化文件。

两个 Addressables Content 构建节点不能同时供一个 Player 使用，因为 Player Session 是进程级全局状态。

## 发布布局

```text
<PublicationRoot>/<BuildTarget>/
  PlayerData/
  RemoteContent/
  BuildMetadata/
  <AdditionalDestination>/
  AddressablesArtifacts.json
  .buildpipeline-owner.json
```

`AddressablesArtifacts.json` 记录目标平台、内容基线版本、增量模式、
Unity 版本、当前 Profile、Player 版本、远程 Catalog 路径、文件大小和
SHA-256。所有权文档记录发布事务 ID。

## 恢复

Pending Recovery State 位于：

```text
.buildpipeline/transactions/addressables-settings/
.buildpipeline/transactions/addressables/<invocation-id>/
```

中断后使用 **Build > Pipeline > Workspace Health** 或：

```text
-pipelineRecoverOnly
```

不要手工删除 Journal、Staged Output、Backup、Ownership File 或 Settings Snapshot。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| Provider 不可用 | 安装兼容 Addressables Package，并等待 Editor 编译完成 |
| API 形状不支持 | 恢复受支持的 Package 版本 |
| Settings 或 Group 未保存 | 保存或还原所有被报告的 Addressables 资产 |
| Active Target 不匹配 | 在调用构建前切换 Unity Target |
| Remote Catalog 缺失 | 验证两个 Remote Catalog Path 和生成的 Catalog Hash |
| Incremental Baseline 被拒绝 | 恢复精确的管线发布物和匹配元数据 |
| Multiple Player Content Sessions | Player 依赖闭包中只保留一个 Addressables 构建节点 |
| Cheat 资源仍进入 Bundle | Addressables 当前不支持 Capability Gate；Label 不能替代构建前过滤 |
| 从 YooAsset 切换到 Addressables | YooAsset Capability 配置不会自动迁移，需要独立实现 Addressables Provider 过滤 |
