# CycloneGames.GameplayFramework

English | [简体中文](README.SCH.md)

`CycloneGames.GameplayFramework` provides a Unity gameplay-flow foundation for World ownership, Actor lifecycle, player admission, possession, match state, camera composition, and optional integrations.

## Features

- `GameInstance` owns one active `World`, including LocalPlayer slots and world startup/shutdown transactions.
- `World` owns or registers Actors, exposes authority-aware queries, and dispatches the primary Actor Tick phase.
- `GameMode`, `GameSession`, `PlayerController`, `Pawn`, `PlayerState`, and `GameState` cover the common participant and match flow.
- `CameraManager` composes CameraModes, post-processors, blending, and camera-output ownership for local players.
- Editor tools provide World inspection, camera diagnostics, authoring validation, and Play Mode lifecycle controls.
- Optional packages connect AssetManagement, Factory, GameplayAbilities, GameplayTags, Networking, Navigathena, and Cinemachine without adding those dependencies to the base runtime.

The package does not provide input bindings, character movement, physics, network transport, or a save-file format. Compose those systems through the provided interfaces and adapter packages.

## Installation

Install `com.cyclone-games.gameplay-framework` with Unity Package Manager. The package supports Unity `2022.3` and declares these dependencies:

| Package | Version |
| --- | --- |
| `com.unity.mathematics` | `1.3.3` |
| `com.cysharp.unitask` | `2.5.0` |
| `com.cyclone-games.logging` | `1.0.0` |

For an embedded installation, keep `CycloneGames.GameplayFramework` and all declared dependency packages under the project's `Assets` tree.

Consumer assemblies must reference the assemblies whose types appear in their source:

| Assembly | Use |
| --- | --- |
| `CycloneGames.GameplayFramework.Runtime` | Actor, World, controller, camera, and Unity gameplay types |
| `CycloneGames.GameplayFramework.Core` | Engine-independent roster, match, login, limits, and snapshot values |
| `CycloneGames.GameplayFramework.Editor` | Editor-only inspectors and windows |

Integration assemblies remain opt-in. Follow [assembly and lifecycle contracts](Documentation~/ArchitectureAndRuntimeLifecycle.md) when a project needs Core types or optional adapters.

## Quick Start

Runtime context: the following steps prepare a standalone World in a Unity scene.

1. Create prefabs whose roots contain exactly one `GameMode`, `PlayerController`, `Pawn`, and `PlayerState` subclass. A `CameraManager` and `SpectatorPawn` are optional.
2. Create a WorldSettings asset with `Create > CycloneGames > GameplayFramework > WorldSettings`, then assign the required prefab classes.
3. Create a persistent cleanup root with `GameplayWorldTerminalCleanupOwner`. Set its capacity to the maximum number of GameInstances that may need terminal retry.
4. Create a separate `Gameplay World Host` root with `GameplayWorldHost`. Assign the cleanup owner and WorldSettings asset, then select a net mode and local-player count.
5. Enter Play Mode. The Host creates one GameInstance and starts its World.

The included sample scene is:

```text
Samples/Sample.PureUnity/Scene/UnitySampleScene.unity
```

After startup, `GameInstance.CurrentWorld` is non-null, the World is `Playing`, the GameMode is running, and each configured local slot is associated with a PlayerController. A non-spectator local participant also has a PlayerState and a possessed Pawn.

## Core Concepts

`GameInstance` is the application-lifetime owner. It records its creating thread and accepts one active World at a time. Stop or dispose the current World before starting another.

`World` is the gameplay scope. It owns Actors spawned through `SpawnActor` or `SpawnActorDeferred`, registers externally owned Actors without taking their GameObject lifetime, and exposes authority-aware queries.

`Actor` participates in World lifecycle through `BeginPlay` and `EndPlay`. Primary Actor Tick is optional and uses one of `Update`, `FixedUpdate`, or `LateUpdate`; it is not a replacement for physics, animation, or custom simulation loops.

Participant flow is split by responsibility. `GameMode` performs authoritative login policy, `GameSession` owns roster membership, `PlayerController` owns possession, `PlayerState` identifies the participant, and `GameState` owns committed match state.

