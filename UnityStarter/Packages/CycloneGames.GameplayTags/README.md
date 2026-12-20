# CycloneGames.GameplayTags

English | [简体中文](README.SCH.md)

CycloneGames.GameplayTags provides hierarchical tag identities, containers with parent resolution, sparse count containers, and compiled queries. Gameplay, abilities, effects, AI, UI, and serialization can share one tag vocabulary without hard references.

## Features and boundaries

- Dotted hierarchical names such as `State.CrowdControl.Stunned`.
- Immutable registry snapshots with deterministic stable IDs and manifest hashes.
- Explicit containers that derive parent membership.
- Sparse stacked counts with synchronous change notifications.
- Compiled `All`, `Any`, and `None` query expressions.
- Project JSON, compiled catalogs, native tags, dynamic registration, DataTable sources, and a baked Player manifest.
- Unity serialization bridges that persist names instead of process-local runtime indices.

Core is a plain C# assembly with `noEngineReferences: true`. Unity bootstrap, scene components, Editor authoring, build baking, and property drawers live in separate assemblies.

## Installation

| Item | Value |
| --- | --- |
| Package | `com.cyclone-games.gameplay-tags` |
| Package version | `1.0.0` |
| Unity | `2022.3` or newer within the project's supported range |
| Project Unity version in this repository | `2022.3.62f3` |
| Dependencies | `com.cyclone-games.hash` `1.0.0`, `com.cyclone-games.logging` `1.0.0`, `com.unity.nuget.newtonsoft-json` `3.2.2` |

Add an asmdef reference to:

- `CycloneGames.GameplayTags.Core` for registry, containers, counts, and queries.
- `CycloneGames.GameplayTags.Unity.Runtime` for Unity bootstrap, generated Player data, and `GameObjectGameplayTagContainer`.
- `CycloneGames.GameplayTags.Unity.Editor` for Editor tools and build baking.
- `CycloneGames.GameplayTags.Integrations.Logging` only when Core diagnostics should use the shared log writer.

## Quick start

Runtime:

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

Resolve optional tags with `TryRequest` and cache the resulting `GameplayTag`:

```csharp
if (GameplayTagManager.TryRequest("Feature.Seasonal.Active", out GameplayTag seasonal))
{
    // Store the value and reuse it on the hot path.
}
```

`GameplayTag.None` reserves runtime index 0 and cannot be added as a valid container member.

## Core concepts

| Type | Responsibility |
| --- | --- |
| `GameplayTag` | Stable tag value identified by a hierarchical name |
| `GameplayTagManager` | Process-wide facade and atomic registry publication |
| `TagDataSnapshot` | Immutable hierarchy, lookup, stable ID, and manifest state |
| `GameplayTagContainer` | Owned explicit membership with derived parent membership |
| `GameplayTagCountContainer` | Sparse explicit and aggregate hierarchy counts |
| `ReadOnlyGameplayTagContainer` | Immutable indices captured from one registry epoch |
| `GameplayTagQuery` | Compiled boolean query with explicit cache invalidation |
| `SerializableGameplayTag*` bridges | Unity-authored durable names in `Unity.Runtime` |

Runtime indices are lookup accelerators. Names and generated stable IDs are durable identities. Do not put raw runtime indices into saves or network contracts.

Adding `State.CrowdControl.Stunned` makes exact lookup for the leaf and parent lookup for `State.CrowdControl` succeed. Empty-set behavior is explicit: `HasAll(empty)` is `true`, and `HasAny(empty)` is `false`.

`GameplayTagCountContainer` increments the leaf and every parent. Batch mutation validates all deltas before commit. Overflow, removal below zero, or a failing source cannot leave a partially applied operation. Callbacks run after commit on the owner thread, and re-entrant mutation fails fast.

## First workflow

Declare a compiled catalog so the same tags exist in Runtime and Editor:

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

A query can combine compiled predicates:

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

Call `InvalidateCompiledCache()` after changing an expression graph.

## Lifecycle and threading

Registry writes are serialized. Published `TagDataSnapshot` values support concurrent managed reads. Registry writers build and validate a complete candidate before publication; invalid input leaves the previous snapshot active.

Mutable containers, count containers, query construction, and Unity objects remain owner-thread operations. The Unity bootstrap enables thread-affinity checks in Editor and Development builds. `Clear()` returns a pooled mutable container to its pre-first-write state before transfer to another thread.

`ReadOnlyGameplayTagContainer` captures indices and the registry epoch they came from. Copy and set operations reject a stale source epoch before mutating the destination. Rebuild stale data from persisted names.

## Diagnostics and limits

Core exposes `IGameplayTagsDiagnostics` without referencing Unity or a logging backend. `GameplayTagsLogWriterAdapter` is the optional bridge to `CycloneGames.Logging`. Ordinary sink failures are isolated; `OutOfMemoryException` propagates.

Important default limits:

| Boundary | Limit |
| --- | ---: |
| Tag name | 255 UTF-16 code units |
| Hierarchy depth | 32 segments |
| Registered tags | 65,535, excluding `None` |
| Registration attempts per candidate | 131,070 |
| Query depth, nodes, tag references | 32, 1,024, 4,096 |
| Redirect catalog | 4,096 entries |
| JSON source file size and count | 8 MiB and 256 files |

Dynamic registration republishes the complete registry. Batch it during loading; do not call it for each spawned object.

## Validation

Run from the repository root:

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' `
  -Platform EditMode `
  -AssemblyName 'CycloneGames.GameplayTags.Tests.Editor;CycloneGames.GameplayTags.Tests.Performance' `
  -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-03/gameplay-tags-editmode'
```

Test Play Mode with Domain Reload both enabled and disabled. Build the target Player and verify the baked manifest, stripping, generated assets, and JSON recovery behavior.

## Documentation

- [Runtime contracts](Documentation~/RuntimeContracts.md)
