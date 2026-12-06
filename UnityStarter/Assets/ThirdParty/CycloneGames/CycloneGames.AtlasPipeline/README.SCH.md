# CycloneGames.AtlasPipeline

[English](README.md) | 简体中文

Unity 2022.3+ 编辑器管线，用于数据驱动 Sprite 导入与 `SpriteAtlas`（V2）生成。支持增量索引、批量资产编辑、确定性输出与构建校验。

## 功能

- **数据驱动规则**：`AtlasImportRule` 把一个源目录映射为精灵导入设置（分平台格式、压缩、mipmap、像素风）与图集策略（`PerSourceFolder` / `PerChildFolder` / `PerSprite` / `None`）。规则存于项目自有的 `AtlasPipelineSettings` 资产，不写在代码里。
- **单次导入**：设置在 `OnPreprocessTexture` 里应用，postprocessor 从不强制重导入，无导入循环。
- **GUID 跟踪目录**：规则源目录按 GUID 存储，Project 窗口里改名后所有规则自动跟随；旧配置（只有路径）自动补写 GUID。
- **确定性输出**：规则解析顺序稳定（最长目录优先、关键字秩、配置索引兜底）；图集键唯一性校验；packables 按 `assetPath + spriteName` 双重标识判等。
- **增量索引**：postprocessor 只更新受影响的图集，全量扫描只在显式重建时发生。编辑器自动处理按**时间预算**（8ms/帧）切片。
- **批量友好**：批量导入与图集生成包在 `AssetDatabase.StartAssetEditing` 内；自身触发的 `projectChanged` 被抑制，杜绝全量重扫反馈回路；batch mode 下所有弹窗降级为 `LogWarning`。
- **安全护栏**：输出目录与源目录重叠在校验期拒绝；超大精灵显式告警（Unity 原本静默丢弃）；孤儿 `.spriteatlasv2` 自动清扫；生成后校验期望图集真实存在，缺失则构建失败。
- **ASCII 命名策略**：可选严格命名（ASCII 字母数字 `_` `-`），走改名审查流程 + 构建校验。

## 安装

本仓库中的包位于：

```text
Assets/ThirdParty/CycloneGames/CycloneGames.AtlasPipeline
```

可以通过 Git UPM 依赖引用，也可以把包目录放入 `Packages/`。包依赖
`com.cyclone-games.logging`。也支持把源码放在 `Assets/` 下；不要在 `Assets/` 和
`Packages/` 同时保留两份，否则程序集重名。

## 快速开始

本管线为显式启用。未配置的项目不应用导入规则、不生成图集、跳过构建步骤，包不会在
`Assets/` 下写入任何文件。

1. 打开 `Tools/CycloneGames/Atlas Pipeline/Open Atlas Pipeline`。
2. 在引导面板中点击 **Create Default Configuration**，或使用
   `Tools/CycloneGames/Atlas Pipeline/Create Default Configuration` 菜单。需要把设置资产放到
   `Assets/` 下其他目录时，使用 **Create at Custom Path...**。
3. 默认设置写入 `Assets/Editor/AtlasPipeline/AtlasPipelineSettings.asset`，并把
   `Assets/Editor/AtlasPipeline/AtlasPipelineManifest.txt` 与
   `Assets/Editor/AtlasPipeline/AtlasRules` 保存到该资产。自定义设置路径会生成相邻的默认路径。
   请提交设置资产、Manifest 与规则资产。
4. 配置导入规则（从 Project 视图拖入源文件夹）。
5. `Apply Importers` 写入导入设置、`Rebuild Index` 重扫索引、`Regenerate Atlases` 重建全部图集。

选中设置资产后，可以在自定义 Inspector 中编辑管线行为、项目路径、命名、打包默认值、规则资产和排除目录。逐条规则编辑仍使用管线窗口。

图集输出目录由设置资产中的 `Output Atlas Folder` 指定。

删除设置资产即可停用管线。

## 核心概念

`AtlasPipelineSettings` 持有项目级生成策略和有序的 `AtlasRuleAsset` 引用。
`AtlasImportRule` 把源目录映射为 Sprite 导入设置与图集策略。源目录同时保存 GUID 和项目
相对路径。

规则解析顺序固定：最长匹配目录优先，然后是关键字秩和配置顺序。生成图集的 key 会校验
唯一性。Runtime Extraction 规则要求矩形、未旋转、未压缩的源页，使运行时图集可以直接复制
Sprite 区域。

## 项目路径

项目中只能有一个 `AtlasPipelineSettings` 资产。包会按类型在 `Assets/` 下查找它，因此移动
设置资产不会中断管线。

