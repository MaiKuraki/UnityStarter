# 配置资产

[English](CONFIGURATION.md) | 简体中文

Build 配置资产是 Build Profile 引用的持久化 `ScriptableObject`。Build Profile
拥有构建定义；每个构建节点拥有由 Step 或 Provider 声明的一份强类型配置。

## 所有权

| 层级 | Owner | 数据 |
| --- | --- | --- |
| Build Profile | `BuildProfile` | 产品身份、Scene、构建定义、Incrementality |
| Step 配置 | `BuildRecipeInvocation.configuration` | Step 或 Provider 设置 |
| Player Extension Selection | `PlayerBuildExtensionSelection` | 有序 Extension Marker |
| Vendor Settings | `ProjectSettings` 或 Provider 自有资产 | 算法、Key、Package Rule、平台设置 |

配置资产保存选择与策略。Vendor Secret 和大规模规则仍由 Vendor-owned Settings 管理。

## Create 菜单

| 菜单 | 类型 | 默认资产名 |
| --- | --- | --- |
| `CycloneGames/Build/Build Profile` | `BuildProfile` | `BuildProfile` |
| `CycloneGames/Build/Content/Addressables` | `AddressablesBuildConfiguration` | `AddressablesBuildConfiguration` |
| `CycloneGames/Build/Content/YooAsset` | `YooAssetBuildConfiguration` | `YooAssetBuildConfiguration` |
| `CycloneGames/Build/Hot Update/HybridCLR` | `HybridCLRBuildConfiguration` | `HybridCLRBuildConfiguration` |
| `CycloneGames/Build/Hot Update/HybridCLR + Obfuz` | `HybridCLRObfuzBuildConfiguration` | `HybridCLRObfuzBuildConfiguration` |
| `CycloneGames/Build/Atlas/CycloneGames Atlas Pipeline` | `CycloneGamesAtlasPipelineBuildConfiguration` | `CycloneGamesAtlasPipelineBuildConfiguration` |
| `CycloneGames/Build/Obfuz/Build Policy` | `ObfuzBuildPolicy` | `ObfuzBuildPolicy` |
| `CycloneGames/Build/Obfuz/Provisioning Profile` | `ObfuzProvisioningProfile` | `ObfuzProvisioningProfile` |
| `CycloneGames/Build/Validation/Asset Path Audit` | `AssetPathAuditConfiguration` | `AssetPathAuditConfiguration` |
| `CycloneGames/Build/Validation/Data Table` | `DataTableValidationConfiguration` | `DataTableValidationConfiguration` |
| `CycloneGames/Build/Player Extensions/Selection` | `PlayerBuildExtensionSelection` | `PlayerBuildExtensionSelection` |
`VersionInfoData` 与 `PlayerBuildMetadataData` 都没有 Create 菜单。它们由
Player 构建生成；前者在构建后恢复原资产状态，后者在构建后删除。两种类型都
不应作为配置资产手工创建。

已有 `VersionInfoData` 仍可作为 Profile 的兼容目标。选中后 Profile 保存其
资产路径，并在构建前后保留其字节和 `.meta`；生成资产不会复制它的序列化字段。

`BuildProfile` 是分配构建定义前的中性文件名。实例保存前应改名：单一起始
Profile 使用 `Player.asset`；存在多套环境时使用 `<Environment>_<BuildGoal>`，
例如 `Development_FullPlayer.asset` 或 `Release_UpdateBundle.asset`。目标平台保留在
`-buildTarget` 中。

先创建 Build Profile。它是产品身份和构建定义的根资产。Step 配置资产只有被该
Profile 中的构建节点引用后，才会参与构建。

## 从构建节点创建

### 不带 Extension 的 Player

`player` Configuration 留空。空配置会构建不带 Extension Adapter 的正常 Player。

### 必需的 Step 配置

1. 选择已启用的 `asset-content`、`hot-update` 或自定义构建节点。
2. 点击构建节点卡片上的 **Create**。
3. 声明类型为 abstract 时，选择具体 Provider。
4. 将资产保存到 `Assets/` 下。

资产创建、验证和构建节点引用写入在同一次操作中完成。

### Player Extension Selection

1. 在 `player` 构建节点点击 **Add optional**。
2. 创建或选择 `PlayerBuildExtensionSelection`。
3. 在 **Ordered Player Extensions** 中添加 Provider Marker。
4. 保存 Profile、Selection、Marker 和 Vendor Settings。

Extension Adapter 按 Selection 顺序启动，并在 `BuildPlayer` 后按相反顺序释放。

### 可选 DataTable 校验

1. 添加 `data-table-validation` 构建节点。
2. 默认 Launcher 或 Profile 不符合项目布局时，创建
   `DataTableValidationConfiguration`。
3. 添加从 `asset-content` 到校验构建节点的 `Required` Dependency。
4. 保存 Profile 与 Configuration。

