# CycloneGames.GameplayAbilities.AnimationRuntime

English | [简体中文](README.SCH.md)

## Features and Boundaries

This package connects one GameplayAbilities prediction window to one AnimationRuntime presentation
intent. It provides `AbilityTask_PlayAnimation`, presenter seams and a headless presenter without
making the base GameplayAbilities and AnimationRuntime assemblies depend on each other.

The task owns the intent lifecycle. The assigned Runtime graph or behaviour owns graph evaluation,
native Playables and clip resources.

## Installation

Install `com.cyclone-games.gameplay-abilities-animation-runtime` in Unity `2022.3.0f1` or newer.
The current project uses Unity `2022.3.62f3`.

| Item | Value |
| --- | --- |
| UPM package | `com.cyclone-games.gameplay-abilities-animation-runtime` |
| Runtime assembly | `CycloneGames.GameplayAbilities.AnimationRuntime` |
| Direct dependencies | `com.cyclone-games.animation-runtime`, `com.cyclone-games.gameplay-abilities`, `com.cyclone-games.gameplay-tags` |
| Runtime namespace | `CycloneGames.GameplayAbilities.AnimationRuntime` |

The Runtime assembly references `CycloneGames.AnimationRuntime`,
`CycloneGames.AnimationRuntime.Core`, `CycloneGames.GameplayAbilities.Core` and
`CycloneGames.GameplayAbilities.Runtime`.

## Quick Start

Create the presenter once, then start the task from an ability activation. The following code runs
in the Runtime context:

```csharp
using CycloneGames.AnimationRuntime;
using CycloneGames.GameplayAbilities.AnimationRuntime;

IAbilityAnimationPresenter presenter =
    new AnimationRuntimeAbilityPresenter(animationRuntimeBehaviour);

AnimationClipRequest request = new AnimationClipRequest(
    101,
    playbackChannel: 0,
    layer: 0,
    attackClip,
    localTime: 0d,
    weight: 1f);

AbilityTask_PlayAnimation task = AbilityTask_PlayAnimation.CreateTask(
    this,
    presenter,
    in request,
    new AnimationFade(0.08f, 0f, 0d));
```

`this` is the active `GameplayAbility`. The task starts during `CreateTask` and enqueues one
`BeginPlayback` request. The host Runtime commit phase evaluates the graph.

For dedicated servers or tests without an Animator, use
`NullAbilityAnimationPresenter.Instance`. It follows the same task lifecycle and returns a valid
playback handle without creating a graph.

## Core Concepts

The task captures the owning ability's current `PredictionKey`. Prediction commit clears the task
key without replaying the animation. Rollback and cancellation release the same playback intent at
most once.

`IAbilityAnimationPresenter` is the cold-path seam between the task and presentation. The built-in
`AnimationRuntimeAbilityPresenter` can target an `AnimationRuntimeBehaviour` or an existing
`AnimationRuntimeGraph`.

`AbilityTask_PlayAnimation` follows the repository's `AbilityTask_*` family naming used by the
GameplayAbilities runtime and samples.

## First Workflow

1. Assign an initialized Runtime graph or a Runtime behaviour to the presenter.
2. Build an `AnimationClipRequest` with the current clip, layer and channel.
3. Activate an ability that calls `AbilityTask_PlayAnimation.CreateTask`.
4. Let the Runtime graph commit after the initial queued command.
5. Call `CancelTask` or let prediction rollback close the window.
6. Call `StopPlayback` when the ability needs an explicit fade-out outside cancellation.

See [Prediction and ownership contracts](Documentation~/PredictionContracts.md) for the complete
state transition table.

## Lifecycle and Threading

Task creation, activation, commit, rollback and cancellation use the GameplayAbilities owner
flow. The package adds no frame tick and no background worker. The target Runtime graph remains
responsible for its own main-thread and native playback constraints.

## Performance and Capacity

The adapter does no per-frame collection, LINQ or string formatting. Activation and cancellation
are cold paths. Any graph work occurs in the host Runtime component after commands are queued.

## Diagnostics and Limitations

`BeginResult`, `EndStatus` and `HasPlayback` expose task-local outcomes. Presenter exceptions are
not swallowed; task cleanup still runs before the exception leaves the task callback.

The package does not own prediction windows, graph topology, clips, Animators or ability
activation policy.

## Validation

| Assembly | Coverage |
| --- | --- |
| `CycloneGames.GameplayAbilities.AnimationRuntime.Tests.Editor` | Prediction commit, rollback, null presenter and presenter failure |
| `CycloneGames.GameplayAbilities.AnimationRuntime.Tests.PlayMode` | Runtime graph playback, commit and cancellation fade |

Run both assemblies from Unity Test Runner.
