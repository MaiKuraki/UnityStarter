# CycloneGames.GameplayFramework.AnimationRuntime

English | [简体中文](README.SCH.md)

## Features and Boundaries

This optional bridge connects one GameplayFramework `Actor` to one
`AnimationRuntimeBehaviour`. It gives the Actor subclass explicit control over AnimationRuntime
startup and teardown without making the base GameplayFramework and AnimationRuntime packages
reference each other.

The adapter owns no graph topology. It initializes and shuts down the existing Runtime component,
checks the World owner thread and can own one optional `IDisposable` resource scope.

## Installation

Install `com.cyclone-games.gameplay-framework-animation-runtime` in Unity `2022.3.0f1` or newer.
The current project runs Unity `2022.3.62f3`.

| Item | Value |
| --- | --- |
| UPM package | `com.cyclone-games.gameplay-framework-animation-runtime` |
| Runtime assembly | `CycloneGames.GameplayFramework.AnimationRuntime` |
| Direct dependencies | `com.cyclone-games.animation-runtime`, `com.cyclone-games.gameplay-framework`, `com.cyclone-games.logging` |
| Runtime namespace | `CycloneGames.GameplayFramework.AnimationRuntime` |

The asmdef references `CycloneGames.AnimationRuntime`,
`CycloneGames.AnimationRuntime.Core`, `CycloneGames.GameplayFramework.Core`,
`CycloneGames.GameplayFramework.Runtime` and `CycloneGames.Logging.Core`.

## Quick Start

Add `ActorAnimationLifecycleAdapter` and `AnimationRuntimeBehaviour` to the Actor GameObject.
Disable `InitializeOnAwake` on `AnimationRuntimeBehaviour`, then forward the Actor callbacks.

The following code runs in the Runtime context:

```csharp
using CycloneGames.AnimationRuntime;
using CycloneGames.GameplayFramework.AnimationRuntime;
using CycloneGames.GameplayFramework.Runtime;
using UnityEngine;

public sealed class AnimatedPawn : Pawn
{
    [SerializeField] private ActorAnimationLifecycleAdapter animationAdapter;

    protected override void BeginPlay()
    {
        AnimationRuntimeBehaviour runtime =
            animationAdapter.GetComponent<AnimationRuntimeBehaviour>();
        animationAdapter.Bind(this, runtime);

        ActorAnimationLifecycleStatus status = animationAdapter.BeginPlay();
        if (status != ActorAnimationLifecycleStatus.Success)
        {
            Debug.LogError($"Animation startup failed: {status}");
        }
    }

    protected override void EndPlay(EndPlayReason reason)
    {
        animationAdapter.EndPlay(reason);
    }

    protected override void OnWorldUnbound(EndPlayReason reason)
    {
        animationAdapter.EndPlay(reason);
    }
}
```

## Core Concepts

`ActorAnimationLifecycleAdapter.Bind` binds the Actor and Runtime once. It can also transfer an
`IDisposable` resource scope, such as a clip lease, to the adapter.

`BeginPlay` fails closed when the Actor has no live `World`, runs on the wrong owner thread, or
cannot initialize the Runtime. `EndPlay` is idempotent and remains safe after component
destruction.

The adapter reports state through `ActorAnimationLifecycleStatus`. Possession and Controller
changes do not control this lifecycle.

## First Workflow

1. Configure the Actor with an `AnimationRuntimeBehaviour`.
2. Disable `InitializeOnAwake` on that Runtime component.
3. Add `ActorAnimationLifecycleAdapter` to the same GameObject.
4. Bind the adapter before the Actor enters its live World.
5. Call `BeginPlay` from the Actor's `BeginPlay` override.
6. Call `EndPlay` from both `EndPlay` and `OnWorldUnbound`.

If the Runtime depends on an externally retained clip resource, pass that scope to `Bind`. The
adapter disposes it after `AnimationRuntimeBehaviour.Shutdown`.

## Lifecycle and Threading

`BeginPlay` and `EndPlay` must run on the GameplayFramework World owner thread. Unity component
destruction is a fallback cleanup path and performs the same bounded shutdown order.

Calling `BeginPlay` again after success returns `AlreadyPlaying`. Calls after normal shutdown
return `Ended`; calls after component destruction return `Disposed`.

See [Lifecycle and ownership](Documentation~/LifecycleAndOwnership.md) for the complete ordering
and failure table.

## Performance and Capacity

The adapter has no per-frame tick, polling loop, collection scan or Unity event subscription.
Those are source-level properties. Frame cost remains part of the existing Runtime component,
not this bridge.

## Diagnostics and Limitations

Component destruction logs cleanup exceptions through the GameplayFramework AnimationRuntime log
channel. `EndPlay` returns no status because it is a cleanup operation; inspect `Status` after the
call when a caller needs the terminal state.

The package does not own the Animator, graph topology, clip data or gameplay possession state.

## Validation

| Assembly | Coverage |
| --- | --- |
| `CycloneGames.GameplayFramework.AnimationRuntime.Tests.Editor` | Missing World, repeated teardown and resource scope disposal |
| `CycloneGames.GameplayFramework.AnimationRuntime.Tests.PlayMode` | World lifecycle, Runtime initialization and release ordering |

Run these assemblies from Unity Test Runner in EditMode and PlayMode.