Configuration 留空时使用 Step 默认值。默认值、Launcher 解析与失败处理见
[DataTable 校验](Editor/BuildPipeline/Integrations/DataTable/README.SCH.md)。

## 生成的 Player Metadata

`VersionInfoData` 保存显示信息、内容/包版本以及从 `BuildVersionContext` 投影的
完整构建/源码溯源（仅一套 `source*` 字段）。Provider Payload 与机器身份不写入
它的序列化字段。Player Step 会在同一目录生成：

```text
<VersionInfo 目录>/PlayerBuildMetadata.asset
```

生成资产包含通用 Envelope 字段 `schemaVersion`、`buildInstanceId`、
`buildNumber`、`target`、`scriptingBackend`、`unityVersion` 和
`transientGenerated`，并包含有序的 `contributions` 数组。每个 Contribution
包含 `providerId`、`schemaVersion` 与不透明 `payload`。

Build Step 通过 `BuildExecutionContext.RegisterBuildMetadataContribution`
登记贡献。Player Requirement 会在安装两个 Runtime 资产前冻结集合，晚到贡献
会使构建失败。同一组冻结条目写入 Result Manifest 的 `buildMetadata`。

固定文件名 `PlayerBuildMetadata.asset` 是保留的生成路径。中断构建留下
`transientGenerated` 资产时，下一次 Player 构建会替换它；同一路径存在不兼容
的手工资产时，构建失败关闭。

## Asset Factory 契约

`BuildConfigurationAssetFactory` 会验证：

- 类型继承 `ScriptableObject`。
- 类型具体且可构造。
- 类型是同名 `.cs` 文件的主类。
- 保存后的资产包含可解析的 `m_Script` GUID。
- 目标路径是 `Assets/` 下的项目相对路径。
- 目标目录存在且没有同名资产。
- 验证或赋值失败时删除刚创建的资产。

## Inspector 契约

最具体的 `[CustomEditor]` 负责布局。开放 Provider 基类使用 fallback Editor，
第三方配置可以不修改 Build Package 直接编辑。

| Contract | Inspector |
| --- | --- |
| `HotUpdateBuildConfiguration` | Provider 通用 fallback |
| `AssetContentBuildConfiguration` | Provider 通用 fallback |
| `AtlasPipelineBuildConfiguration` | Provider 通用 fallback |
| `PlayerBuildExtensionConfiguration` | Marker 共享 Inspector |
| `YooAssetCryptographyConfiguration` | Cryptography 通用 fallback |
| `HybridCLRBuildConfiguration` | 专用 Inspector 与 Provider-Specific Fields |
| `CycloneGamesAtlasPipelineBuildConfiguration` | Atlas 模式、Package API 状态、项目资产与处理说明 |
| `DataTableValidationConfiguration` | Launcher 解析、Profile、Timeout 与校验状态 |

专用 Editor 声明自己负责的字段；`BuildInspectorSerializedFields` 再从当前具体类型中发现其余可见 Serialized Field 并只绘制一次，包括父类与子类 `[SerializeField]`。`[HideInInspector]` 与 `m_Script` 会被排除。

Sealed 配置不参与子类 fallback。封闭运行时 Contract 应保持 sealed。

## 配置资产引用检查

打开：

```text
Build > Pipeline > Configuration Assets
```

| 状态 | 含义 |
| --- | --- |
| `ROOT` | Build Profile |
| `WIRED` | 至少被一个 Profile 引用 |
| `ORPHAN` | 没有 Profile 引用 |
| `BROKEN` | `MonoScript` 引用缺失或无效 |

每个配置资产的 Inspector 也显示相同的所有权信息。

## 新增配置类型

```csharp
[BuildConfigurationAuthoring(
    BuildConfigurationRole.StepConfiguration,
    OwnerStepTypeId = "my-step",
    Purpose = "Configures the my-step invocation.",
    WiringHint = "Assign to an enabled my-step invocation.")]
[CreateAssetMenu(
    menuName = "CycloneGames/Build/Validation/My Step",
    fileName = "MyStepConfiguration")]
public sealed class MyStepConfiguration : ScriptableObject
{
    [SerializeField] private string profile = "default";
}
```

要求：

1. 类名与 `.cs` 文件名一致。
2. Step Registration 接受该配置类型。
3. Step 通过 `GetConfiguration<T>()` 读取配置。
4. 配置缺失或无效时，在 Unity 状态修改前由 Preflight 拒绝。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| `Configuration is required` | 创建并分配声明的类型 |
| Type mismatch | 替换为 Provider 对应的配置类型 |
| `BROKEN` | 修正类名与文件名后重建资产 |
| `ORPHAN` | 分配给目标构建节点或删除 |
| 保存路径被拒绝 | 使用 `Assets/` 下已存在的项目相对目录 |
| Player Extension 不可用 | 安装 Package 并等待 Editor Adapter 编译 |
