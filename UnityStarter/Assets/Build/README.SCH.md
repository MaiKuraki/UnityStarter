# Build 构建管线

[English](README.md)

`Assets/Build` 是只运行在 Unity Editor 中的构建管线，用于 Player、资源内容、热更新程序集和可选 Provider 集成。一份已保存的 `BuildData` Profile 同时驱动 Inspector、命令行和 CI：管线在修改 Unity 状态前完成验证，按依赖顺序执行选中的 Invocation，通过统一发布屏障提交产物，并写入终态证据。

当前项目使用 Unity `2022.3.62f3`。Package 版本以 `Packages/manifest.json` 和 `Packages/packages-lock.json` 为准，不应把这里的版本复制到其他项目。

## 快速开始

### 1. 准备项目

1. 使用 `ProjectSettings/ProjectVersion.txt` 中的 Unity 版本打开项目。
2. 安装目标平台模块。
3. 只安装当前 Recipe 需要的可选集成。
4. 将 Unity 切换到目标平台。管线只验证 Active Target，不会在 transaction 内切换平台。
5. 保存 Vendor Settings，并将 Build Profile 纳入版本控制。
6. Release 和 CI 构建使用干净的 Git worktree。

### 2. 创建 Profile

选择：

```text
Assets/Create/CycloneGames/Build/Profiles/Build Profile
```

保存到 `Assets/` 下，例如：

```text
Assets/Settings/Build/WindowsRelease.asset
```

CI 使用的 Profile 必须是持久化 main asset，不能位于 `Packages/`，也不能只在运行时创建。

### 3. 配置 Profile

Player 构建的必要字段：

| 字段 | 约定 |
| --- | --- |
| `Launch Scene` | Player 的第一个 Scene |
| `Application Version` | 三段数字版本，例如 `1.2.3` |
| `Output Base Directory` | 项目相对 Build Root，默认 `Build` |
| `Company Name` | 非空产品身份 |
| `Product Name` | 可移植的产物名称 |
| `Application Identifier` | 点分隔的 Application Identifier |
| `Runtime Version Info` | `Assets/.../Resources/` 下的临时 `VersionInfoData` 路径 |

`Source Cleanliness Policy` 只放宽本地 Development 构建；Batch Mode 和 Qualified Release 始终要求源码干净。

`Cheat Build Mode` 控制单次构建的 `ENABLE_CHEAT` define。当前 HybridCLR Provider 拒绝在 Player 构建中启用该 define；Cheat 内容组仍由对应的 Capability Gate 控制。

### 4. 选择 Recipe

Quick Setup 提供常用 Invocation 组合：

| Preset | 输出 |
| --- | --- |
| `Player Only` | Player |
| `Player + Content` | Content，然后 Player |
| `Full Player` | Hot Update、Content，然后 Player |
| `Content Only` | Content |
| `Content + Hot Update` | Hot Update，然后 Content |
| `Hot Update Only` | Hot Update |

`Build Steps & Routing` 是唯一的 Invocation 编辑入口，用于分配配置，并处理自定义 Step Type、多个 Provider 实例或非标准依赖。

### 5. 分配 Step 配置

| Step | Configuration | 必需 |
| --- | --- | --- |
| `player` | `PlayerBuildExtensionSelection` | 否 |
| `asset-content` | `AssetContentBuildConfiguration` 子类 | 是 |
| `hot-update` | `HotUpdateBuildConfiguration` 子类 | 是 |
| `asset-path-audit` | `AssetPathAuditConfiguration` | 否 |

从所属 Invocation 卡片创建配置资产，资产引用与配置一起提交。创建规则、Inspector 行为和验证见 [CONFIGURATION.SCH.md](CONFIGURATION.SCH.md)。

### 6. 运行

Inspector 操作：