设置、规则和 Manifest 属于仅编辑器使用的配置，应放在 `Editor` 目录下。默认位置是
`Assets/Editor/AtlasPipeline`。生成后的 Atlas 输出与这些配置分离，可以被 Player 或内容
Provider 打包。

Manifest 与目录路径通过 Inspector 选择。路径同时保存 GUID 和项目相对路径；资源移动或
重命名后优先按 GUID 解析新路径。所有路径必须位于 `Assets/` 下。

`Output Atlas Folder` 使用 Folder ObjectField。若目录尚不存在，可点击
`Create Current Folder` 立即创建；Atlas 生成阶段也会按需创建，因此全新的 CI 工作区不需要
提交空目录。

| 路径 | 配置方式 |
| --- | --- |
| 设置资产 | `Assets/` 下任意位置；默认 `Assets/Editor/AtlasPipeline/AtlasPipelineSettings.asset` |
| Manifest | 设置资产中的 `Manifest Path`；默认 `Assets/Editor/AtlasPipeline/AtlasPipelineManifest.txt` |
| 规则资产 | `Assets/` 下任意位置；`Default Rule Folder` 只用于新建规则和旧规则迁移 |

## 工作流

1. 创建一个 `AtlasPipelineSettings` 资产。
2. 添加 `AtlasRuleAsset`，并指定源目录。
3. 应用导入设置、重建索引，然后重新生成图集。
4. 只对还需要被 `DynamicAtlas` 消费的规则启用 Runtime Extraction。
5. 生成 Player 或内容包前执行构建校验。

## 运行时提取（DynamicAtlas）

大多数图集是纯静态内容，应保留渲染最优的默认配置：开启 rotation、开启 tight packing、使用分平台压缩格式。少数图集需要把 Sprite 交给运行时 `DynamicAtlas` 消费（见 [CycloneGames.DynamicAtlas 包文档](../CycloneGames.DynamicAtlas/Documentation~/DynamicAtlas.SCH.md)），后者要求矩形、未旋转、未压缩的源几何。在规则上启用 **Runtime Extraction (DynamicAtlas)** 可以把这组要求作为一键预设应用，无需手动调整三个字段。

### 选择图集策略

| 内容 | 推荐路径 |
| --- | --- |
| 构建期已知的静态 UI | 构建期 `SpriteAtlas`，使用默认设置（rotation、tight packing、压缩） |
| 运行时下载或 Live Service 图片 | 运行时把松散或远程纹理直接喂给 `DynamicAtlasService`（`CycloneGames.DynamicAtlas` 包） |
| 混合：既要打进图集又要进入运行时图集的创作 Sprite | 在规则上启用 Runtime Extraction 预设 |

### Runtime Extraction 预设

在规则 Inspector 中启用 **Runtime Extraction (DynamicAtlas)**。预设强制关闭 rotation、关闭 tight packing、平台格式固定为 `RGBA32`；被管理的字段变为只读（标注 *Managed by preset*）。未启用预设但当前配置会被运行时图集拒绝时，Inspector 会显示提示并提供一键修复按钮。`pixelArt` 规则行为相同：同时禁用 rotation 与 tight packing。

### 图集可读性

全局设置 **Atlas Readable**（Packing 面板 *Runtime Access* 区）让所有生成的图集纹理可从 CPU 代码读取。默认关闭，图集走 GPU-only 快速路径；只有确实需要 CPU 读回图集页面的项目才应显式开启。

### 构建期校验

`RunForBuild` 会校验所有启用 Runtime Extraction 的规则所生成图集的「rotation 关闭 / tight packing 关闭 / `RGBA32`」三元组。任何违规都会使构建失败，让配置错误的图集在构建期暴露。

## 构建集成

包本身不依赖项目的 Build 模块。薄薄的 `IBuildStep` 适配器位于：

```text
Assets/Build/Editor/BuildPipeline/Integrations/AtlasPipeline/
```

它为通用 `atlas-pipeline` 步骤注册 CycloneGames Provider。Adapter 通过反射解析本包，因此
集成程序集不引用 `CycloneGames.AtlasPipeline.Editor`。在 `BuildData.asset` 中添加 Invocation，
并让消费 Atlas 输出的 `asset-content` 或 `player` Invocation 依赖它。

## 测试

EditMode 测试（NUnit）在 `Tests/Editor/`，覆盖纯逻辑：命名策略、规则匹配、平台格式映射、PNG/JPEG 头解析、GUID 跟随目录引用、旋转策略。从 `Window > General > Test Runner` 运行。

## 命名约定

- 程序集：`CycloneGames.AtlasPipeline.Editor`
- 命名空间：`CycloneGames.AtlasPipeline`
- 设置资产（项目自有）：`Assets/` 下唯一一份，默认
  `Assets/Editor/AtlasPipeline/AtlasPipelineSettings.asset`
