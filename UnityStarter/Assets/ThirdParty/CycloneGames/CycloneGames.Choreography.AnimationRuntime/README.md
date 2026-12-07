# CycloneGames.Choreography.AnimationRuntime

English | [简体中文](README.SCH.md)

## Features and Boundaries

This package maps resolved Choreography animation samples to one fixed-topology
`AnimationRuntimeGraph`. The adapter batches all samples for a scheduler tick and commits once from
`OnTickEnd`.

Choreography remains responsible for scheduling, clip events and resource leases. The adapter only
resolves clips that are already available through `IUnityChoreographyResourceResolver`.

## Installation

Install `com.cyclone-games.choreography.animation-runtime` in Unity `2022.3.0f1` or newer. The
current project uses Unity `2022.3.62f3`.

| Item | Value |
| --- | --- |
| UPM package | `com.cyclone-games.choreography.animation-runtime` |
| Runtime assembly | `CycloneGames.Choreography.AnimationRuntime` |
| Direct dependencies | `com.cyclone-games.choreography`, `com.cyclone-games.animation-runtime` |
| Runtime namespace | `CycloneGames.Choreography.AnimationRuntime` |

AssetManagement is not a dependency. Install `com.cyclone-games.choreography.asset-management`
when Choreography preload should use AssetManagement as its resource backend.

## Quick Start

Create the provider, register it with the host-owned Choreography registry and drive the scheduler
from the Runtime update loop:

```csharp
using CycloneGames.Choreography;
using CycloneGames.Choreography.AnimationRuntime;
using CycloneGames.Choreography.Core;
using CycloneGames.AnimationRuntime;

var registry = new ChoreographyProviderRegistry();
var animation = new AnimationRuntimeChoreographyProvider(
    animator,
    resourceResolver,
    new[] { AnimationLayerDescriptor.Default },
    channelToLayer: new[] { 0 });

registry.RegisterAnimation(animation);
registry.RegisterResources(resourceProvider);
var scheduler = new ChoreographyScheduler(registry);

int instanceId = scheduler.Play(asset, new ChoreographyPlayRequest(channel: 0));
```

Call `scheduler.Tick(deltaTime)` from a Runtime update path. The provider commits the Runtime graph
once at the end of each scheduler tick.

Use an `AnimationLayerDescriptor` array supplied by the player composition root or built from an
explicit descriptor list. Do not reference `UnityEditor` from Player code.

## Core Concepts

Each Choreography playback channel is mapped to one Runtime layer through `channelToLayer`. The
constructor copies the map. A channel outside the array is rejected and counted in diagnostics.

Each Choreography clip id receives a stable Runtime clip channel on first use. Different clips on
the same playback channel can coexist during a cross-fade.

`AnimationRuntimeChoreographyProviderBehaviour` provides the same mapping as a scene component.
The provider owns its Runtime graph and the single Animator output.

## First Workflow

1. Preload and retain Choreography resources through the resource provider.
2. Provide an `IUnityChoreographyResourceResolver` that exposes those loaded clips.
3. Create `AnimationRuntimeChoreographyProvider` with layer descriptors and a playback-channel map.
4. Register the provider and resource provider in `ChoreographyProviderRegistry`.
5. Start an asset through `ChoreographyScheduler.Play`.
6. Tick the scheduler from the Runtime update loop.
7. Let tick end commit all begin/update/end commands together.
8. Stop the instance, tick once more, then release resources and dispose the provider.

See [Runtime contracts](Documentation~/RuntimeContracts.md) for time, cache and graph ownership
rules.

## Lifecycle and Threading

The provider uses `AnimationTimePolicy.External` and passes Choreography local time directly.
Runtime clip-event dispatch is disabled. Unity `Animator.fireEvents` is separate; disable it when
the clip must not produce a second event authority.

Resource resolution, graph commands and disposal are main-thread operations. The adapter creates
no worker thread.

## Performance and Capacity

Steady tick paths do not use LINQ, reflection, closures or string formatting. Layer lookup uses a
copied `int[]`. Clip and channel dictionaries allocate when a new id is registered.

The provider clears inactive native cache only after end/stop commits. Active playback nodes are
preserved.

## Diagnostics and Limitations

`GetStats()` reports active and peak playbacks, Playable count, registered clip channels, commit,
evaluation and native-write counts, missing or unsupported resources, invalid channels, capacity
rejections, stale lifecycle calls and cache cleanup.

`CopyPlaybackSnapshots` exposes immutable runtime snapshots without exposing the mutable graph.

The adapter does not load, retain or release resources and does not dispatch clip events.

## Validation

| Assembly | Coverage |
| --- | --- |
| `CycloneGames.Choreography.AnimationRuntime.Tests.Editor` | Resource kind filtering and missing clip behavior |
| `CycloneGames.Choreography.AnimationRuntime.Tests.PlayMode` | Tick batching, cross-fade, capacity, interruption and native cache cleanup |
| `CycloneGames.Choreography.Integration.Tests.PlayMode` | Cross-package resource lease and cache ordering |

Run the package suites from Unity Test Runner and the integration suite from the project-level
PlayMode test assembly.