- **Run Saved Recipe / Distributable**：包含 `Qualified Release` 与平台导出操作。
- **Run Saved Recipe / Local Validation**：包含 `Development` 与 `Local Release Preview`。
- **Focused Builds**：默认折叠，运行有界输出且不修改 Profile。
- **Exact Invocation**：展开 `Required` 闭包，`If Selected` 依赖仍保持可选。

未保存的 Profile 或配置资产会阻止所有构建操作，应先保存这些 Authoring 资产。

命令行入口：

```bat
"<Unity.exe>" ^
  -batchmode -nographics ^
  -projectPath "<UnityProject>" ^
  -executeMethod Build.Pipeline.Editor.BuildEntryPoints.RunCommandLine ^
  -buildTarget Win64 ^
  -pipelineProfile Assets/Settings/Build/WindowsRelease.asset ^
  -pipelineScriptingBackend IL2CPP ^
  -pipelineBuildNumber 1001 ^
  -pipelineCiProvider TeamCity ^
  -pipelineCiRunId "%teamcity.build.id%" ^
  -logFile "<Repository>\artifacts\unity-editor.log"
```

`-buildTarget` 同时是 Unity 启动目标和管线目标。Entry Point 负责进程退出码，不需要附加 `-quit`。

### Standalone 输出

Standalone Player 构建期间会临时关闭 Unity 的 **Create Visual Studio Solution**，构建后恢复原值。如果声明的可执行文件或输出文件夹没有生成，发布阶段会失败。

CI Artifact Rule 只应发布最终 Player 输出。如果输出文件数超过 Server 的 Artifact 数量限制，应把输出目录发布为单个压缩包，而不是逐个发布文件。

## 核心模型

### Invocation

| 字段 | 含义 |
| --- | --- |
| `Enabled` | 是否属于 Saved Recipe |
| `Invocation ID` | 依赖、CI、状态路径和证据使用的稳定 ID |
| `Step Type` | 已注册的 Step 实现 |
| `Configuration` | 可选或必需的持久化 `ScriptableObject` |
| `Incrementality` | `Clean` 或 `Incremental` |
| `Dependencies` | Producer 到 Consumer 的有向边 |

Invocation ID 不区分大小写且必须唯一，只允许小写 ASCII 字母、数字、`.`、`_`、`-`。

### 依赖

| 模式 | Focused Selection | Saved Selection | 目标缺失 |
| --- | --- | --- | --- |
| `Required` | 加入依赖及其 `Required` 闭包 | 依赖必须启用 | 验证失败 |
| `IfSelected` | 不增加成员 | 双方都选中时只负责排序 | 忽略 |

列表位置只表示 Authoring 顺序，实际顺序由依赖边和稳定拓扑排序决定。

```mermaid
flowchart LR
    H["hot-update"] -->|"IfSelected"| C["asset-content"]
    H -->|"IfSelected"| P["player"]
    C -->|"IfSelected"| P
```

多条 Edge 可以指向同一个 Invocation，但该 Invocation 只执行一次。

## 执行模型

```mermaid
flowchart LR
    A["BuildData"] --> B["Selection 与 BuildRequest"]
    B --> C["Preflight"]
    C --> D["Compiled DAG"]
    D --> E["事务型 Steps"]
    E --> F["Publication Barrier"]
    F --> G["Terminal Evidence"]
```

Runner 依次执行：

1. 解析 Profile、Invocation Selection、Override 和不可变 BuildRequest。
2. 获取项目 Lease，并检查 Workspace Recovery 状态。
3. 捕获源码与 Authoring Provenance。
4. 编译并验证依赖图。
5. 只安装选中 Step 需要的临时 Unity 状态。
6. 串行执行 applicable Invocation。
7. 恢复临时 Unity 状态。
8. 通过一个统一决策提交或回滚 Deferred Publication。
9. 写入并验证 Terminal Result Manifest。

执行必须串行，因为 Unity Settings、`AssetDatabase`、PlayerSettings 和多数 Provider API 都属于进程级或 Editor 线程状态。平台和 Profile 矩阵应在独立 Unity Workspace 中并行。

## 内置 Step

