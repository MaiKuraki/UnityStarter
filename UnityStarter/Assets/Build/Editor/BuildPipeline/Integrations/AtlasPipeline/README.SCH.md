# CycloneGames Atlas Pipeline Provider

Build 模块提供与 Provider 无关的 `atlas-pipeline` Step。本集成通过
`CycloneGamesAtlasPipelineBuildConfiguration` 为该 Step 注册 CycloneGames
Provider。

Build 程序集不引用 `CycloneGames.AtlasPipeline.Editor`。Provider Adapter
通过反射解析已安装 Package 的公开 API。

## 处理模式

| 模式 | 行为 |
| --- | --- |
| `Disabled` | 不解析 Provider，不执行校验，也不生成文件。 |
| `ValidateOnly` | 校验 Provider 配置和 Manifest 漂移，不写入文件。 |
| `Generate` | 校验已提交的 Manifest，然后为后续依赖 Step 生成 Atlas。 |

`Generate` 会拒绝过期 Manifest。资源或规则变更后，先本地生成 Atlas，再提交项目
`AtlasPipelineSettings` 资产中配置的 Manifest。

## 构建依赖

通过以下菜单创建 `CycloneGamesAtlasPipelineBuildConfiguration`：

```text
Assets/Create/CycloneGames/Build/Atlas/CycloneGames Atlas Pipeline
```

将其分配给 `atlas-pipeline` Invocation。Provider 由配置资产类型确定，
Build Recipe 不保存单独的 Provider 字段。

Atlas 输出由 YooAsset 或 Addressables 收集时，让对应的 `asset-content`
Invocation 依赖 Atlas Invocation：

```text
atlas -> asset-content -> player
```

Atlas 直接烘入 Player 时，让 Player Invocation 依赖 Atlas。依赖按
Invocation ID 连接，因此多内容包项目可按 Invocation 指定顺序。

通用 `atlas-pipeline` Step 支持多个 Invocation。项目通过不同 Provider 准备
独立 Atlas 分组时，使用不同的配置资产和 Invocation ID。

CycloneGames Provider 维护一份项目级 Manifest，因此每次构建只允许一个启用的
CycloneGames Invocation。存在第二个启用 Invocation 时，预检会直接报错。

## 项目资产

CycloneGames Provider 使用以下项目路径。下表中的是默认值；设置资产可以位于
`Assets/` 下任意目录，`Manifest Path` 与 `Default Rule Folder` 在设置资产中选择。
路径同时保存 GUID 与项目相对路径，并且必须位于 `Assets/` 下。

```text
设置资产：Assets/ 下任意路径（默认：Assets/Editor/AtlasPipeline/AtlasPipelineSettings.asset）
Manifest：Manifest Path（默认：Assets/Editor/AtlasPipeline/AtlasPipelineManifest.txt）
规则：Assets/ 下任意路径（默认新建目录：Assets/Editor/AtlasPipeline/AtlasRules）
```

设置资产、Manifest 与规则资产都应提交。Provider 根据 `Output Atlas Folder`
解析生成目录，生成的 Atlas 目录应加入 Git 忽略。

设置、规则资产和 Manifest 只供编辑器使用，应放在 `Editor` 目录下。默认根目录是
`Assets/Editor/AtlasPipeline`。

Build 集成不复制规则或 Packing 设置。Editor Window、Import Processor、
校验和 Build Adapter 共用同一份 Provider 配置。

## 分发策略

Atlas 纹理只能有一个归属：

| 分发方式 | Atlas 设置 | 内容 Provider |
| --- | --- | --- |
| 烘入 Player | 启用 `Include In Build` | 不收集 Atlas 输出目录 |
| 由 YooAsset 或 Addressables 分发 | 禁用 `Include In Build` | 收集 Atlas 输出目录 |

启用 `Include In Build` 时再收集输出目录，会使同一批纹理同时进入 Player 和
内容 Bundle。

## Provider 扩展

其他项目可以在不修改 Build 核心的情况下接入自有 Atlas 实现。在 Editor
程序集中实现 Provider 契约：

```csharp
[AtlasPipelineProviderAuthoring("studio-atlas", "Studio Atlas")]
public sealed class StudioAtlasBuildConfiguration :
    AtlasPipelineBuildConfiguration
{
    public override string ProviderId => "studio-atlas";
}

[AtlasPipelineAdapterRegistration(
    "studio-atlas",
    typeof(StudioAtlasBuildConfiguration))]
public sealed class StudioAtlasBuildAdapter : IAtlasPipelineBuildAdapter
{
    public string ProviderId => "studio-atlas";
    public Type ConfigurationType => typeof(StudioAtlasBuildConfiguration);

    public BuildStepRequirements GetRequirements(
        AtlasPipelineBuildRequest request) => BuildStepRequirements.None;

    public IReadOnlyList<string> Validate(AtlasPipelineBuildRequest request) =>
        Array.Empty<string>();

    public void Execute(AtlasPipelineBuildRequest request)
    {
        // 调用项目自己的 Atlas 工具。
    }
}
```

`AtlasPipelineProviderAuthoring` 应标记具体配置类型，而不是抽象基类。配置
类型和 Adapter 应位于 Editor-only 程序集；Adapter 所在程序集必须引用配置
类型所在程序集。通过 Package 类型控制 BuildData 配置界面可用性时，设置
`RequiredEditorTypeNames`。

Provider 会写入互斥的绝对输出路径时，还可以实现
`IAtlasPipelineBuildOutputClaimProvider`。

## 反射契约

CycloneGames Adapter 解析以下类型：

```text
CycloneGames.AtlasPipeline.AtlasPipeline
```

需要的公开成员：

```text
ValidateForBuild(bool, ICollection<string>)
ValidateManifestDrift()
RunForBuild(bool)
SettingsAssetPath
ManifestPath
```

反射契约在当前 Domain 内缓存。Package 缺失或签名不兼容时，仅在 Provider
启用后产生校验错误；`Disabled` 保持无操作。
