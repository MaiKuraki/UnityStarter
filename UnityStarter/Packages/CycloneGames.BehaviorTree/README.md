# CycloneGames.BehaviorTree

English | [简体中文](README.SCH.md)

A behavior-tree runtime for Unity agents with a managed node graph, bounded scheduling, event-driven reevaluation, and an optional Burst path for homogeneous crowds.

## Features

- Managed `RuntimeBehaviorTree` execution with explicit play, stop, completion, abort, fault, reset, and disposal behavior.
- Typed `RuntimeBlackboard` storage with optional strict schemas.
- Bounded round-robin and priority scheduling with optional distance LOD.
- Event-driven guard reevaluation without a producer queue.
- Snapshot, delta, and hash primitives for networking integrations.
- Unity graph authoring, inspectors, asset compilation, and live node diagnostics.
- Burst/Jobs flat-tree execution for a reduced homogeneous workload.

The package does not provide a transport, authority policy, prediction or rollback, perception, abilities, or gameplay tags. Those are separate packages or application responsibilities.

## Installation and dependencies

Install `com.cyclone-games.behavior-tree` in Unity `2022.3` or newer.

The package declares:

- `com.cyclone-games.hash`
- `com.cyclone-games.logging`

| Assembly | Context | `autoReferenced` | Purpose |
| --- | --- | --- | --- |
| `CycloneGames.BehaviorTree.Core` | Runtime, headless .NET | `true` | Managed runtime, blackboard, schemas, scheduling, serialization contracts |
| `CycloneGames.BehaviorTree.Runtime` | Unity Runtime | `true` | ScriptableObject authoring, compiler, runner and manager components, LOD |
| `CycloneGames.BehaviorTree.Editor` | Editor only | `true` | Graph editor, inspectors, validation, benchmark window |
| `CycloneGames.BehaviorTree.Runtime.DOD` | Runtime, conditional | `false` | Burst/Jobs flat-tree runtime |
| `CycloneGames.BehaviorTree.Benchmarks` | Editor and PlayMode tools | `false` | Synthetic workload runner and export |

The DOD assembly activates only when `com.unity.burst`, `com.unity.collections`, and `com.unity.mathematics` satisfy its `defineConstraints` and `versionDefines`.

The opt-in sample asset is not part of this package. It lives in the separate
[CycloneGames.BehaviorTree.Sample](../CycloneGames.BehaviorTree.Sample/README.md) package.

## Quick start

Create and tick the smallest managed tree:

```csharp
using CycloneGames.BehaviorTree.Core;

public static class BehaviorTreeQuickStart
{
    public static void Run()
    {
        RuntimeBehaviorTree tree = new RuntimeBehaviorTreeBuilder()
            .Action(_ => RuntimeState.Success, "Complete")
            .Build();

        RuntimeState state = tree.Tick();
        tree.Dispose();
    }
}
```

This example runs in a Runtime context and does not require a `MonoBehaviour`. For a scene-bound actor, create a `BehaviorTree` asset and assign it to `BTRunnerComponent`.

## Core concepts

Every node returns `RuntimeState.NotEntered`, `Running`, `Success`, or `Failure`. `Running` preserves the active branch between ticks.

| Concept | Responsibility |
| --- | --- |
| `RuntimeBehaviorTree` | Owns node execution, activation state, evaluation epoch, and the owned blackboard |
| `RuntimeBlackboard` | Stores typed values and optional schema contracts |
| Composite | Sequences, selects, parallelizes, or switches child execution |
| Decorator | Adds timing, repetition, retry, comparison, or abort behavior |
| Runner component | Chooses who supplies ticks |
| Tick manager | Bounds how many trees are scanned per pass |
| Serialization contracts | Bound snapshot, delta, and hash data without owning transport |

## First workflow

### Create an asset

1. Create a `BehaviorTree` asset.
2. Add a root child in the graph editor.
3. Add an action or condition leaf.
4. Assign a blackboard schema if the tree needs strict key and type checks.
5. Add `BTRunnerComponent` to an actor and assign the asset.
6. Choose `Self`, `Manual`, `Managed`, or `PriorityManaged` in the Inspector.

