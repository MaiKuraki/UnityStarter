# Runtime 契约

[English](RuntimeContracts.md) | 简体中文 | [包入口](../README.SCH.md)

本文覆盖 registry publication、标签定义、query、count、持久化、build data 与线程规则。

## Registry publication

`GameplayTagManager` 每次发布一个不可变 `TagDataSnapshot`。Snapshot 暴露：

- `Generation`：每次成功发布后变化。
- `RuntimeIndexEpoch`：已有 index 可能重排或移除时变化。
- `RegistryManifestHash`：按 ordinal name 顺序组合稳定 tag identity。
- `GameplayTagManager.ManifestHash`：在 registry hash 上再包含 redirect。

Registry write 串行执行。已发布 snapshot 支持并发 managed read，不获取 writer lock。Writer 在原子发布前校验完整 candidate。非法名称、碰撞、limit 或 source failure 不会替换当前 snapshot。

Redirect 也是不可变 snapshot。`AddRedirects` 在 registry lock 外校验至多 4,096 个 entry，然后在锁内原子合并。仅 redirect 变化也会改变 ambient manifest hash，便于 session handshake 检出。

`Reload(preserveRuntimeIndices: false)` 会重新分配 index。旧 container 可能仍持有旧编号，因此作为 `AddTags`、`RemoveTags`、`Copy`、`AddUnion` 或 `AddIntersection` source 的 container 必须匹配当前 epoch，否则会在修改 destination 前抛异常。出现该情况时应从持久化名字重建。

## 定义标签

Editor 从 `ProjectSettings/GameplayTags/*.json` 读取 project JSON。每个文件只有一个顶层 `tags` 对象：

```json
{
  "tags": {
    "Ability.Attack.Primary": {
      "description": "Primary attack ability"
    },
    "State.CrowdControl.Stunned": {
      "description": "Actor cannot act"
    },
    "UI.Internal.Debug": {
      "flags": 1
    }
  }
}
```

`description` 与 `flags` 可省略。Flag `1` 为 `GameplayTagFlags.HideInEditor`。Parser 执行 source byte budget，要求无 BOM 的 UTF-8，并通过同目录 temporary write、flush 与 atomic replacement 写入。

Compiled catalog 使用 `IGameplayTagCatalog` 与 `GameplayTagCatalogBuilder`。Runtime 与 Editor bootstrap 都要注册同一 catalog。`NativeGameplayTag` 是已声明 tag 的常量 handle。Dynamic registration 适合加载期数据，但会重新发布整个 registry。

DataTable integration 通过 `GameplayTagHost.RegisterProjectTagSource` 注册 `GameplayTagDataTableSource<TRow>`。Revision 变化会触发 re-registration 与 reload。

## Container 语义

`GameplayTagContainer` 保存排序后的 explicit set，并派生完整 parent set。添加 leaf 后，精确与父标签成员查询都会成功。

Copy operation 在 mutation 前校验跨 registry source。Source 在枚举期间失败时，destination 可能已被清空。`AddTags`、`RemoveTags`、`Copy`、`AddUnion` 或 `AddIntersection` 抛异常时，应视为整组操作失败，并从稳定 source 重试。

启用 thread-affinity check 时，mutable container 记录首次访问它的 managed thread。`Clear()` 会释放 owner 记录。池化 container 转移到其他线程前必须先 `Clear()`。

## Query 语义

一个 `GameplayTagQueryExpression` node 只能包含 tags 或 child expressions，不能同时包含。Compilation 会拒绝 cycle，并执行 depth、node 与 referenced-tag limit。

编译深度不超过 64 时，value stack 放进一个 `ulong` bitmask。更深的 query 使用按编译深度分配 span。没有固定 stack budget，也没有每次调用清零。

修改 expression graph 后，在下次 match 前调用 `InvalidateCompiledCache()`。Unknown 或 incompatible registry data 会让 validation 失败，不会静默改变语义。

## Count container

`GameplayTagCountContainer` 只为 active index 保存 count。Leaf increment 同时递增每个 parent，count 表示施加该 tag 的 active source 数量。

Batch delta 在 commit 前汇总并校验。`NewOrRemoved` 只在零与非零之间切换时触发；`AnyCountChange` 报告每次 count 变化。Callback registration 属于 cold path。Callback 在 commit 后同步执行，单个 callback failure 不会阻止后续 callback。

单标签 mutation 使用最多 32 个 hierarchy notification 的栈缓冲。多标签 mutation 只在需要时创建 scratch storage。Mutation 从 callback 重入时 fail fast。

## Unity 序列化

Core container 保存 runtime index。Unity 通过 `CycloneGames.GameplayTags.Unity.Runtime` 中的 bridge 持久化名字：

| Bridge | 序列化 payload | 用途 |
| --- | --- | --- |
| `SerializableGameplayTag` | `tagName` | 单个组件或 ScriptableObject 引用 |
| `SerializableGameplayTagContainer` | `explicitTagNames` | 常规 authoring container |
| `SerializableGameplayTagCountContainer` | names 与 counts | 需要跨存档保留的叠加状态 |
| `SerializableGameplayTagRequirements` | 两个 bridge | required 与 forbidden authoring pair |

Bridge 对当前 registry snapshot 解析名字，并在 reset、reload、republish 或 hot-update registration 后重新解析。序列化名字是持久真相。

`GameObjectGameplayTagContainer` 通过 Unity serialized field `m_PersistentTags` 保存 persistent tag。外部 validation 使用 `SerializedObject` 扫描 Prefab、ScriptableObject 和已打开 Scene。

## Player build data

Player build 前，Editor 将 baked manifest 写到：

```text
Assets/Generated/CycloneGames.GameplayTags/Resources/CycloneGames.GameplayTags/GameplayTags.bytes
```

Runtime adapter 加载：

```csharp
Resources.Load<TextAsset>("CycloneGames.GameplayTags/GameplayTags");
```

二进制布局：

```text
4 bytes ASCII signature "CGTG"
int32 definitionCount
repeat definitionCount: string name, string description, int32 flags
uint64 contentHash
```

Runtime 校验 signature、UTF-8、size、count、name、flag、duplicate、trailing data 与 content hash。数据缺失或无效时初始化失败。

生成资产使用 `.buildpipeline/transactions/gameplay-tags/active.json` write-ahead transaction。普通 preprocess 不会隐式恢复 pending state。`BuildTags.Recover(projectRoot)` 是显式恢复入口，只接受固定 GameplayTags path set，拒绝 traversal 与 reparse point，校验 hash，并保留 unknown 或 modified file 等待人工检查。

WebGL 通过 `GameplayTagWebGLManifestLoader` 从 `StreamingAssets` 异步获取 manifest。解析 tag 前必须以 `ManifestLoaded` 为门。

## 内存与开销

| 操作 | 主要成本驱动 |
| --- | --- |
| `Request` / `TryRequest` | 一次 dictionary lookup |
| Container add 或 remove | 该 container 持有的 tag 数 |
| `RegisterDynamicTags` | 完整 registry，因为会重新发布 |
| Query match | 编译深度与 expression node |

Mutable container 在 `Clear()` 后保留容量，供 steady-state 复用。冷路径可调用 `ClearAndReleaseMemory()` 释放全部 backing array。`GameplayTagManager.GetMemorySnapshot()` 以 allocation-free 方式返回 registry count、limit、generation、epoch、manifest hash、redirect 与 query limit 的聚合值。
