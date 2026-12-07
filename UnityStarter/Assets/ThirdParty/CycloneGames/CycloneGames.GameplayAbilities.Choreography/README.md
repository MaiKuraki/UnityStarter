# CycloneGames.GameplayAbilities.Choreography

English | [简体中文](README.SCH.md)

## Features and Boundaries

This package provides a prediction-aware GameplayAbilities task for `ChoreographyScheduler`.
`AbilityTask_PlayChoreography` owns one scheduler instance id and can forward timeline events to the
owning `AbilitySystemComponent`.

The package is separate from GameplayAbilities AnimationRuntime, so direct clip presentation does
not acquire a Choreography dependency.

## Installation

Install `com.cyclone-games.gameplay-abilities-choreography` in Unity `2022.3.0f1` or newer. The
current project uses Unity `2022.3.62f3`.

| Item | Value |
| --- | --- |
| UPM package | `com.cyclone-games.gameplay-abilities-choreography` |
| Runtime assembly | `CycloneGames.GameplayAbilities.Choreography` |
| Direct dependencies | `com.cyclone-games.choreography`, `com.cyclone-games.gameplay-abilities`, `com.cyclone-games.gameplay-tags`, `com.cyclone-games.logging` |
| Runtime namespace | `CycloneGames.GameplayAbilities.Choreography` |

The Runtime assembly references Choreography Core, GameplayAbilities Core and Runtime,
GameplayTags Core and Logging Core.

## Quick Start

Start one scheduler instance from the ability, assign optional callbacks and activate the task.
The following code runs in the Runtime ability context:

```csharp
using CycloneGames.Choreography.Core;
using CycloneGames.GameplayAbilities.Choreography;

AbilityTask_PlayChoreography task = AbilityTask_PlayChoreography.PlayChoreography(
    this,
    choreographyScheduler,
    choreographyAsset,
    new ChoreographyPlayRequest(channel: 1));

task.OnCompleted = HandleChoreographyCompleted;
task.OnInterrupted = HandleChoreographyInterrupted;
task.OnChoreographyEvent = HandleChoreographyEvent;
task.Activate();
```

`PlayChoreography` creates the task. `Activate` subscribes to scheduler events and calls
`ChoreographyScheduler.Play`.

## Core Concepts

The task stores only its scheduler instance id. Starting another instance through the same
scheduler does not change this task's id. Cancellation stops the captured instance only.

Prediction commit does not restart Choreography. Rollback and repeated cancellation stop the
captured instance at most once.

An optional `Func<string, GameplayTag>` resolver maps timeline event ids to GameplayEvents on the
owning `AbilitySystemComponent`. A resolver returning `None` skips forwarding.

`AbilityTask_PlayChoreography` follows the repository's `AbilityTask_*` family naming.

## First Workflow

1. Create the host-owned `ChoreographyScheduler` and register its providers.
2. From an ability, call `PlayChoreography` with the asset and request.
3. Assign completion, interruption and event callbacks as needed.
4. Call `Activate` to acquire one scheduler instance.
5. Tick the scheduler from the host Runtime loop.
6. Let natural completion call `OnCompleted` and end the task.
7. Use cancellation or prediction rollback to stop the captured instance.

Headless and dedicated-server hosts may use null presentation providers because Choreography Core
is engine-free.

See [Prediction and event contracts](Documentation~/PredictionContracts.md) for the callback and
ownership matrix.

## Lifecycle and Threading

Task activation, scheduler mutation, callbacks and cancellation run on the host flow that drives
the scheduler. The task creates no worker thread and has no frame tick.

Callback exceptions are logged. Completion and interruption cleanup still run.

## Performance and Capacity

Task activation and cancellation do not sample playback or advance the scheduler. The caller-owned
scheduler and pooled players own their sample buffers and playback state.

## Diagnostics and Limitations

The task logs one warning when the scheduler, asset or owning AbilitySystemComponent is missing.
It does not write the scheduler-local instance id into AbilitySystemComponent state or wire data.

## Validation

`CycloneGames.GameplayAbilities.Choreography.Tests.Editor` covers prediction commit, repeated
cancellation and callback failure cleanup.