### Drive it from code

```csharp
using CycloneGames.BehaviorTree.Core;

public static RuntimeBehaviorTree BuildWaitingTree()
{
    return new RuntimeBehaviorTreeBuilder()
        .Sequence()
            .Condition(bb => bb.GetBool("Ready"), "Ready")
            .Action(_ => RuntimeState.Running, "Wait")
        .End()
        .Build();
}
```

The string-key overload hashes each call. Cache integer keys in production code with `RuntimeBlackboard.DefaultStringHashFunc`.

## Progressive tutorials

- [Managed runtime contracts](Documentation~/RuntimeContracts.md): lifecycle, blackboard, schemas, reevaluation, scheduling, and serialization.
- [Data-oriented runtime](Documentation~/DataOrientedRuntime.md): flat-tree ownership, native slots, actions, and Burst execution.
- [Editor authoring and validation](Documentation~/EditorAndValidation.md): graph workflow, host modes, diagnostics, test assemblies, and evidence.

Read the managed contract first. Move to the DOD document only after the workload fits its reduced node and value model.

## Lifecycle and threading

The managed tree, its nodes, runner components, and managed schedulers run on the owner thread. `WakeUp()` and `RequestReevaluation()` are the cross-thread producer entry points.

`Dispose()` aborts active work and releases node-owned resources. Dispose a supplied blackboard after every tree using it. For managed scheduling, unregister a tree before disposing its manager or tree.

## Performance and capacity

The managed hot path reuses sealed child arrays, typed stores, manager storage, and a single reevaluation epoch. Setup and mutation operations can allocate. The test suite verifies the allocation-sensitive steady-state paths with Unity profiling counters.

`BTCapacityLimits` provides graph, agent, priority, and manager ceilings. Start with a bounded workload and measure the shipping backend. An Editor result does not establish Player, IL2CPP, AOT, thermal, or target-device performance.

## Diagnostics and limits

- The graph editor shows live node state, active child index, and elapsed time for timed nodes.
- Compile and validation errors are reported before runtime execution.
- A managed runner without a manager logs a warning and ticks locally.
- Object blackboard values are local-only and cannot enter snapshot or delta payloads.
- The DOD path cannot use managed nodes, observers, schemas, or object values.

## Optional integration

- `CycloneGames.BehaviorTree.Networking` adds protocol registration, replication profiles, authority and observer helpers, and validated snapshot/delta application.
- `CycloneGames.BehaviorTree.EnvQuery` publishes environment-query results into blackboard slots.
- `CycloneGames.BehaviorTree.Perception` publishes AIPerception results into blackboard slots.
- `CycloneGames.BehaviorTree.Spatial` publishes nearest-neighbor results into blackboard slots.
- `CycloneGames.BehaviorTree.Integrations.DeterministicMath` adds fixed-point blackboard and random adapters when its optional package is available.

Each integration package owns its installation and runtime contract.

## Validation

Run these EditMode assemblies:

- `CycloneGames.BehaviorTree.Tests.Editor`
- `CycloneGames.BehaviorTree.Runtime.DOD.Tests.Editor`
- `CycloneGames.BehaviorTree.Tests.Performance.Editor`

Run `CycloneGames.BehaviorTree.Tests.PlayMode` in PlayMode. Run integration and networking test assemblies when the change crosses those packages.

The test and benchmark workflow is described in [Tests/README.md](Tests/README.md).

## API entry points

| Type | Start here |
| --- | --- |
| `RuntimeBehaviorTreeBuilder` | Build a code-first tree |
| `RuntimeBehaviorTree` | Tick, play, stop, reevaluate, and dispose |
| `RuntimeBlackboard` | Typed values, observers, schemas, hashes, and serialization |
| `RuntimeCompositeNode` | Abort and reevaluation policy for composites |
| `BTRunnerComponent` | Unity scene integration and tick mode |
| `BTTickManager` / `BTPriorityTickManager` | Bounded scheduling without Unity components |
| `FlatBehaviorTree` / `BTTickScheduler` | Optional Burst/Jobs runtime |

The full contract details live under [Documentation~](Documentation~/RuntimeContracts.md).
