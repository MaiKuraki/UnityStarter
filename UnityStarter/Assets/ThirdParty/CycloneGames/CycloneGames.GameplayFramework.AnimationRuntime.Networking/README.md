# CycloneGames.GameplayFramework.AnimationRuntime.Networking

English | [简体中文](README.SCH.md)

## Features and Boundaries

This package extends the GameplayFramework AnimationRuntime lifecycle with network stream epoch
replacement and presentation teardown. `ActorAnimationNetworkLifecycleAdapter` coordinates:

- the Actor World lifecycle;
- an existing `ActorAnimationLifecycleAdapter`;
- an `AnimationNetworkEndpoint`;
- an `IAnimationNetworkPresentationControl`.

The product Actor subclass owns callback order. The adapter does not create a transport, poll a
connection or copy Playables and bone state during host migration.

## Installation

Install `com.cyclone-games.gameplay-framework-animation-runtime-networking` in Unity
`2022.3.0f1` or newer. The current project uses Unity `2022.3.62f3`.

| Item | Value |
| --- | --- |
| UPM package | `com.cyclone-games.gameplay-framework-animation-runtime-networking` |
| Runtime assembly | `CycloneGames.GameplayFramework.AnimationRuntime.Networking` |
| Direct dependencies | `com.cyclone-games.animation-runtime-networking`, `com.cyclone-games.gameplay-framework-animation-runtime` |
| Runtime namespace | `CycloneGames.GameplayFramework.AnimationRuntime.Networking` |

Install the GameplayFramework AnimationRuntime package first. The network adapter requires its
`ActorAnimationLifecycleAdapter`.

## Quick Start

Configure the adapter from the composition root, then forward Actor lifecycle callbacks. The
following code runs in the Runtime context:

```csharp
using CycloneGames.AnimationRuntime.Networking;
using CycloneGames.GameplayFramework.AnimationRuntime;
using CycloneGames.GameplayFramework.AnimationRuntime.Networking;
using CycloneGames.Networking;

public void ConfigureNetworkAnimation(
    ActorAnimationNetworkLifecycleAdapter adapter,
    CycloneGames.GameplayFramework.Runtime.Actor actor,
    ActorAnimationLifecycleAdapter runtimeLifecycle,
    IAnimationNetworkPresentationControl presentation,
    AnimationNetworkEndpoint endpoint,
    INetConnection peer)
{
    adapter.Bind(
        actor,
        runtimeLifecycle,
        presentation,
        endpoint,
        peer,
        streamEpoch: 1u);
}
```

Call `adapter.BeginPlay()` from the owning Actor's `BeginPlay`. Call
`adapter.ApplyAuthorityEpoch(newEpoch)` when the active authority stream changes, and call
`adapter.EndPlay(reason)` from `EndPlay` and `OnWorldUnbound`.

## Core Concepts

The stream epoch identifies the presentation authority for one connection lifetime. Epoch `0` is
invalid. `ApplyAuthorityEpoch` rejects an unchanged epoch with `AlreadyAtEpoch`.

`BeginPlay` initializes Runtime before it resets presentation to the current epoch. A new epoch
calls `AnimationNetworkEndpoint.ForgetPeer` for the previous peer and then resets presentation.

`EndPlay` stops presentation, forgets the peer and shuts down AnimationRuntime. Each step is
attempted once; the first exception is rethrown after cleanup.

## First Workflow

1. Configure `ActorAnimationLifecycleAdapter` and its Runtime.
2. Create or receive the client or authority `AnimationNetworkEndpoint`.
3. Create the role-appropriate `IAnimationNetworkPresentationControl`.
4. Call `Bind` with the initial non-zero stream epoch.
5. Call `BeginPlay` from the Actor lifecycle.
6. Call `ApplyAuthorityEpoch` when host migration selects a new stream.
7. Forward `EndPlay` to stop presentation and Runtime together.

The endpoint and peer references are optional in `Bind`; when supplied, host migration removes
the retired peer from endpoint readiness state.

## Lifecycle and Threading

The adapter checks the Actor World owner thread before startup and before an epoch replacement.
There is no Update method, observer or background callback in this component.

See [Network lifecycle contracts](Documentation~/NetworkLifecycle.md) for the complete ordering
and failure behavior.

## Performance and Capacity

The adapter performs explicit lifecycle work only. It has no per-frame polling or reflection
scan. Network transport throughput and AnimationRuntime presentation cost remain with their
respective packages.

## Diagnostics and Limitations

`Status` exposes the terminal or latest lifecycle result. The adapter does not perform handshake
or message validation; those checks remain in `AnimationNetworkEndpoint`.

Runtime shutdown is delegated to `ActorAnimationLifecycleAdapter`. The network adapter does not
own the Animator, resource scope or transport.

## Validation

| Assembly | Coverage |
| --- | --- |
| `CycloneGames.GameplayFramework.AnimationRuntime.Networking.Tests.Editor` | Outside-World failure and repeated teardown |
| `CycloneGames.GameplayFramework.AnimationRuntime.Networking.Tests.PlayMode` | World lifecycle, epoch replacement and presentation teardown |

Run these assemblies from Unity Test Runner in EditMode and PlayMode.
