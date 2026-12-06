# Managed runtime contracts

[简体中文](RuntimeContracts.SCH.md)

`RuntimeContracts.md` describes the engine-free runtime in `CycloneGames.BehaviorTree.Core` and the Unity host layer in `CycloneGames.BehaviorTree.Runtime`. Use it when the entry README is not enough to choose lifecycle, synchronization, or scheduling behavior.

## Assembly boundaries

| Assembly | Context | Contents |
| --- | --- | --- |
| `CycloneGames.BehaviorTree.Core` | Runtime, headless .NET | Tree execution, blackboard, schemas, managed nodes, scheduling, serialization contracts, `BTFloat3` |
| `CycloneGames.BehaviorTree.Runtime` | Unity Runtime | ScriptableObject authoring, compiler, runner components, manager components, LOD, `UnityBTContext` |
| `CycloneGames.BehaviorTree.Editor` | Editor only | Graph editing, inspectors, asset validation |

Core references `CycloneGames.Hash.Core` and `CycloneGames.Logging.Core`. Runtime references Core. Runtime and Editor shims use `CycloneGames.UnityObjectIdentity`; they do not expose a compatibility namespace.

## Tree lifecycle

`RuntimeBehaviorTree` owns one acyclic `RuntimeNode` graph and one `RuntimeBlackboard` when the builder creates the board.

- `Tick()` starts the root activation when needed and returns `Running`, `Success`, or `Failure`.
- `Success` and `Failure` are terminal for the current activation. `Terminated` is published once.
- `Play()` starts a new activation on a stopped tree.
- `Stop()` aborts the active stack and publishes `Terminated(NotEntered)`.
- `Dispose()` aborts work, disposes node-owned resources and the owned blackboard, and removes subscribers.
- Reentrant lifecycle calls throw. Public operations after disposal throw `ObjectDisposedException`.

The tree, its nodes, managed schedulers, and runner components have owner-thread affinity.

## Minimal Runtime example

```csharp
using CycloneGames.BehaviorTree.Core;

public static class RuntimeTreeExample
{
    public static void Run()
    {
        RuntimeBehaviorTree tree = new RuntimeBehaviorTreeBuilder()
            .Action(_ => RuntimeState.Success, "Complete")
            .Build();

        tree.Terminated += state => UnityEngine.Debug.Log($"Terminated: {state}");
        RuntimeState state = tree.Tick();
        tree.Dispose();
    }
}
```

The builder is single-use. A composite or decorator opens a scope, `End()` closes it, and `Build()` rejects a tree without one root child.

## Blackboard and keys

`RuntimeBlackboard` has typed stores for `int`, `float`, `bool`, `BTFloat3`, `long`, `RuntimeBlackboardLong2`, `RuntimeBlackboardLong3`, and `object`.

```csharp
using CycloneGames.BehaviorTree.Core;

public static class BlackboardExample
{
    private static readonly int HealthKey =
        RuntimeBlackboard.DefaultStringHashFunc("Health");

    public static void Run()
    {
        using RuntimeBlackboard blackboard = new RuntimeBlackboard();
        blackboard.SetInt(HealthKey, 100);
        int health = blackboard.GetInt(HealthKey);

        ulong firstStamp = blackboard.GetStamp(HealthKey);
        blackboard.SetInt(HealthKey, 100);
        ulong unchangedStamp = blackboard.GetStamp(HealthKey);
    }
}
```

Reads walk `Parent`; writes change only the local board. Pre-hash frequently used string keys. Observer subscription changes allocate callbacks, so register during setup and remove at owner shutdown.

## Strict schemas

`RuntimeBlackboardSchema` declares existence, type, defaults, and network scope. A schema-bound write rejects an unknown key with `KeyNotFoundException` and a type mismatch with `InvalidOperationException`.

```csharp
using CycloneGames.BehaviorTree.Core;

public static class SchemaExample
{
    public static RuntimeBlackboard Create()
    {
        RuntimeBlackboardSchema schema = new RuntimeBlackboardSchemaBuilder()
            .AddInt("Health", 100, RuntimeBlackboardSyncFlags.SnapshotAndDelta)
            .AddBool("HasTarget", false, RuntimeBlackboardSyncFlags.Delta)
            .AddFloat3("MoveTarget", BTFloat3.Zero, RuntimeBlackboardSyncFlags.LocalOnly)
            .Build();

        return new RuntimeBlackboard(schema: schema);
    }
}
```

`Object` keys are local-only and do not enter snapshot or delta payloads.

## Reevaluation

`RuntimeBTEvaluationController` coalesces producer signals into one monotone epoch.

| Mode | Guard scan |
| --- | --- |
| `PollEveryTick` | Every tick |
| `OnChange` | After a reevaluation request |
| `Hybrid` | On request and at `ReevaluationPollInterval` |

Use `WakeUp()` for a bounded immediate-tick budget and `RequestReevaluation()` when guards must be rescanned. A `RuntimeBBComparisonNode` with a non-`None` abort mode observes its key and requests reevaluation when the value changes.

## Scheduling

| Mode | Driver |
| --- | --- |
| `Self` | `BTRunnerComponent.Update` |
| `Manual` | Caller through `ManualTick()` |
| `Managed` | `BTTickManagerComponent` |
| `PriorityManaged` | `BTPriorityTickManagerComponent` |

`BTTickManager` scans a bounded number of trees per pass. `BTPriorityTickManager` adds priority buckets and optional distance LOD. Registrations and priority changes requested from a tick callback are applied after the pass.

```csharp
using CycloneGames.BehaviorTree.Core;

public static void RegisterWithManager(RuntimeBehaviorTree tree)
{
    var manager = new BTTickManager(initialCapacity: 64);
    manager.TickBudget = 32;
    manager.TryRegister(tree);
    manager.Tick();
    manager.Unregister(tree);
}
```

## Serialization contracts

`RuntimeBlackboard.WriteTo`, `ReadFrom`, and `ComputeHash` are bounded primitives.

- `RuntimeBlackboardNetworkScope.Snapshot` includes keys marked for snapshots.
- `RuntimeBlackboardNetworkScope.Networked` includes every non-local primitive key.
- `BTNetworkSync` captures and applies snapshots and computes tree-state hashes.
- `BTBlackboardDelta` tracks `Delta` keys and produces or applies bounded frames.

These types encode bytes. Transport, authentication, authority, ordering, retries, and resynchronization remain application responsibilities.

## Ownership and disposal

| Object | Owner | Disposal rule |
| --- | --- | --- |
| `RuntimeBehaviorTree` | Composition root or runner component | Dispose after unregistering and stopping ticks |
| Owned `RuntimeBlackboard` | Tree | Disposed by the tree unless supplied externally |
| Supplied `RuntimeBlackboard` | Caller | Dispose after every tree using it |
| `BTTickManager` / `BTPriorityTickManager` | Composition root | Unregister trees before disposal |
| `BTBlackboardDelta` | Blackboard replication owner | Detach and dispose before the blackboard |

## Limits

`BTCapacityLimits` exposes shared graph, agent, priority, and manager defaults. These are safety ceilings, not capacity targets. Choose budgets and tick intervals from the measured workload on the shipping backend.

Return to the [package entry](../README.md) for installation and the first asset workflow.
