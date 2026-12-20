# Runtime contracts

English | [简体中文](RuntimeContracts.SCH.md) | [Package entry](../README.md)

This reference covers registry publication, defining tags, queries, counts, persistence, build data, and threading.

## Registry publication

`GameplayTagManager` publishes one immutable `TagDataSnapshot` at a time. Each snapshot exposes:

- `Generation`, which changes after every successful publication.
- `RuntimeIndexEpoch`, which changes when existing indices may be reordered or removed.
- `RegistryManifestHash`, derived from stable tag identities in ordinal name order.
- `GameplayTagManager.ManifestHash`, which also includes redirects.

Registry writes are serialized. Published snapshots support concurrent managed reads without the writer lock. A writer validates the complete candidate before atomic publication. Invalid names, collisions, limits, or a failing source leave the previous snapshot unchanged.

Redirects are immutable snapshots. `AddRedirects` validates at most 4,096 entries outside the registry lock, then merges atomically. A redirect-only change affects the ambient manifest hash so session handshakes can detect it.

`Reload(preserveRuntimeIndices: false)` reassigns indices. Existing containers can still hold the old numbers, so a container used as the source of `AddTags`, `RemoveTags`, `Copy`, `AddUnion`, or `AddIntersection` must match the current epoch or the operation throws before mutating the target. Rebuild from persisted names when this occurs.

## Defining tags

Project JSON is read from `ProjectSettings/GameplayTags/*.json` by the Editor. Each file has one top-level `tags` object:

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

`description` and `flags` are optional. Flag `1` is `GameplayTagFlags.HideInEditor`. The parser enforces the source byte budget, requires UTF-8 without BOM, and uses same-directory temporary writes with a flush and atomic replacement.

Compiled catalogs use `IGameplayTagCatalog` and `GameplayTagCatalogBuilder`. Register the catalog from both Runtime and Editor bootstraps. `NativeGameplayTag` is the constant-handle form for a declared tag. Dynamic registration is suited to load-time data and republishes the complete registry.

DataTable integration registers a `GameplayTagDataTableSource<TRow>` through `GameplayTagHost.RegisterProjectTagSource`. Its revision changes trigger re-registration and reload.

## Container semantics

`GameplayTagContainer` stores a sorted explicit set and derives the complete parent set. Adding a leaf makes exact and parent membership queries succeed.

Copy operations validate cross-registry sources before mutation. A source that fails during enumeration can leave the destination cleared; treat an exception from `AddTags`, `RemoveTags`, `Copy`, `AddUnion`, or `AddIntersection` as a failed whole-set operation and retry from a stable source.

Mutable containers record the first managed thread that touches them when thread-affinity checks are enabled. `Clear()` releases that owner record. A pool must call `Clear()` before transferring a container to another thread.

## Query semantics

A `GameplayTagQueryExpression` node contains either tags or child expressions, not both. Compilation rejects cycles and applies depth, node, and referenced-tag limits.

When compiled depth is at most 64, the value stack fits in one `ulong` bitmask. Deeper queries allocate a span sized to the compiled depth. There is no fixed stack budget and no per-call zeroing.

After modifying an expression graph, call `InvalidateCompiledCache()` before the next match. Unknown or incompatible registry data fails validation instead of silently changing semantics.

## Count containers

`GameplayTagCountContainer` stores counts for active indices only. A leaf increment also increments every parent. The count is the number of active sources contributing the tag.

Batch deltas are accumulated and validated before commit. `NewOrRemoved` fires only on the transition between zero and nonzero; `AnyCountChange` reports every count change. Callback registration is a cold-path operation. Callbacks run synchronously after commit and one callback failure does not stop later callbacks.

Single-tag mutation uses a bounded stack buffer for up to 32 hierarchy notifications. Multi-tag mutation creates scratch storage only when required. Callback re-entry into mutation fails fast.

## Unity serialization

Core containers hold runtime indices. Unity persists durable names through bridges in `CycloneGames.GameplayTags.Unity.Runtime`:

| Bridge | Serialized payload | Use |
| --- | --- | --- |
| `SerializableGameplayTag` | `tagName` | One component or ScriptableObject reference |
| `SerializableGameplayTagContainer` | `explicitTagNames` | Normal authored container |
| `SerializableGameplayTagCountContainer` | names and counts | Stacked state that must survive a save |
| `SerializableGameplayTagRequirements` | two bridges | Required and forbidden authoring pair |

Each bridge resolves names against the current registry snapshot and re-resolves after reset, reload, republish, or hot-update registration. Serialized names are the durable truth.

`GameObjectGameplayTagContainer` stores its persistent tags through the Unity serialized field `m_PersistentTags`. External validation scans Prefabs, ScriptableObjects, and open scenes through `SerializedObject`.

## Player build data

Before a Player build, the Editor writes the baked manifest to:

```text
Assets/Generated/CycloneGames.GameplayTags/Resources/CycloneGames.GameplayTags/GameplayTags.bytes
```

The Runtime adapter loads:

```csharp
Resources.Load<TextAsset>("CycloneGames.GameplayTags/GameplayTags");
```

Binary layout:

```text
4 bytes ASCII signature "CGTG"
int32 definitionCount
repeat definitionCount: string name, string description, int32 flags
uint64 contentHash
```

Runtime validates signature, UTF-8, size, count, names, flags, duplicates, trailing data, and content hash. Missing or invalid data fails initialization.

The generated asset uses a write-ahead transaction at `.buildpipeline/transactions/gameplay-tags/active.json`. Normal preprocess does not recover pending state implicitly. `BuildTags.Recover(projectRoot)` is the explicit recovery entry point. It accepts only the fixed GameplayTags path set, rejects traversal and reparse points, verifies hashes, and preserves unknown or modified files for manual review.

WebGL fetches its manifest asynchronously from `StreamingAssets` through `GameplayTagWebGLManifestLoader`. Gate gameplay on `ManifestLoaded` before resolving tags.

## Memory and cost

| Operation | Main cost driver |
| --- | --- |
| `Request` / `TryRequest` | One dictionary lookup |
| Container add or remove | Tags held by that container |
| `RegisterDynamicTags` | The complete registry because it republishes |
| Query match | Compiled depth and expression nodes |

Mutable containers retain capacity after `Clear()` for steady-state reuse. Call `ClearAndReleaseMemory()` on a cold path to release all backing arrays. `GameplayTagManager.GetMemorySnapshot()` returns an allocation-free aggregate of registry counts, limits, generation, epoch, manifest hash, redirects, and query limits.
