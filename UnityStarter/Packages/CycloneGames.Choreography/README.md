# CycloneGames.Choreography

English | [简体中文](README.SCH.md)

| | |
| --- | --- |
| Package | `com.cyclone-games.choreography` |
| Unity | 2022.3 or newer |
| Dependency | `com.cyclone-games.logging` |
| Engine-free core | `CycloneGames.Choreography.Core` |
| Unity runtime | `CycloneGames.Choreography.Interaction` |

## Features and boundaries

CycloneGames.Choreography describes and plays presentation timelines built from sections, tracks, clips, events and
duration-spanning event states.

It provides:

- an engine-free timeline model and deterministic player;
- competing playback through `ChoreographyScheduler`;
- override, queue, additive, priority and blend strategies;
- provider adapters for animation, audio, VFX and resource loading;
- bounded preload, scheduling and retained-pool capacity;
- fixed-frame and external clock drivers;
- ScriptableObject authoring and MonoBehaviour scene bindings.

It does not choose gameplay animation clips, select an asset backend, own scene objects or decide when a character
should play an ability. The host supplies providers and gameplay policy.

## Installation and dependencies

Install `com.cyclone-games.choreography`. Package Manager resolves `com.cyclone-games.logging`.

The Core assembly has no Unity engine references. The Interaction assembly contains `ChoreographyAsset`,
`ChoreographyPlayerComponent` and `ChoreographySchedulerComponent`. Optional integrations such as Audio, Timeline,
UnityAnimation and NetworkClock live in separate assemblies.

## Quick start

The smallest core workflow builds an immutable asset and drives one non-competing player:

```csharp
using CycloneGames.Choreography.Core;

public void PlayFireball(IChoreographyProviderSet providers)
{
    IChoreographyAsset asset = new ChoreographyBuilder("Fireball")
        .Section("Windup", 0.3d, section => section
            .Interruptible(false)
            .Clock(ChoreographySectionClockSource.FixedFrame, frameRate: 30d)
            .Track("Body", ChoreographyTrackKind.Animation, track => track
                .Clip(
                    "WindupAnim",
                    ChoreographyResources.Animation("Animations/Fireball/Windup"),
                    0d,
                    0.3d))
            .Event("CastStarted", 0d)
            .EventState("ChargeWindow", "Charge", 0d, 0.3d))
        .Build();

    var sink = new DirectProviderSink(providers);
    var player = new ChoreographyPlayer();
    player.Load(
        asset,
        new ChoreographyPlaybackContext(instanceId: 1, channel: 0, speed: 1d),
        sink);
    player.Play();
}
```

Call `player.Tick(deltaTime)` from the host's Runtime or test loop. Call `player.Stop()` before discarding the player.

## Core concepts

### Asset model

`IChoreographyAsset` contains ordered sections. Each section has a duration, tracks, point events and event states.
Clips inside a track identify a resource and a local start and duration.

`ChoreographyAsset` is the Unity ScriptableObject authoring container. At runtime it builds and caches an immutable
core model. `ChoreographyBuilder` creates the same model from code.

### Player and scheduler

`ChoreographyPlayer` drives one instance. It owns the flattened timeline cursors, active clips and event windows.

`ChoreographyScheduler` owns many players. It assigns instance IDs, applies a playback strategy per channel and
forwards provider samples. Use it when presentation clips compete on the same channel.

### Providers

`IChoreographyProviderSet` exposes:

| Provider | Responsibility |
| --- | --- |
| `IAnimationProvider` | Start, update and stop animation clips |
| `IAudioProvider` | Start, update and stop audio clips |
| `IVfxProvider` | Start, update and stop visual effects |
| `IResourceProvider` | Preload and release asset references |

`ChoreographyProviderRegistry` can assemble the providers used by the Unity components.

### Time

Each section can use an internal or fixed-frame clock. Hosts can provide an `IChoreographyClockDriver` for animation,
audio, Timeline, network or other authoritative time.

The player receives explicit `ChoreographyTimelineStep` values. It does not read Unity time directly.

### Capacity

`ChoreographySchedulerOptions.Default` allows:

| Limit | Default |
| --- | ---: |
| Active instances | 4,096 |
| Queued instances | 16,384 |
| Retained players | 256 |

`PreloadRunner` defaults to 4,096 references, 256 concurrent loads and a 65,536-node asset scan ceiling.

## First workflow

The Unity scene workflow uses the authored asset and provider components:

1. Create a `ChoreographyAsset` from `Assets > Create > CycloneGames > Choreography > Choreography Asset`.
2. Add sections, tracks and clips in the Inspector.
3. Add `ChoreographySchedulerComponent` to the scene root.
4. Add provider components that implement the Core provider interfaces.
5. Keep `AutoDiscoverProviders` enabled for a local setup, or call `Initialize(IChoreographyProviderSet)` from a
   composition root.
6. Call `Play(asset, request)` and handle `EventRaised` or `InstanceEnded`.

Use `ChoreographyPlayerComponent` only for one non-competing scene playback.

## Progressive tutorial

### Add a game event

Add a point event in a section with `SectionBuilder.Event()`. Subscribe to `DirectProviderSink.EventRaised` or
`ChoreographySchedulerComponent.EventRaised` and route the event ID to gameplay code.

### Add a duration window

Use `SectionBuilder.EventState()` when gameplay needs begin, update and end notifications. Backward seeks, stops and
loop resets end an active state as interrupted.

### Compete on a channel

Use `ChoreographyScheduler` instead of a standalone player. Requests on different channels do not compete. The chosen
strategy decides whether a new request overrides, queues, blends or adds to active presentation.

### Preload resources

Create a `PreloadRunner` with an `IResourceProvider` and an `IChoreographyDiagnostics`. Call `TryBegin()` for a reference
list or asset, poll `Update()` until `IsDone`, and call `ReleaseAll()` when the host no longer needs the retained handles.

Deep scheduler, preload and clock contracts are in
[RuntimeContracts.md](Documentation~/RuntimeContracts.md).

## Lifecycle and threading

- Build or load the asset before `ChoreographyPlayer.Load()`.
- Call `Load`, `Play`, `Tick`, `Pause`, `Resume` and `Stop` from one owner thread.
- A stopped player reports active clips as interrupted.
- A completed player reports active clips as completed.
- `PreloadRunner.ReleaseAll()` is idempotent and releases successful retained handles.
- Unity components run their provider discovery and lifecycle callbacks on the Unity main thread.

The Core player has no Unity dependency and can run in headless tests or simulation.

## Deep runtime contracts

- [Playback, scheduling, preload and clock contracts](Documentation~/RuntimeContracts.md)
- [Network clock integration](Integrations/NetworkClock/README.md)

## Performance and capacity

`ChoreographyPlayer.Load()` flattens clips, events and event states into contiguous arrays and sorts them once. A tick
walks active clips, newly started clips and crossed events. Reloads reuse player buffers after warm-up.

The scheduler and preload bounds prevent unbounded active, queued, retained or backend work. `GetMemoryStats()` reports
peak and rejected counts. These are structural and allocation contracts, not measured frame-time guarantees.

## Diagnostics and limits

`IChoreographyDiagnostics` receives errors and warnings without coupling Core to Unity logging.
`ChoreographyLogWriterAdapter` bridges the interface to `CycloneGames.Logging`.

Use memory snapshots on both `ChoreographyScheduler` and `PreloadRunner` to detect rejected work and retained growth.

## Optional integrations

| Integration | Use |
| --- | --- |
| `Integrations/Audio` | Unity AudioSource playback |
| `Integrations/Timeline` | Timeline notifications and tracks |
| `Integrations/UnityAnimation` | Unity Playables animation provider |
| `Integrations/NetworkClock` | Authority-aligned external clock |
| `Integrations/Logging` | `CycloneGames.Logging` bridge |

The package root remains usable without these Unity integrations because the Core model has no engine references.

## Validation

Run:

```text
CycloneGames.Choreography.Tests.Editor
```

The suite covers builder immutability, event ordering, event-state transitions, clock drivers, scheduler strategies,
bounded preloads, retained-handle release and memory-limit behavior.
