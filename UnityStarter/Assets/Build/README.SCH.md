# Build 构建管线

[English](README.md) | 简体中文

`Assets/Build` 是只运行在 Unity Editor 中的构建管线，用于 Player、资源内容、热更新程序集和可选 Provider 集成。Build Profile（类型 `BuildProfile`）保存构建定义和产品身份。管线验证请求，按依赖顺序执行选中的构建节点，恢复临时 Unity 状态，再通过发布屏障对已登记的暂存发布项作出一次提交或回滚决定，最后写入 Result Manifest。

项目集成通过 `BuildMetadataContribution` 附加有界机器元数据。Player Step
在写入 `PlayerBuildMetadata.asset` 前冻结贡献，并把同一组条目写入 Result
Manifest。`VersionInfoData` 保存显示、内容、包版本以及来自 `BuildVersionContext`
的完整构建/源码溯源（Provider、修订号、分支、提交数/日期、身份来源、构建号、
CI Provider/Run Id 与构建日期）；不保存 Provider Payload 或机器身份。

当前项目使用 Unity `2022.3.62f3`。Package 版本以 `Packages/manifest.json` 和 `Packages/packages-lock.json` 为准，不应把这里的版本复制到其他项目。

## 目录

- [快速开始](#快速开始)
- [构建情景配方](#构建情景配方)
- [构建模型](#构建模型)
- [执行模型](#执行模型)
- [内置 Step](#内置-step)
- [集成](#集成)
- [输出与证据](#输出与证据)
- [恢复](#恢复)
- [命令行参数](#命令行参数)
- [故障排查](#故障排查)
- [文档索引](#文档索引)

## 快速开始

### 1. 准备项目

1. 使用 `ProjectSettings/ProjectVersion.txt` 中的 Unity 版本打开项目。
2. 安装目标平台模块。
3. 只安装当前构建定义需要的可选集成。
4. 将 Unity 切换到目标平台。管线只验证 Active Target，不会在构建过程中切换平台。
5. 保存 Vendor Settings，并将 Build Profile 纳入版本控制。
6. Release 和 CI 构建使用经过 VCS Provider 验证的 Clean Source Workspace。

### 2. 创建 Profile

选择：

```text
Assets/Create/CycloneGames/Build/Build Profile
```

保存到 `Assets/` 下，例如：

```text
Assets/Settings/Build/Player.asset
```

项目只有一个起始 Profile 时使用 `Player.asset`。存在多套环境时，按
`<Environment>_<BuildGoal>` 命名。目标平台由 `-buildTarget` 指定，不写入 Profile
名称。

| Profile | 文件名示例 |
| --- | --- |
| 仅 Player 的起始 Profile | `Player.asset` |
| Development Full Player | `Development_FullPlayer.asset` |
| Release Full Player | `Release_FullPlayer.asset` |
| 局部内容校验 | `Focused_Content.asset` |
| 局部 HotUpdate 校验 | `Focused_HotUpdate.asset` |
| Release Update Bundle | `Release_UpdateBundle.asset` |

CI 使用的 Profile 必须是持久化 main asset，不能位于 `Packages/`，也不能只在运行时创建。

### 3. 配置 Profile

Player 构建的必要字段：

| 字段 | 约定 |
| --- | --- |
| `Launch Scene` | Player 的第一个 Scene |
| `Application Version` | 应用版本，使用三段数字，例如 `1.2.3` |
| `Application Display Version` | 展示版本；可自行设置格式，留空时沿用应用版本 |
| `Output Base Directory` | 项目相对 Build Root，默认 `Build` |
| `Company Name` | 非空产品身份 |
| `Product Name` | 可移植的产物名称 |
| `Application Identifier` | 点分隔的 Application Identifier |
| `Transient Runtime Version Info` | `Assets/.../Resources/` 下生成 `VersionInfoData` 的目标路径 |

`Transient Runtime Version Info` 属于项目配置，不依赖 `Assets/Build` 的安装位置。
项目可以选择任意包含精确 `Resources` 目录段的 `Assets/` 子目录。Pipeline
会在同一目录写入 `PlayerBuildMetadata.asset`。
`VersionInfoData` 不是持久作者资产，只在 Player 构建期间生成。构建结束后恢复
原资产的字节与 meta 状态；构建前不存在的生成文件及目录会被删除。

已有 `VersionInfoData` 可以拖入 Profile Inspector 作为兼容目标。Profile 只保存
其资产路径；生成值仍来自 `BuildVersionContext`，构建后会原样恢复该资产。

`Require Clean` 要求源码 Workspace 干净。`Allow Dirty Development` 只允许交互式 Development 构建使用 Dirty 或无法验证的 Workspace。`Allow Dirty Local Release` 还会允许交互式 Local Release Preview 与 Local Update Preview 使用 Dirty 或无法验证的 Workspace。Batch Mode 和 Qualified Release 始终要求源码干净。

`Cheat Build Mode` 决定本次构建是否请求 `ENABLE_CHEAT`。Global State Scope 在任何编译之前改写 PlayerSettings 的符号集合：请求 Cheat 就补上，未请求就移除，构建结束后恢复原值。热更 DLL 编译和 Player 构建读到同一份集合，可选 Cheat 程序集用 `defineConstraints: ["ENABLE_CHEAT"]` 声明自己，没请求时不会出现在产物里。Cheat 内容组仍由对应的 Capability Gate 控制。

用 Build 流程出包时不需要手工维护 `HybridCLRSettings.asset` 的程序集列表，热更程序集由 HybridCLR 与 HybridCLR + Obfuz 热更步骤配置中每个组引用的 `HotUpdateAssemblySource` 资产提供。其余字段见 [HybridCLR](Editor/BuildPipeline/Integrations/HybridCLR/README.SCH.md)。

### 4. 选择构建定义

Quick Setup 提供以下构建预设：

| Preset | 输出 |
| --- | --- |
| `Player Only` | Player |
| `Player + Content` | Content，然后 Player |
| `Full Player` | Hot Update、Content，然后 Player |
| `Content Only` | Content |
| `Content + Hot Update` | Hot Update，然后 Content |
| `Hot Update Only` | Hot Update |

`Build Steps & Routing` 是唯一的构建节点编辑入口，用于分配配置，并处理自定义 Step Type、多个 Provider 实例或非标准依赖。

常用构建目标对应以下构建定义：

| 目标 | Quick Setup 路径 | 最终成员 |
| --- | --- | --- |
| 仅 Player | `Player Only` | `player` |
| Player 加当前内容 | `Player + Content` | `asset-content`、`player` |
| Full Player Release | `Full Player` | `hot-update`、`asset-content`、`player` |
| 内容包 | `Content Only` | `asset-content` |
| HotUpdate 包 | `Hot Update Only` | `hot-update` |
| Update Bundle | `Content + Hot Update` | `hot-update`、`asset-content`，不含 `player` |

项目需要 Atlas 或 DataTable 校验时，再加入 `atlas-pipeline` 或
`data-table-validation`。内容不得使用缺失或过期输出时，添加从 `asset-content`
到该 Producer 的 `Required` Dependency。

### 5. 分配 Step 配置

| Step | Configuration | 配置要求 |
| --- | --- | --- |
| `player` | `PlayerBuildExtensionSelection` | 可选；留空构建不带 Extension 的 Player |
| `asset-content` | `AssetContentBuildConfiguration` 子类 | 启用时必需 |
| `hot-update` | `HotUpdateBuildConfiguration` 子类 | 启用时必需 |
| `atlas-pipeline` | `AtlasPipelineBuildConfiguration` 子类 | 启用时必需 |
| `data-table-validation` | `DataTableValidationConfiguration` | 可选；留空使用默认值 |
| `asset-path-audit` | `AssetPathAuditConfiguration` | 可选；留空使用默认范围 |

从所属构建节点创建配置资产，资产引用与配置一起提交。创建规则、Inspector
行为和验证见 [CONFIGURATION.SCH.md](CONFIGURATION.SCH.md)。

### 6. 运行

Inspector 操作：

- **Run Saved Recipe / Distributable**（运行已保存的构建定义 / 可分发）：包含 `Qualified Release` 与平台导出操作。
- **Run Saved Recipe / Local Validation**（运行已保存的构建定义 / 本地验证）：包含 `Development`、`Local Release Preview`，以及无 Player Profile 的 `Local Update Preview`。
- **Focused Builds**：默认折叠，运行有界输出且不修改 Profile。
- **Exact Invocation**（精确构建节点）：只执行一个构建节点，并展开其 `Required` 闭包；
  `If Selected` 依赖仍保持可选。

**Local Release Preview** 执行 Profile 中所有已启用的构建节点，并展开各自的
`Required` 闭包。参与本地构建的 Step 由 Profile 配置决定，不按 Step 类型写死。
它与 CI Release 的区别是本地输出目录、固定的本地
`BuildNumber`/`PackageVersion` 命名空间和源码清洁策略；Batch CI 仍要求
verified-clean 源码。

**Local Update Preview** 用于没有 Player 构建节点的 Update 或 Content Profile。它使用
同一个 Build Root，将输出写到 `Build/LocalPreview/UpdateBundle`，不会发布或覆盖
HybridCLR Release Baseline。HotUpdate 使用 Incremental 时必须存在与当前
Application Version、Target、Backend、HybridCLR Settings、Player Settings 和
程序集范围兼容的 Baseline。

未保存的 Profile 或配置资产会阻止所有构建操作，应先保存这些 Authoring 资产。

命令行和 CI Runner 配置见 [CI.SCH.md](CI.SCH.md)。首次本地构建可在 Inspector
执行，再把同一份已保存 Profile 接到 CI Entry Point。

首次构建后检查 Result Manifest 和声明产物。文件路径与退出码见
[输出与证据](#输出与证据)。

### Standalone 输出

Standalone Player 构建期间会临时关闭 Unity 的 **Create Visual Studio Solution**，构建后恢复原值。如果声明的可执行文件或输出文件夹没有生成，发布阶段会失败。

CI Artifact Rule 只发布所选 Profile 声明的产物。Player Profile 发布最终
Player 输出；Update、Content 或 HotUpdate Profile 发布各自的产物。如果输出
文件数超过 Server 的 Artifact 数量限制，应把输出目录发布为单个压缩包。

## 构建情景配方

本节用 Build Profile 组合常见商业发布形态：单机 Player、单机 Player 加追加内容
（DLC），以及同时带热更产物和追加内容的完整 Player。所有配方只使用已注册的构建
节点、Step 配置和依赖边。

一个 Build Profile 保存一条构建定义。每个启用的构建节点（`Invocation`）声明
Step 类型、可选配置资产、Incrementality 和依赖关系。Runner 按拓扑顺序串行执行
选中节点，恢复临时 Unity 状态后才发布暂存产物。

```mermaid
flowchart LR
    P["Build Profile"] --> R["已保存构建定义"]
    R --> H["hot-update"]
    R --> C["asset-content"]
    R --> D["dlc-content<br/>asset-content"]
    R --> L["player"]
    H --> C
    C --> L
```

| 情景 | Quick Setup 预设 | 构建节点 | 额外配置 |
| --- | --- | --- | --- |
| 单机 Player | `Player Only` | `player` | 填写 Player 字段和可选 Player 扩展 |
| 内容打入 Player 的单机 | `Player + Content` | `asset-content`、`player` | 分配一个内容配置；建立 `asset-content -> player` 依赖 |
| 追加内容（DLC） | 任意基础配方 | 增加 `dlc-content = asset-content` | 创建第二个内容配置，使用独立的输出根与供应商资产 |
| 带热更的完整 Player | `Full Player` | `hot-update`、`asset-content`、`player` | 分配热更与内容配置；保持 `hot-update -> asset-content -> player` |
| 不发 Player 的内容与热更更新 | `Content + Hot Update` | `hot-update`、`asset-content` | 使用 `Incremental` 消费兼容的 Baseline |
| 完整 Player 加追加内容 | `Full Player` 加 `dlc-content` | `hot-update`、`asset-content`、`dlc-content`、`player` | 增加 `dlc-content` 节点及其配置 |

`Incremental` 需要上一次发布留下的兼容 Provider Evidence。无法证明兼容时构建
失败；先用 `Clean` 重建前置产物。

### 单机 Player

Player 只依赖自身编译内容、不需要内容构建时使用这个配方。

```mermaid
flowchart LR
    L["player"]
```

1. 创建 Build Profile，应用 `Player Only` 预设。
2. 填写必需的 Player 字段：`Launch Scene`、`Application Version`、
   `Output Base Directory`、`Company Name`、`Product Name` 和
   `Application Identifier`。
3. `VersionInfoData` 指向 `Assets/` 下包含 `Resources` 目录段的目录。
4. 不需要 Player 扩展时，`player` 的 Configuration 保持为空。需要扩展时创建
   `PlayerBuildExtensionSelection`，按执行顺序加入供应商 Marker。
5. 按发布策略设置 `Cheat Build Mode`，保存 Profile，然后执行
   **Run Saved Recipe / Distributable**。

只执行单个节点时的命令行：

```powershell
& "<UnityEditorPath>" -batchmode -nographics `
  -projectPath "<UnityProjectPath>" -buildTarget Win64 `
  -executeMethod Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine `
  -pipelineProfile "Assets/Settings/Build/Standalone.asset" `
  -pipelineScriptingBackend IL2CPP -pipelineSelect player `
  -pipelineBuildNumber 100 -pipelineContentVersion "res-1.0.100"
```

核对 Result Manifest 的 `status` 与 `player` 节点，确认构建根目录下存在声明的输出
路径，并确认临时生成的 `VersionInfoData.asset` 和 `PlayerBuildMetadata.asset` 已按
[输出与证据](#输出与证据) 恢复或删除。

### 单机 Player 加内容

Player 依赖内容构建时使用 `Player + Content`。内容构建必须先于 Player 执行。

```mermaid
flowchart LR
    C["asset-content"] -->|"IfSelected"| L["player"]
```

1. 创建 Build Profile，应用 `Player + Content`。
2. 从 `asset-content` 节点创建配置资产并保存到 `Assets/` 下。YooAsset 示例见
   [YooAsset 配置](Editor/BuildPipeline/Integrations/YooAsset3/README.SCH.md#配置步骤)。
3. 保留 `asset-content -> player` 的 `IfSelected` 边，以便仍可按节点聚焦选择；
   要求 Player 必须带内容时改为 `Required`。
4. 保存 Profile 并执行构建定义。

`Clean` 创建新的内容基线。同一次构建中消费内容的 Player 在内容节点通过校验后
拿到暂存发布结果；发布失败时 Player 节点不会发布。

### 追加内容（DLC）

管线没有内置的 DLC 类型。追加内容就是一份独立配置、独立目的地的额外内容输出。
按内容的消费方式选择布局。

#### 追加内容放进现有内容节点

在现有供应商配置中增加一个 Package Profile；发布节奏不同的包填写独立的
`Package Version Override`。这种方式保留一个 `asset-content` 节点和一个输出根。

适用于基础内容与追加内容共用供应商输出根、构建节奏一致、由同一次发布决定的情况。

#### 追加内容单独使用 `asset-content` 节点

追加内容有独立输出根、配置资产、发布节奏或 CI 发布任务时使用第二个内容节点。

1. 增加一个构建节点，例如 id 为 `dlc-content`，Step 类型为 `asset-content`。
2. 创建独立配置资产。YooAsset 中设置与其它节点不重叠的 `Build Output Root` 和
   `Bundled File Root`。
3. 追加内容作为独立产物发布时，不要从 `player` 向 `dlc-content` 加依赖边。节点
   在构建定义中启用就会执行，产物作为独立产物发布。
4. 只有节点之间存在顺序要求时才添加 `IfSelected` 边。

```mermaid
flowchart LR
    C["asset-content<br/>基础内容"] -->|"IfSelected"| L["player"]
    D["dlc-content<br/>追加内容"] -.->|"独立发布"| O["追加内容输出根"]
```

保存包含 `dlc-content` 节点的 Profile 后，可以执行完整构建定义，也可以聚焦该节点
只发布追加内容：

```powershell
& "<UnityEditorPath>" -batchmode -nographics `
  -projectPath "<UnityProjectPath>" -buildTarget Win64 `
  -executeMethod Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine `
  -pipelineProfile "Assets/Settings/Build/Release_WithAddOn.asset" `
  -pipelineScriptingBackend IL2CPP -pipelineSelect dlc-content `
  -pipelineBuildNumber 100 -pipelineContentVersion "res-1.0.100"
```

`-pipelineRecipe` 会替换整条已保存构建定义，显式配方必须列出全部节点和依赖，且不能
与 `-pipelineSelect` 同时使用。多节点情景直接在 Profile Inspector 中为节点分配配置，
不要用命令行重建整条配方。

约束：

- Provider 配置声明了输出根和包名。重复的包名、重叠的输出根、冲突的输出所有权
  会在 Preflight 或发布阶段失败。
- 部分 Provider 占用进程级 Editor 会话并声明独占 Player 会话键。两个内容节点
  若向同一个 Player 供货且抢占同一键，Preflight 会报告两个节点 id 并失败。
  Addressables 不允许两个内容节点同时供入一次 Player 构建。
- Capability Gate（`Enabled` / `Disabled` / `Always`）只接受 `BuildRequest` 中存在
  的能力 ID。当前 Build 核心只注册 `cheat`，在 Inspector 里填写任意字符串不会注册
  新能力。
- 管线只负责发布文件，不定义下载、授权或运行时加载。新增的 Provider 包名在项目
  运行时显式消费之前，不是运行时的逻辑包。

### 带热更的完整 Player

Player 需要携带 AOT 代码、热更程序集产物和内容时使用 `Full Player`。内容节点
收集热更产物，Player 节点最后执行。

```mermaid
flowchart LR
    H["hot-update"] -->|"IfSelected"| C["asset-content"]
    H -->|"IfSelected"| L["player"]
    C -->|"IfSelected"| L["player"]
```

1. 创建 Build Profile，应用 `Full Player`。
2. 分配 `hot-update` 配置。HybridCLR 中为每个输出组指定
   `HotUpdateAssemblySource`，输出目录不得与 AOT Metadata 目录重叠。说明见
   [HybridCLR](Editor/BuildPipeline/Integrations/HybridCLR/README.SCH.md)。
3. 分配收集热更产物的 `asset-content` 配置。
4. 按要求的顺序分配 Player 扩展（例如先配置热更 Provider，再挂 Obfuz Marker）。
5. 清洁发布时保持所有节点为 `Clean`。先执行一次 `Clean`，发布后续 `Incremental`
   更新构建所需的 Provider Baseline。

要把追加内容与同一个 Player 一起发布，按上一节增加 `dlc-content` 节点。追加内容
需要代码时，在热更配置中增加一个独立的 Assembly Output Group，并在对应内容配置
中收集该组的输出目录与元数据。

```mermaid
flowchart LR
    H["hot-update"] -->|"IfSelected"| C["asset-content<br/>基础内容"]
    H -->|"IfSelected"| L["player"]
    C -->|"IfSelected"| L
    D["dlc-content<br/>追加内容"]
```

### 仅更新配方

不需要构建 Player 时使用 `Content + Hot Update` 或 `Hot Update Only`。更新构建
消费兼容 Baseline 的 Provider Evidence，只产出更新产物。

1. 从产出 Baseline 的 `Full Player` Profile 复制一份。
2. 切换为更新预设，或在副本上禁用 `player`。
3. 按兼容性需要把 `hot-update` 与 `asset-content` 设为 `Incremental`。
4. 保存更新 Profile，执行 **Run Saved Recipe / Local Validation**。

更新 Profile 必须保持与 Baseline 相同的 Target、Scripting Backend、Unity 版本、
程序集范围和 Provider 输入。

### 核对情景产物

| 检查项 | 证据 |
| --- | --- |
| 节点成员与顺序 | Result Manifest 的节点列表与各节点状态 |
| 输出与所有权 | Result Manifest 的输出路径；每个自有输出包含所有权标记 |
| Baseline 兼容性 | 构建日志中的 Baseline 校验记录；`Incremental` 失败会指出不匹配的输入 |
| Unity 设置恢复 | Scope 修改过的设置在一次运行结束后回到保存值 |
| 追加内容输出隔离 | 追加内容输出根与基础内容、Player 的输出根均不重叠 |

构建失败时保留 Result Manifest 和日志，修正报告指出的 owner 和约束后重跑。不要
手工修改所有权标记、Journal 或 Baseline 文件。

## 构建模型

| 名称 | 含义 |
| --- | --- |
| Build Profile | 保存产品身份和构建定义的持久化资产，脚本类型为 `BuildProfile`。 |
| 构建定义（Build Recipe） | Build Profile 中已保存的构建节点、配置、Incrementality 和依赖边。 |
| 构建预设（Preset） | Quick Setup 用来选择标准构建节点的模板。应用 Preset 会修改当前构建定义；非标准节点会保留，并可能被禁用。构建定义也可能不匹配任何 Preset。 |
| Build Step | 通过 `IBuildStep` 和 `[BuildStepRegistration]` 注册的实现。 |
| 构建节点（`Invocation`） | Build Profile 中引用 Step Type 和配置的节点。资产字段与 API 仍使用 `Invocation`。选中的构建节点每次构建最多执行一次。 |
| 暂存发布项（`IBuildDeferredPublication`） | Step 暂存并交给 Runner 发布的持久化输出，只有部分 Step 会产生。 |
| Transaction / Journal | 特定操作使用的持久化状态，用于暂存文件、记录所有权、恢复中断进程以及提交或回滚。 |
| 发布屏障（`BuildPublicationBarrier`） | Runner 对一次构建登记的全部暂存发布项作出统一提交或回滚决定的位置。 |

### 构建节点（Invocation）

| 字段 | 含义 |
| --- | --- |
| `Enabled` | 是否属于已保存的构建定义 |
| `Invocation ID` | 构建节点 ID；依赖、CI、状态路径和证据使用该值 |
| `Step Type` | 已注册的 Step 实现 |
| `Configuration` | 可选或必需的持久化 `ScriptableObject` |
| `Incrementality` | `Clean` 或 `Incremental` |
| `Dependencies` | Producer 到 Consumer 的有向边 |

`Invocation ID` 不区分大小写且必须唯一，只允许小写 ASCII 字母、数字、`.`、`_`、`-`。

### 依赖

| 模式 | Focused Selection | Saved Selection | 目标缺失 |
| --- | --- | --- | --- |
| `Required` | 加入依赖及其 `Required` 闭包 | 依赖必须启用 | 验证失败 |
| `IfSelected` | 不增加成员 | 两个构建节点都选中时只负责排序 | 忽略 |

列表位置只表示 Authoring 顺序，实际顺序由依赖边和稳定拓扑排序决定。

```mermaid
flowchart LR
    H["hot-update"] -->|"IfSelected"| C["asset-content"]
    H -->|"IfSelected"| P["player"]
    C -->|"IfSelected"| P
```

多条 Edge 可以指向同一个构建节点，但该构建节点只执行一次。

## 执行模型

```mermaid
flowchart LR
    A["Build Profile"] --> B["Selection 与 BuildRequest"]
    B --> C["Preflight"]
    C --> D["Compiled DAG"]
    D --> E["执行选中的构建节点"]
    E --> P["登记暂存发布项"]
    E --> R["恢复临时 Unity 状态"]
    P --> F["发布屏障"]
    R --> F
    F --> G["Result Manifest"]
```

Runner 依次执行：

1. 解析 Profile、构建节点选择、Override 和不可变 BuildRequest。
2. 获取项目 Lease，并检查 Workspace Recovery 状态。
3. 捕获源码与 Authoring Provenance。
4. 编译并验证依赖图。
5. 只安装选中 Step 需要的临时 Unity 状态。
6. 串行执行实际选中的构建节点。
7. 恢复临时 Unity 状态。
8. 通过发布屏障对已登记的暂存发布项作出一次统一决定。
9. 写入并验证 Terminal Result Manifest。

执行必须串行，因为 Unity Settings、`AssetDatabase`、PlayerSettings 和多数 Provider API 都属于进程级或 Editor 线程状态。平台和 Profile 矩阵应在独立 Unity Workspace 中并行。

并非每个 Build Step 都会产生暂存发布项。Step 暂存持久化输出后，通过
`BuildExecutionContext` 登记 `IBuildDeferredPublication`；临时 Unity 状态恢复
后，Runner 再统一发布或回滚已登记的发布项。

### 构建前的配置检查

Preflight 会检查本次食谱选中的配置，发现问题就不开始构建：

- 部署组 ID、YooAsset 包名在本次构建里重复。
- 能力门引用的能力 ID 不在构建请求能提供的范围内（当前只有 `cheat`），写错的 ID 永远匹配不上。
- DLL 输出目录没设置、不在 `Assets/` 下、与其他组相同，或与 AOT 输出目录相同。
- 热更输出组的程序集来源无法解析出 `Assets/` 或 `Packages/` 下的有效成员 asmdef。

最后一条由共享解析器按每个组引用的 `HotUpdateAssemblySource` 执行。路径缺失或
非持久 asmdef、条目重复、JSON 无效、名称为空、成员为 Editor-only 或测试程序集、
引用成环都会失败。成员集合之外的引用按 AOT 常驻程序集处理，同样不得解析到
Editor-only 或测试 asmdef。

没装 HybridCLR 或 YooAsset 的项目会跳过供应商相关检查，校验器只读取食谱里选中的配置。

## 内置 Step

| Step | 职责 |
| --- | --- |
| `player` | 通过 `BuildPipeline.BuildPlayer` 构建 Unity Player |
| `asset-content` | 通过 `AssetContentBuildConfiguration` 构建 Provider 内容 |
| `hot-update` | 通过 `HotUpdateBuildConfiguration` 构建热更新程序集 |
| `atlas-pipeline` | 通过 `AtlasPipelineBuildConfiguration` 准备 Atlas 内容 |
| `data-table-validation` | 在依赖内容前运行 DataTable Pipeline 的 `check` 命令 |
| `asset-path-audit` | 拒绝 Player、CDN 或 Windows 构建主机无法安全处理的路径 |

Player Extension 按 Selection 顺序启动，并在 `BuildPlayer` 之后按相反顺序释放。

## 集成

| 集成 | Package | 文档 |
| --- | --- | --- |
| Addressables | `com.unity.addressables` | [Addressables](Editor/BuildPipeline/Integrations/Addressables/README.SCH.md) |
| CycloneGames Atlas Pipeline | `com.cyclone-games.atlas-pipeline` | [Atlas Pipeline](Editor/BuildPipeline/Integrations/AtlasPipeline/README.SCH.md) |
| DataTable Pipeline | 仓库 `DataTable/Luban` Launcher | [DataTable 校验](Editor/BuildPipeline/Integrations/DataTable/README.SCH.md) |
| YooAsset 3 | `com.tuyoogame.yooasset` `[3.0.6,4.0.0)` | [YooAsset 3](Editor/BuildPipeline/Integrations/YooAsset3/README.SCH.md) |
| HybridCLR | `com.code-philosophy.hybridclr` | [HybridCLR](Editor/BuildPipeline/Integrations/HybridCLR/README.SCH.md) |
| HybridCLR + Obfuz | HybridCLR、Obfuz、Obfuz4HybridCLR | [HybridCLR + Obfuz](Editor/BuildPipeline/Integrations/HybridCLRObfuz/README.SCH.md) |
| Obfuz Player 程序集混淆 | `com.code-philosophy.obfuz` | [Obfuz Player](Editor/BuildPipeline/Integrations/Obfuz/README.SCH.md) |
| Performance Testing 集成 | `com.unity.test-framework.performance` | [Performance Testing](Editor/BuildPipeline/Integrations/PerformanceTesting/README.SCH.md) |

需要 Package 编译期类型的可选集成由独立程序集引用和 Version Define 隔离。`atlas-pipeline` 与 Provider 无关；CycloneGames Provider 通过反射解析，因此 Package 缺失时 Step 仍然存在，仅在启用该 Provider 后报告校验错误。

## 输出与证据

默认 Player 输出：

```text
<BuildRoot>/<Platform>/<Release|Development>/<Artifact>
```

命令行运行写入：

```text
<Project>/.buildpipeline/results/<run-id>.started.json
<Project>/.buildpipeline/results/<run-id>.log
<Project>/.buildpipeline/results/<run-id>.json
```

Player 构建期间，管线还会在配置的 `Resources` 目录安装两个临时 Runtime
资产：

```text
<VersionInfo 目录>/VersionInfoData.asset
<VersionInfo 目录>/PlayerBuildMetadata.asset
```

这两个文件都由构建生成。固定文件名是保留的生成路径，不应手工创建或编辑。
进程中断留下的生成资产由 Workspace Recovery 处理，或在下次 Player 构建时
删除。

证据会上传到 CI 产物，因此 Result Manifest 里的路径字段按项目相对路径记录，自由文本诊断不带绝对路径。项目之外的路径没有可移植的相对形式，只保留稳定摘要。

退出码：

| Code | 含义 |
| --- | --- |
| `0` | 构建或恢复成功 |
| `1` | 构建失败 |
| `2` | Result Evidence 无法写入或确认 |
| `3` | 另一个构建持有 Workspace Lease |

构建失败时保留 Evidence。`started.json` 仍存在表示 Terminal Evidence 未确认。

## 恢复

持久化 Transaction Journal 与恢复状态位于 `.buildpipeline/transactions`。进程
中断可能留下待恢复状态；在下一次正常构建前，必须先完成恢复。

使用：

- **Build > Pipeline > Workspace Health**
- `-executeMethod Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine -pipelineRecoverOnly`

不要手工删除 Journal、Ownership Marker、Backup 或 Output Sidecar。Recovery 只修改所有权与持久化身份匹配的路径。

## 扩展点

| 扩展 | 接缝 |
| --- | --- |
| 新 Build Step | `IBuildStep` 与 `[BuildStepRegistration]` |
| Asset Content Provider | `AssetContentBuildConfiguration` 与 `IAssetContentBuildAdapter` |
| Hot Update Provider | `HotUpdateBuildConfiguration` 与 `IHotUpdateBuildAdapter` |
| Hot Update Player 产物校验 | `IHotUpdatePlayerBuildArtifactValidator` |
| Atlas Pipeline Provider | `AtlasPipelineBuildConfiguration` 与 `IAtlasPipelineBuildAdapter` |
| Player Build Extension | `PlayerBuildExtensionConfiguration` 与 `IPlayerBuildExtensionAdapter` |
| Provider Build Metadata | 通过 `BuildExecutionContext.RegisterBuildMetadataContribution` 提交 `BuildMetadataContribution` |
| Player 全局不变量 | `IPlayerBuildEnvironmentGuard` |
| Durable Recovery | `IBuildRecoveryParticipant` 与 `[BuildRecoveryRegistration]` |

可选 Provider 使用独立 Editor Assembly。需要 Package 类型时可以使用显式引用和 `versionDefines`；Package 可选时也可以使用反射。共享 Contract 不暴露 Vendor 类型。

### Provider Build Metadata

Build Step 或项目集成可以在 Player Step 前登记不透明元数据：

```csharp
context.RegisterBuildMetadataContribution(
    new BuildMetadataContribution(
        "project.identity",
        1,
        "{\"identity\":\"provider-owned-value\"}"));
```

`ProviderId` 使用小写 Build Identifier，并在一次构建内保持唯一。
`SchemaVersion` 必须为正数。单个 Payload 上限为 16 KiB，一次构建最多包含
16 个贡献和 64 KiB 总 Payload，冻结时按 `ProviderId` 排序。Player 冻结后
再登记贡献会失败关闭。

Payload 的验证与解析由 Provider 负责。Payload 不得包含 Secret、Token、私钥、
用户数据或绝对本机路径。Build Core 不解析 Payload，并在 Result Manifest 的
`buildMetadata.contributions` 中记录相同文本。

## 目录职责与命名

`Editor/BuildPipeline` 按职责分目录。

| 目录 | 职责 |
| --- | --- |
| `Authoring` | Build Profile 与配置资产的编辑层：Inspector、配方图、Preset 目录、路径字段 |
| `Core/Capabilities` | 能力门与 `ENABLE_CHEAT` 符号归一化 |
| `Core/Compatibility` | 集成兼容范围、资格目录、兼容证据存储 |
| `Core/Contracts` | 公共接口与数据契约，不出现 Provider 类型 |
| `Core/Discovery` | 反射发现与注册表：Step、Preflight Provisioner、Adapter |
| `Core/Execution` | 请求构造、构建节点选择、命令行解析、Runner |
| `Core/Policies` | 无状态判定与路径规则，测试里可以直接构造 |
| `Core/Recovery` | 工作区恢复服务与恢复参与方 |
| `Core/Results` | Result Manifest、证据会话、脱敏策略 |
| `Core/State` | Unity 项目设置的临时状态守卫 |
| `Core/Transactions` | 发布屏障、全局状态事务、输出事务 |
| `Core/Validation` | 跨资产的 Preflight 校验与路径审计计划 |
| `EntryPoints` | 命令行与菜单入口 |
| `Integrations` | 可选 Provider 集成，每个集成一个程序集 |
| `Presentation` | 编辑器窗口与可序列化字段镜像 |
| `Steps` | `IBuildStep` 实现 |
| `Tests/Editor` | 模块测试，程序集 `Build.Pipeline.Tests.Editor` |

类型名的后缀说明它被谁发现、被谁调用：

| 后缀 | 含义 | 发现方式 |
| --- | --- | --- |
| `*Step` | `IBuildStep` 实现 | `[BuildStepRegistration]`，由 `BuildPipelineRegistry` 收集 |
| `*Validator` | 实现 `IBuildPreflightProvisioner` 的 Preflight 校验器 | TypeCache 反射，按 `ProvisionerId` 去重 |
| `*Provisioner` | 集成内部的 Preflight 校验，接口同上 | 同上 |
| `*Policy` | 无状态判定或路径规则 | 直接调用 |
| `*Registry` | 反射结果或候选集合的查找表 | 在 `Discovery` 里构造 |
| `*Transaction` | 需要恢复的持久化状态变更 | Runner 串行调用 |
| `*Scope` | `IDisposable` 的状态边界，离开 `using` 即还原 | 直接 `using` |

Preflight 错误写成 `<owner>: <problem>. <action>`。owner 指明出错的资产或构建节点（例如 `Hot-update invocation 'hot-update' package 'base'`），problem 说明违反哪条约定，action 说明改哪里。

## 应用版本、内容基线版本与内容包版本

本文中的 `ContentVersion` 指内容基线版本，`PackageVersion` 指内容包版本。

Build Profile 保存两个版本字段：

| 字段 | 用途 |
| --- | --- |
| `Application Version` | 应用版本，格式为 `major.minor.patch`，写入 `PlayerSettings.bundleVersion` |
| `Application Display Version` | 对外展示版本，用于游戏 UI、商店页和支持报告；留空时沿用应用版本 |

`Application Display Version` 不修改应用版本。构建管线原样保存该字段，
既不解析，也不与其他版本字段拼接。展示格式由项目发布规则定义。

构建管线另外解析构建号和内容版本：

```text
BuildNumber = CI 构建号或检测到的源码修订号
ContentVersion = CI 分配的资源版本（-pipelineContentVersion）
PackageVersion = 默认继承 ContentVersion
```

Batch 模式与 Release 构建必须显式传入 `-pipelineContentVersion`。资源版本由
CI 按不可变规则分配（例如 `res-<major>.<minor>.<build>`）；构建管线不再根据
Git 提交数或其他版本控制系统修订号推导 `ContentVersion`。检测到的 VCS
Provider、修订号、分支、提交数与提交日期作为源码元数据记录在结果清单的
`effectiveIdentity` 与 `VersionInfoData` 的 `source*` 字段中，不再充当资源版本。

非 Batch 的本地迭代构建（`Development`、`LocalReleasePreview`、
`LocalUpdatePreview`）使用保留哨兵号 `9000001`、`9000002`、`9000003`。
显式传入 `-pipelineContentVersion` 时优先于哨兵号，但本地哨兵版本绝不可发布。

Batch/Release 构建始终解析为 `BuildIdentityOrigin.ExplicitOverride`；退役的
`VersionControl` 来源无法再构造，终态 Result Manifest 的 `identityOrigin` 序列化值
会校验失败并 fail-closed。

例如 CI 资源版本为 `res-1.0.42`：

```text
ContentVersion: res-1.0.42
PackageVersion: res-1.0.42
```

构建管线不会自动拼接这些版本字段。某个内容包需要独立维护版本号时，
可以在该内容包的配置中覆盖 `PackageVersion`：

```text
BasePackage:      PackageVersion = <run-content-version>
EventPackage:     PackageVersion = <package-owned-version>
CharacterPackage: PackageVersion = <another-package-owned-version>
```

项目发布规则可以将某个内容包的覆盖值设为 `0.1.0.42-abcdef12`。构建管线
原样保存该配置值，不会根据应用版本、内容基线版本和源码修订号自动拼接。

YooAsset 在 `YooAssetPackageProfile` 中保存每个内容包的覆盖值。Addressables
在 `AddressablesBuildConfiguration` 中保存一个覆盖值。覆盖值为空时继承
当前构建的 `ContentVersion`。覆盖值必须能作为可移植路径段，只允许 ASCII
字母、数字、`.`、`_` 和 `-`，首尾必须是字母或数字。

`VersionInfoData.packageVersion` 记录当前构建的默认内容包版本。构建结果清单
分别记录每个内容包实际使用的名称和版本。HybridCLR 发布基线不包含内容包
版本，因为内容包命名不影响 AOT 兼容性。

同一次发布多次构建时，即使 CI 构建号不同，`ContentVersion` 可以相同；但同一
`ContentVersion` 绝不能对应不同字节或不同 Player 身份。版本控制元数据不可用，
但通过命令行提供源码值时，也必须提供 `-pipelineContentVersion`。

构建管线默认不会覆盖已存在的内容包版本。只有明确需要替换时，才使用
`-pipelineReplaceExactVersion`。

## 命令行参数

| 参数 | 约定 |
| --- | --- |
| `-buildTarget` | `Win64`、`OSXUniversal`、`Linux64`、`Android`、`iOS` 或 `WebGL` |
| `-pipelineProfile` | `Assets/.../*.asset` 持久化 Profile |
| `-pipelineScriptingBackend` | `Mono2x` 或 `IL2CPP` |
| `-pipelineOutput` | 显式产物路径 |
| `-pipelineOutputRoot` | Build Root Override |
| `-pipelineVersion` | `major.minor.patch` |
| `-pipelineVersionInfo` | 临时 VersionInfo Asset 路径 |
| `-pipelineBuildNumber` | 原生应用构建号与 CI 构建号 |
| `-pipelineContentVersion` | CI 分配的不可变资源版本（Batch/Release 必填） |
| `-pipelineSourceProvider` | 显式 Source Provider |
| `-pipelineSourceRevision` | 显式 Source Revision |
| `-pipelineSourceBranch` | 显式 Source Branch |
| `-pipelineCiProvider` | CI Provider 名称 |
| `-pipelineCiRunId` | CI 构建 ID |
| `-pipelineSelect` | 向 Focused Selection 添加构建节点 ID |
| `-pipelineRecipe` | 以 `<id>=<step-type>` 定义构建节点 |
| `-pipelineStepConfig` | 覆盖构建节点 Configuration |
| `-pipelineStepIncrementality` | 覆盖为 `Clean` 或 `Incremental` |
| `-pipelineStepDependency` | 添加 `Required` 或 `IfSelected` 依赖 |
| `-pipelineDevelopment` | 启用 Development Player 选项 |
| `-pipelineExportAndroidProject` | 导出 Android Gradle Project |
| `-pipelineEnableCheat` | 本次构建请求 `ENABLE_CHEAT` |
| `-pipelineDisableCheat` | 本次构建不使用 `ENABLE_CHEAT` |
| `-pipelineAllowExternalOutput` | 允许经过验证的外部输出 |
| `-pipelineRecoverOnly` | 不执行正常构建，仅运行 Recovery |
| `-pipelineReplaceExactVersion` | 允许替换已存在的内容包版本 |

未知 `-pipeline*` 参数、不可重复参数重复出现、缺失值或冲突参数都会使解析失败。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| `SAVE REQUIRED` | 保存 Profile 和选中的配置资产 |
| Provider 不可用 | 安装兼容 Package 和 Editor 集成 |
| 缺少 Configuration | 创建并分配所需的强类型资产 |
| 缺少 Dependency | 修复 `Required` Edge 或启用依赖 |
| Dependency Cycle | 删除或重定向 Edge |
| Exit `3` | 等待当前构建结束，或检查 Workspace Health；不要删除活跃 Lease |
| `Recovery Required` | 执行 Token-bound Recovery |
| Output Ownership 不匹配 | 使用新的输出根；不要接管未知文件 |
| Incremental 被拒绝 | 执行 `Clean` 并恢复匹配的 Provider Evidence |
| Exit `2` | 保留 Evidence，修复磁盘、权限或容量问题后重试 |

## 文档索引

- [配置资产](CONFIGURATION.SCH.md)
- [CI 命令与产物 Profile](CI.SCH.md)
- [集成兼容](COMPATIBILITY.SCH.md)
- [Addressables](Editor/BuildPipeline/Integrations/Addressables/README.SCH.md)
- [Atlas Pipeline](Editor/BuildPipeline/Integrations/AtlasPipeline/README.SCH.md)
- [DataTable 校验](Editor/BuildPipeline/Integrations/DataTable/README.SCH.md)
- [YooAsset 3](Editor/BuildPipeline/Integrations/YooAsset3/README.SCH.md)
- [HybridCLR](Editor/BuildPipeline/Integrations/HybridCLR/README.SCH.md)
- [HybridCLR + Obfuz](Editor/BuildPipeline/Integrations/HybridCLRObfuz/README.SCH.md)
- [Obfuz Player](Editor/BuildPipeline/Integrations/Obfuz/README.SCH.md)
- [Performance Testing](Editor/BuildPipeline/Integrations/PerformanceTesting/README.SCH.md)
