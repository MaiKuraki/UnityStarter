# 配置资产

[English](CONFIGURATION.md)

配置资产是 `Assets/` 下持久化的 `ScriptableObject` 主资产。`BuildData` Profile 通过序列化引用选中它们，Inspector、Batch Mode 入口与 Runner 读取同一份引用，不存在独立的 CI 配置格式。

本文说明所有权模型、三条创作路径、创建规则、验证与故障排查。Recipe 与 Runner 模型见 [README.SCH.md](README.SCH.md)。

## 目录

- [1. 所有权模型](#1-所有权模型)
- [2. 路径 A：不带配置的 Profile](#2-路径-a不带配置的-profile)
- [3. 路径 B：必需的 Step 配置](#3-路径-b必需的-step-配置)
- [4. 路径 C：Player Extension](#4-路径-cplayer-extension)
- [5. 创建规则](#5-创建规则)
- [6. 验证接线](#6-验证接线)
- [7. 新增配置类型](#7-新增配置类型)
- [8. 故障排查](#8-故障排查)

## 1. 所有权模型

| 层级 | 声明位置 | 持有内容 | Role |
| --- | --- | --- | --- |
| Profile | `BuildData` | `recipeInvocations` | `Profile` |
| Invocation 配置 | `recipeInvocations[i].configuration` | Provider 或 Step 参数 | `StepConfiguration` |
| Player Extension 容器 | 分配给 `player` 的 `PlayerBuildConfiguration` | 有序 `extensions` 数组 | `PlayerExtension` |
| Provider 标记 | `extensions[i]` | Provider ID，无可调字段 | `PlayerExtension` |
| Vendor 设置 | 外部，例如 `ProjectSettings/*.asset` | Vendor 参数 | 不在资产图内 |

Profile 通过 `recipeInvocations[i].configuration` 找到配置，`PlayerBuildConfiguration` 通过有序 `extensions` 列表找到标记。标记只选中 Provider，可调参数留在 Vendor 设置里。

反向所有权图在每次检查时由序列化对象引用推导。资产不存储反向字段，因此移动或删除资产不会留下过期的所有者字段。遍历深度上限为 8 层，只有带 `[BuildConfigurationAuthoring]` 的类型会被索引。

`player` 是唯一 `ConfigurationRequired = false` 的内置 Step。空配置构建未扩展的 Player；已分配但 `extensions` 为空的 `PlayerBuildConfiguration` 结果相同。只有在需要至少一个 Extension 时才创建该容器。

| 内置 Step | Configuration | 是否必需 | Multiplicity |
| --- | --- | --- | --- |
| `player` | `PlayerBuildConfiguration` | 否 | Single |
| `asset-content` | `AssetContentBuildConfiguration` 子类 | 是 | Multiple |
| `hot-update` | `HotUpdateBuildConfiguration` 子类 | 是 | Multiple |
| 自定义 Step | `[BuildStepRegistration]` 声明的类型 | 由注册声明 | 由注册声明 |

## 2. 路径 A：不带配置的 Profile

普通 Player 构建使用这条路径。

1. 选择 `Assets/Create/CycloneGames/Build/Build Profile`，保存到纳入版本控制的目录，例如 `Assets/Settings/Build/WindowsRelease.asset`。
2. 打开 Profile，应用 `Player Only` Quick Setup 预设。
3. `player` 卡片的 `Configuration` 留空，卡片显示 `Included / no config`。
4. 点击 **Save Build Authoring Assets**。
5. 在 Inspector 里 **Run Saved Recipe**，或在 Batch Mode 中通过 `-pipelineProfile` 传入该 Profile。

不会创建任何配置资产。

## 3. 路径 B：必需的 Step 配置

Recipe 包含 `asset-content`、`hot-update`，或某个注册时设置 `ConfigurationRequired = true` 的自定义 Step 时使用这条路径。

1. 应用包含该 Step 的 Quick Setup 预设，或在 **Advanced DAG & CI** 中添加 Invocation。卡片显示 `Config required`。
2. 点击卡片上的 **Create**。声明的配置类型为抽象类时，菜单列出编辑器中已注册的具体 Provider；缺少兼容 Provider 时菜单项禁用。
3. 选择 `Assets/` 下纳入版本控制的 `.asset` 路径。建议文件名来自 Provider 显示名。
4. 资产在同一次操作中创建并写入 `recipeInvocations[i].configuration`。在 Inspector 里填写 Provider 字段。
5. 保存 Profile 与新资产。

要复用已有资产，直接拖入 `Configuration` 字段，卡片显示 `Included`。高级 Invocation 列表上的 **Create** 走同一套创建与校验逻辑。

## 4. 路径 C：Player Extension

Provider 需要包裹 Unity Player 构建时使用这条路径，例如混淆管线。

1. 在 `player` 卡片点击 **Add optional**，创建 `PlayerBuildConfiguration` 并分配给该 Invocation。
2. 打开新资产，Inspector 显示 **Ordered Player Extensions** 可重排列表，列表顺序即 `BuildPlayer` 前后的执行顺序。
3. 点击列表添加按钮选择 Provider。适配器或包依赖缺失的条目显示 `(Dependency Unavailable)` 并禁用。
4. 选择纳入版本控制的 `.asset` 路径。Provider 标记在同一次操作中创建并追加到列表。`Reference Existing Asset` 则添加空槽位供拖放。
5. 在标记的 Inspector 里读取 `Real parameters`，到 Vendor 侧设置实际参数。标记本身没有可调字段。
6. 保存 Profile、容器与标记，三者一起提交。

Provider 标记声明 `AllowStandaloneCreation = false`，不带 `[CreateAssetMenu]`，因此不出现在全局 `Assets/Create` 菜单，只能从扩展列表创建。单独存在的标记没有作用，因为没有 Profile 能到达它。

要停用扩展但保留资产，清空列表条目即可。要回到路径 A，清空 `player` 卡片上的 `recipeInvocations[i].configuration`。

## 5. 创建规则

Inspector 的创建入口都调用 `BuildConfigurationAssetFactory.TryCreateAndAssign`，按顺序检查：

| 阶段 | 规则 |
| --- | --- |
| 类型 | 具体 `ScriptableObject`，有公开无参构造函数 |
| MonoScript | `MonoScript.FromScriptableObject` 能解析到名为 `<TypeName>.cs` 的源文件 |
| 路径 | 项目相对的 `Assets/.../*.asset`；目标目录存在；该路径没有同名资产或文件 |
| 持久化 | `AssetDatabase.CreateAsset` 后调用 `SaveAssets` |
| YAML 检查 | 保存后的 `.asset` 含 `m_Script` GUID 引用，且无 class-identifier fallback |
| 接线 | 把引用写入拥有它的序列化属性 |
| 失败 | 校验或接线失败时删除已创建的资产 |

MonoScript 规则来自 Unity 的资产序列化。不是同名 `.cs` 文件主类的 `ScriptableObject` 类型没有独立 `MonoScript`，Unity 会改写为 class-identifier fallback：

```yaml
# 可解析
m_Script: {fileID: 11500000, guid: 0123456789abcdef0123456789abcdef, type: 3}
m_EditorClassIdentifier:
```

```yaml
# 被工厂拒绝
m_Script: {fileID: 0}
m_EditorClassIdentifier: Assembly:Namespace:TypeName
```

默认文件名来自 `BuildConfigurationAssetFactory.SuggestAssetName`：去掉非字母数字字符，名称不以 `Config` 或 `Configuration` 结尾时追加 `Config`。

### 创作契约

每个配置类型声明 `[BuildConfigurationAuthoring]`：

| 成员 | 含义 |
| --- | --- |
| `Role` | `Profile`、`StepConfiguration`、`PlayerExtension` 或 `Support` |
| `OwnerStepTypeId` | 所属 Step 类型，适用时填写 |
| `Purpose` | Inspector 中显示的一句话说明 |
| `ParameterSource` | 真实参数的所在位置，参数由 Vendor 持有时填写 |
| `AllowStandaloneCreation` | 是否允许全局 `Assets/Create` 入口 |
| `WiringHint` | Inspector 与审计窗口显示的接线提示 |

`AllowStandaloneCreation = true` 的类型暴露 `[CreateAssetMenu]`。仅上下文创建的类型设为 `false` 并去掉菜单特性。卡片操作仍是首选路径，因为它同步写入引用。

## 6. 验证接线

每个配置资产在 Inspector 头部显示标题、Role、Purpose、所有者、`Real parameters`、脚本引用状态、可达 `BuildData` Profile、容器与接线提示。移动或重新分配资产后点击 **Refresh wiring information**；快照按需生成，因为图遍历会读取序列化资产。

`Build > Pipeline > Configuration Assets` 打开项目级列表，显示计数，支持 `Only orphans and broken script references` 过滤，可在 Project 窗口选中资产。它不修改或删除资产。

| 状态 | 含义 | 处理 |
| --- | --- | --- |
| `BROKEN` | `.asset` 没有可解析的 `MonoScript` GUID | 把类型移进同名 `.cs` 文件，再重新创建资产 |
| `ROOT` | 该资产是 `BuildData` Profile | 传给 Inspector 或 `-pipelineProfile` |
| `WIRED` | 至少一个 Profile 可达该资产 | 无需处理 |
| `ORPHAN` | 没有 Profile 可达该资产 | 分配给容器或 Profile，或删除无用资产 |

外部改动文件后点击 **Refresh**。索引通过 `TypeCache.GetTypesWithAttribute<BuildConfigurationAuthoringAttribute>` 读取类型，通过 `AssetDatabase.FindAssets("t:<TypeName>")` 读取资产。

## 7. 新增配置类型

把类型放在 Editor 程序集，文件名与类名一致。

独立 Step 配置：

```csharp
using Build.Pipeline.Editor;
using UnityEngine;

namespace Example.Editor
{
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.StepConfiguration,
        OwnerStepTypeId = "example-step",
        Purpose = "Parameters for the example step.",
        ParameterSource = "Fields on this asset.",
        WiringHint = "Assign to an 'example-step' invocation in a BuildData profile.")]
    [CreateAssetMenu(
        menuName = "Example/Build/Example Config",
        fileName = "ExampleConfig")]
    public sealed class ExampleConfig : ScriptableObject
    {
    }
}
```

保存为 `ExampleConfig.cs`，用 `[BuildStepRegistration("example-step", ConfigurationType = typeof(ExampleConfig), ConfigurationRequired = true)]` 注册所属 Step。

仅上下文的 Player Extension 标记：

```csharp
using Build.Pipeline.Editor;
using UnityEngine;

namespace Example.Editor
{
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.PlayerExtension,
        Purpose = "Selects the example Player pipeline.",
        ParameterSource = "Vendor settings.",
        AllowStandaloneCreation = false,
        WiringHint = "Add to a PlayerBuildConfiguration extension list.")]
    [PlayerBuildExtensionAuthoring(
        "example",
        DisplayName = "Example",
        Description = "Wraps the Player build with the example pipeline.",
        RequiredEditorTypeName = "Example.Editor.ExampleSettings")]
    public sealed class ExamplePlayerExtensionConfiguration :
        PlayerBuildExtensionConfiguration
    {
        public override string ProviderId => "example";
    }
}
```

保存为 `ExamplePlayerExtensionConfiguration.cs`，再用 `[PlayerBuildExtensionAdapterRegistration]` 注册实现并实现 `IPlayerBuildExtensionAdapter`。如果 Provider 还需要对未选中该扩展的构建生效的环境检查，加上 `[PlayerBuildEnvironmentGuardRegistration]` 并实现 `IPlayerBuildEnvironmentGuard`。

新增类型后，通过所属卡片创建一个资产，确认审计窗口报告 `WIRED`。`Tests/Editor/BuildConfigurationAuthoringTests.cs` 覆盖类型校验、YAML 检测、原子接线、回滚与反向索引结果。

## 8. 故障排查

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| 卡片显示 `Config required` | 必需配置为空 | 用 **Create** 创建或分配已有资产 |
| `player` 卡片显示 `Included / no config` | 合法的未扩展 Player 路径 | 无需处理 |
| `has no dedicated MonoScript` | 类型不是同名 `.cs` 文件的主类 | 重命名或拆分文件，重新编译后重试 |
| `resolves to '<path>'` | 解析出的脚本文件名与类型名不一致 | 把类型移入 `<TypeName>.cs` |
| `Unity saved '<path>' without a resolvable MonoScript reference` | Unity 写出了 `m_Script: {fileID: 0}` | 修正源文件名；失败的资产会自动回滚 |
| 审计窗口显示 `BROKEN` | 修复前创建的旧 `.asset` | 删除后通过所属卡片重新创建 |
| 审计窗口显示 `ORPHAN` | 没有 Profile 可达该资产 | 分配给容器或 Invocation |
| `An asset already exists at '<path>'` | 创建操作拒绝覆盖 | 换一个文件名 |
| `The destination folder '<dir>' does not exist` | 保存路径指向不存在的目录 | 先创建目录 |
| `No concrete configuration types are installed` | 没有已注册 Provider 匹配该抽象基类 | 安装并 Provision 对应可选集成 |
| 扩展菜单显示 `(Dependency Unavailable)` | 适配器或 Vendor Editor API 缺失 | 安装并 Provision 受支持的包版本 |
| `Extension entry N is empty.` | 列表中有空槽位 | 分配已有标记或删除该条目 |
| `Player extension provider '<id>' is configured more than once.` | 列表中 Provider ID 重复 | 删除重复条目 |
| `No authoring registration is available for Player extension provider '<id>'.` | 标记类型缺少 `[PlayerBuildExtensionAuthoring]` | 补上特性并匹配 Provider ID |
| 审计窗口显示过期的所有者 | 快照按需生成 | 点击 **Refresh** |
