# CycloneGames.GameplayTags

[English](README.md) | 简体中文

CycloneGames.GameplayTags 提供分层 tag identity、自动父标签解析的 container、稀疏 count container 与编译查询。玩法、ability、effect、AI、UI 和序列化可以共享同一套标签词汇，而不产生硬引用。

## 功能与边界

- 点分层级名称，例如 `State.CrowdControl.Stunned`。
- 不可变 registry snapshot、确定性 stable ID 与 manifest hash。
- 显式 container，并自动派生父标签成员关系。
- 稀疏叠加 count 与同步变更通知。
- 编译后的 `All`、`Any`、`None` 查询表达式。
- Project JSON、compiled catalog、native tag、dynamic registration、DataTable source 与 baked Player manifest。
- Unity 序列化桥持久化名字，而不是进程内 runtime index。

Core 是纯 C# assembly，声明 `noEngineReferences: true`。Unity bootstrap、scene component、Editor authoring、build bake 和 property drawer 位于独立 assembly。

## 安装与依赖

| 项目 | 值 |
| --- | --- |
| Package | `com.cyclone-games.gameplay-tags` |
| Package version | `1.0.0` |
| Unity | `2022.3`，上限以项目实际配置为准 |
| 本仓库 Unity | `2022.3.62f3` |
| 依赖 | `com.cyclone-games.hash` `1.0.0`、`com.cyclone-games.logging` `1.0.0`、`com.unity.nuget.newtonsoft-json` `3.2.2` |

按用途引用：

- `CycloneGames.GameplayTags.Core`：registry、container、count 和 query。
- `CycloneGames.GameplayTags.Unity.Runtime`：Unity bootstrap、生成 Player data 与 `GameObjectGameplayTagContainer`。
- `CycloneGames.GameplayTags.Unity.Editor`：Editor 工具与 build bake。
- `CycloneGames.GameplayTags.Integrations.Logging`：需要 Core diagnostics 写入共享 log writer 时引用。

## 快速开始

Runtime：

```csharp
using CycloneGames.GameplayTags.Core;

GameplayTagManager.RegisterDynamicTags(new[]
{
    "State.CrowdControl",
    "State.CrowdControl.Stunned"
});
GameplayTagManager.InitializeIfNeeded();

GameplayTag stunned = GameplayTagManager.Request("State.CrowdControl.Stunned");
GameplayTag crowdControl = GameplayTagManager.Request("State.CrowdControl");

GameplayTagContainer state = new();
state.AddTag(stunned);

bool exact = state.HasTagExact(stunned);     // true
bool inherited = state.HasTag(crowdControl); // true
```

可选标签使用 `TryRequest`，并缓存得到的 `GameplayTag`：

```csharp
if (GameplayTagManager.TryRequest("Feature.Seasonal.Active", out GameplayTag seasonal))
{
    // Cache the value and reuse it on the hot path.
}
```

`GameplayTag.None` 保留 runtime index 0，不能加入有效 container。

## 核心概念

| 类型 | 职责 |
| --- | --- |
| `GameplayTag` | 由分层名称标识的稳定 tag value |
| `GameplayTagManager` | 进程级 facade 与原子 registry publication |
| `TagDataSnapshot` | 不可变 hierarchy、lookup、stable ID 与 manifest state |
| `GameplayTagContainer` | 自有显式成员，并派生父标签成员 |
| `GameplayTagCountContainer` | 稀疏显式计数与层级聚合计数 |
| `ReadOnlyGameplayTagContainer` | 绑定到一个 registry epoch 的不可变 index |
| `GameplayTagQuery` | 需要显式 cache invalidation 的编译查询 |
| `SerializableGameplayTag*` bridge | `Unity.Runtime` 中由 Unity authoring 的持久名字 |

Runtime index 是查找加速器。名字与生成的 stable ID 才是持久 identity。Save 与 network contract 不应保存 raw runtime index。