| Step | 职责 |
| --- | --- |
| `player` | 通过 `BuildPipeline.BuildPlayer` 构建 Unity Player |
| `asset-content` | 通过 `AssetContentBuildConfiguration` 构建 Provider 内容 |
| `hot-update` | 通过 `HotUpdateBuildConfiguration` 构建热更新程序集 |
| `atlas-pipeline` | 通过 `AtlasPipelineBuildConfiguration` 准备 Atlas 内容 |
| `asset-path-audit` | 拒绝 Player、CDN 或 Windows 构建主机无法安全处理的路径 |

Player Extension 按 Selection 顺序启动，并在 `BuildPlayer` 之后按相反顺序释放。

## 集成

| 集成 | Package | 文档 |
| --- | --- | --- |
| Addressables | `com.unity.addressables` | [Addressables](Editor/BuildPipeline/Integrations/Addressables/README.SCH.md) |
| CycloneGames Atlas Pipeline | `com.cyclone-games.atlas-pipeline` | [Atlas Pipeline](Editor/BuildPipeline/Integrations/AtlasPipeline/README.SCH.md) |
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

退出码：

| Code | 含义 |
| --- | --- |
| `0` | 构建或恢复成功 |
| `1` | 构建失败 |
| `2` | Result Evidence 无法写入或确认 |
| `3` | 另一个构建持有 Workspace Lease |

构建失败时保留 Evidence。`started.json` 仍存在表示 Terminal Evidence 未确认。

## 恢复

Pending Transaction 状态位于 `.buildpipeline/transactions`。进程中断会留下待恢复状态，下一次正常构建会失败，直到完成恢复。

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
| Player 全局不变量 | `IPlayerBuildEnvironmentGuard` |
| Durable Recovery | `IBuildRecoveryParticipant` 与 `[BuildRecoveryRegistration]` |

可选 Provider 使用独立 Editor Assembly。需要 Package 类型时可以使用显式引用和 `versionDefines`；Package 可选时也可以使用反射。核心 Contract 不暴露 Vendor 类型。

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
| `-pipelineBuildNumber` | Native Build Number |
| `-pipelineSourceProvider` | 显式 Source Provider |
| `-pipelineSourceRevision` | 显式 Source Revision |
| `-pipelineSourceBranch` | 显式 Source Branch |
| `-pipelineCiProvider` | CI Provider 名称 |
| `-pipelineCiRunId` | CI Run ID |
| `-pipelineSelect` | 向 Focused Selection 添加 Invocation ID |
| `-pipelineRecipe` | 以 `<id>=<step-type>` 定义 Invocation |
| `-pipelineStepConfig` | 覆盖 Invocation Configuration |
| `-pipelineStepIncrementality` | 覆盖为 `Clean` 或 `Incremental` |
| `-pipelineStepDependency` | 添加 `Required` 或 `IfSelected` 依赖 |
| `-pipelineDevelopment` | 启用 Development Player 选项 |
| `-pipelineExportAndroidProject` | 导出 Android Gradle Project |
| `-pipelineEnableCheat` | 启用单次构建的 `ENABLE_CHEAT` |
| `-pipelineDisableCheat` | 禁用单次构建的 `ENABLE_CHEAT` |
| `-pipelineAllowExternalOutput` | 允许经过验证的外部输出 |
| `-pipelineRecoverOnly` | 不执行正常构建，仅运行 Recovery |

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
- [YooAsset 3](Editor/BuildPipeline/Integrations/YooAsset3/README.SCH.md)
- [HybridCLR](Editor/BuildPipeline/Integrations/HybridCLR/README.SCH.md)
- [HybridCLR + Obfuz](Editor/BuildPipeline/Integrations/HybridCLRObfuz/README.SCH.md)
- [Obfuz Player](Editor/BuildPipeline/Integrations/Obfuz/README.SCH.md)
- [Performance Testing](Editor/BuildPipeline/Integrations/PerformanceTesting/README.SCH.md)
