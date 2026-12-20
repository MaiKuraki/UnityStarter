# Data-oriented runtime

[简体中文](DataOrientedRuntime.SCH.md)

`CycloneGames.BehaviorTree.Runtime.DOD` executes homogeneous flat trees with Burst and native containers. It is a separate runtime from the managed `RuntimeBehaviorTree`.

## Requirements

The DOD assembly is activated only when the package supplies `com.unity.burst`, `com.unity.collections`, and `com.unity.mathematics`. The asmdef requires all three capability symbols and references `Unity.Jobs`.

Use this path when all agents share one flat definition and fit the reduced node and value set. Use the managed runtime when a tree needs `object` values, observers, schemas, abort scans, or custom `RuntimeNode` types.

## Ownership

| Storage | Owner | Release order |
| --- | --- | --- |
| Shared immutable `FlatBehaviorTree` | Composition root | After every scheduler |
| Per-agent `BTTickScheduler` state | One scheduler | Before the shared flat tree |
| Scheduled `BTTickJob` | Scheduler | Complete before public state reads and before disposal |
| Action requests | Scheduler plus game layer | Resolve or discard before removing the agent |

The scheduler has creator/owner-thread affinity. Every public state access completes an outstanding scheduled job before touching native arrays.

## Runtime example

```csharp
using CycloneGames.BehaviorTree.Core;
using CycloneGames.BehaviorTree.Runtime.DOD;

public static class FlatRuntimeExample
{
    public static RuntimeState Run()
    {
        var nodes = new[]
        {
            new FlatNodeDef
            {
                Type = FlatNodeType.Root,
                ChildCount = 1,
                ChildStartIndex = 0
            },
            new FlatNodeDef
            {
                Type = FlatNodeType.BlackboardCondition,
                BBKey = 0,
                Compare = CompareOp.Greater,
                CompareValue = 0
            }
        };

        using var flatTree = new FlatBehaviorTree(nodes, new[] { 1 });
        using var scheduler = new BTTickScheduler(
            flatTree,
            bbSlotCount: 1,
            actionSlotCount: 0,
            initialCapacity: 256);

        BTAgentHandle agent = scheduler.AddAgent(tickInterval: 1);
        scheduler.SetBBInt(agent, 0, 10);
        scheduler.ScheduleTick(deltaTime: 0.016f, batchSize: 64);
        scheduler.CompleteTick();
        RuntimeState state = scheduler.GetRootState(agent);
        scheduler.RemoveAgent(agent);
        return state;
    }
}
```

Node `0` is the unique root. Composite children are stored in the flattened `ChildIndices` array. `BTAgentHandle` includes a generation so a recycled slot rejects stale handles.

## Blackboard slots

| Aspect | Contract |
| --- | --- |
| Values | Per-agent `int`, `float`, and byte-backed `bool` arrays |
| Addressing | Slot index in `0..bbSlotCount - 1`; no names or schemas |
| Condition node | `FlatNodeType.BlackboardCondition` compares int slots |
| Out of range | Throws `ArgumentOutOfRangeException` |
| Stale agent | Throws `InvalidOperationException` |
| Persistence | Agent values survive ticks until `ResetAgent(clearBlackboard: true)` |
| Observers | Not available |

## Actions and hashes

Actions cross the native boundary through `BTActionRequestHandle`. Call `TryGetActionRequest`, perform work on the host side, then call `TrySetActionStatus`. A stale request must be rejected after an agent reset or slot reuse.

`ComputeAgentStateHash` provides deterministic state comparison. Network authority, payload framing, and resend policy do not belong to the scheduler.

## Validation

`CycloneGames.BehaviorTree.Runtime.DOD.Tests.Editor` covers native ownership, job completion, handles, stale requests, timing domains, reactive invalidation, and state hashing. The focused EditMode suite is required before publishing changes to this path.

Return to the [package entry](../README.md).