Local camera flow is also separate from possession. A local PlayerController may own a CameraManager, while the camera target and CameraMode stack resolve independently.

All live GameInstance, World, Actor, session, and camera mutations require their captured owner thread. Unity compositions should create and use these objects on the main thread. Cross-thread callers must marshal before mutation.

## First Workflow

The following Runtime `Actor` participates in the World's Update Tick and rotates only while the World is playing.

```csharp
using CycloneGames.GameplayFramework.Runtime;
using UnityEngine;

public sealed class RotatingActor : Actor
{
    [SerializeField] private Vector3 rotationAxis = Vector3.up;
    [SerializeField, Min(0f)] private float degreesPerSecond = 45f;

    protected override void Awake()
    {
        base.Awake();
        ConfigureActorTick(
            ActorTickPhase.Update,
            startWithTickEnabled: true);
    }

    protected override void Tick(float deltaSeconds)
    {
        if (rotationAxis.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        transform.Rotate(
            rotationAxis.normalized,
            degreesPerSecond * deltaSeconds,
            Space.Self);
    }
}
```

Add the component to a scene GameObject. The World publishes `BeginPlay` before Tick dispatch becomes active. Disabling the component or calling `SetActorTickEnabled(false)` pauses this Actor without removing it from the World.

The compilable counterpart is `Samples/Sample.PureUnity/UnitySampleRotatingActor.cs` in the separate [CycloneGames.GameplayFramework.Sample](../CycloneGames.GameplayFramework.Sample/README.md) package.

## Progressive Tutorials

Start with the architecture and ownership model:

- [Architecture and runtime lifecycle](Documentation~/ArchitectureAndRuntimeLifecycle.md)
- [Gameplay state, possession, and camera](Documentation~/GameplayStateAndCamera.md)
- [Integrations, diagnostics, and validation](Documentation~/IntegrationsDiagnosticsAndValidation.md)

The camera sample in the [CycloneGames.GameplayFramework.Sample](../CycloneGames.GameplayFramework.Sample/README.md) package demonstrates first-person, orbital, third-person follow, and collision post-processing:

```text
Samples/Sample.CameraModes/
```

VContainer composition samples live in [CycloneGames.GameplayFramework.Sample.VContainer](../CycloneGames.GameplayFramework.Sample.VContainer/README.md).

For direct composition without `GameplayWorldHost`, create a `GameInstance`, forward the required Unity phases through `GameInstance.Tick`, and keep the composition root alive until terminal cleanup completes. The detailed contract is in the architecture reference.

## Lifecycle and Threading

```mermaid
stateDiagram-v2
    [*] --> Created
    Created --> Initializing: StartWorldAsync
    Initializing --> Playing: startup commits
    Initializing --> Stopping: cancellation or failure
    Playing --> Stopping: stop, travel, or dispose
    Stopping --> Stopped: Actor and gameplay cleanup completes
    Stopped --> Disposed: owned resources release
    Disposed --> [*]
```

Stopping is retryable. A failed stage remains owned until the same owner thread retries cleanup. Destroying `GameplayWorldHost` transfers any incomplete GameInstance to `GameplayWorldTerminalCleanupOwner`.

## Diagnostics

The Editor tools are available under `Tools > CycloneGames > GameplayFramework`:

- `World Debugger` shows World state, participant state, Actor admission counters, Tick counts, and paged Actor registrations.
- `Camera Debug Window` samples Play Mode camera state at a configurable rate and reports blend and motion alerts.
- `Project Validation` checks WorldSettings assets and loaded-scene Host configuration.

Diagnostics are observational. Use target-device Profiler captures before making release performance claims.

## Validation

Run these EditMode assemblies after changing runtime or Editor behavior:

```text
CycloneGames.GameplayFramework.Core.Tests.Editor
CycloneGames.GameplayFramework.Tests.Editor
```

Run the lifecycle suite in PlayMode:

```text
CycloneGames.GameplayFramework.Tests.PlayMode
```

Optional integration assemblies should run when their dependency is installed. Missing optional dependencies must not prevent the Core, Runtime, or Editor assemblies from compiling.