添加 `State.CrowdControl.Stunned` 后，leaf 精确查询和 `State.CrowdControl` 父标签查询都会成功。空集合行为明确：`HasAll(empty)` 为 `true`，`HasAny(empty)` 为 `false`。

`GameplayTagCountContainer` 会增加 leaf 与每个 parent。Batch mutation 在 commit 前校验全部 delta。Overflow、移除到零以下或 source 中途失败都不会留下部分应用结果。Callback 在 commit 后于 owner thread 执行，callback 内 mutation reentry 会 fail fast。

## 第一个工作流

声明 compiled catalog，让 Runtime 与 Editor 看到相同标签：

```csharp
using CycloneGames.GameplayTags.Core;

public sealed class GameTagsCatalog : IGameplayTagCatalog
{
    public string Name => "Game.Tags";

    public void Collect(GameplayTagCatalogBuilder builder)
    {
        builder.Add("Ability.Attack.Primary", "Primary attack ability");
        builder.Add("State.CrowdControl.Stunned", "Actor cannot act");
    }
}

// Runtime: call from a RuntimeInitializeOnLoadMethod bootstrap.
// Editor: call from an InitializeOnLoad bootstrap.
GameplayTagManager.RegisterCatalog(new GameTagsCatalog());
GameplayTagManager.InitializeIfNeeded();
```

Query 可以组合多个 predicate：

```csharp
GameplayTagContainer attackTags = new();
GameplayTagContainer blockedStateTags = new();

GameplayTagQuery query = new()
{
    RootExpression = GameplayTagQueryExpression.All(
        GameplayTagQueryExpression.MatchAny(attackTags),
        GameplayTagQueryExpression.MatchNone(blockedStateTags))
};

bool canActivate = query.Matches(state);
```

修改 expression graph 后调用 `InvalidateCompiledCache()`。

## 生命周期与线程

Registry write 串行执行。已发布 `TagDataSnapshot` 支持并发 managed read。Writer 在 publication 前构建并校验完整 candidate；非法输入不会替换当前 snapshot。

Mutable container、count container、query construction 和 Unity object 都属于 owner-thread 操作。Unity bootstrap 在 Editor 与 Development build 中启用 thread-affinity check。池化 mutable container 交给其他线程前调用 `Clear()`，恢复预写入状态。

`ReadOnlyGameplayTagContainer` 捕获 index 及其 registry epoch。Copy 与 set operation 会在修改 destination 前拒绝 stale source epoch。陈旧数据应从持久化名字重建。

## 诊断与限制

Core 通过 `IGameplayTagsDiagnostics` 提供诊断，不引用 Unity 或 logging backend。`GameplayTagsLogWriterAdapter` 是到 `CycloneGames.Logging` 的可选 bridge。普通 sink failure 会被隔离，`OutOfMemoryException` 会传播。

主要默认限制：

| 边界 | 上限 |
| --- | ---: |
| Tag name | 255 UTF-16 code units |
| 层级深度 | 32 segments |
| 已注册标签 | 65,535，不含 `None` |
| 每个 candidate 的 registration attempt | 131,070 |
| Query depth、nodes、tag references | 32、1,024、4,096 |
| Redirect catalog | 4,096 entries |
| JSON source size 与 count | 8 MiB、256 files |

Dynamic registration 会重新发布整个 registry。应在加载期批量执行，不要为每个生成对象调用。

## 验证

在仓库根目录运行：

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' `
  -Platform EditMode `
  -AssemblyName 'CycloneGames.GameplayTags.Tests.Editor;CycloneGames.GameplayTags.Tests.Performance' `
  -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-03/gameplay-tags-editmode-sch'
```

分别在启用和禁用 Domain Reload 时测试 Play Mode。构建目标 Player，并验证 baked manifest、stripping、generated asset 与 JSON recovery。

## 文档

- [Runtime 契约](Documentation~/RuntimeContracts.SCH.md)
