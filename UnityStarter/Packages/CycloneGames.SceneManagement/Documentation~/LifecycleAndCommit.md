# Lifecycle and commit

English | [简体中文](LifecycleAndCommit.SCH.md) | [SceneManagement](../README.md)

Only one transition runs at a time; it is split into a cancellable pre-commit phase and a non-interruptible commit
phase.

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> PreCommit: SwitchToAsync
    PreCommit --> Idle: cancelled before commit / validation rejected
    PreCommit --> Commit: all validations passed
    Commit --> Recovering: any step failed
    Commit --> Idle: succeeded
    Recovering --> Idle: fallback finished
```

## PreCommit

1. `ISceneTransitionPresenter.ShowAsync` makes the mask opaque and locks input.
2. The target scene ID must have a registered lifecycle, otherwise `LifecycleNotRegistered`.
3. A persistent scene must exist, otherwise `PersistentSceneMissing`.
4. The target must not already be the active streaming scene, otherwise `StreamingSceneAlreadyActive`.

A cancellation in this phase leaves the current streaming scene and its lease untouched; the flow hides the mask
and returns `CancelledPreCommit`. A rejected validation calls `RecoverAsync` and returns `Failed` without loading
anything.

## Commit

The commit point is the moment every validation passed. From there on an external cancellation is ignored and
every port call receives a non-cancellable token.

1. `SetActiveScene(persistentScene)`.
2. Current streaming scene `OnExitAsync`.
3. Current lease `UnloadAsync` through the provider.
4. Current streaming scene `OnFinalizeAsync`.
5. `ISceneMemoryReclaim.ExecuteAsync`.
6. Target lease `LoadAsync` (additive only; the lease is already activated on the provider side).
7. `SetActiveScene(target)`.
8. Target streaming scene `OnInitializeAsync`.
9. One rendered frame, then `ISceneTransitionPresenter.HideAsync`.
10. Target streaming scene `OnEnterAsync`.

A failed step releases what this transition acquired in reverse order, re-applies the persistent scene as the
Active Scene, calls `RecoverAsync` and returns `Failed` with the first failure code. `OnExitAsync` and
`OnEnterAsync` are never called on a failed transition.

## One transition at a time

A transition that has not finished rejects every other one: a second `SwitchToAsync` returns
`ConcurrentTransition` immediately, without queueing, merging or touching the running transition.

This rule is about overlapping calls, not about scene identity. Switching to the scene that is already the active
streaming scene fails separately with `StreamingSceneAlreadyActive`, and a scene can be entered again after it was
left.

## State and progress

- `IsTransitioning`, `State`, `CurrentStreamingSceneID` and `LastResult` are read without a guard and never
  throw; state is mutated only by `SwitchToAsync` on the creating thread.
- `LastResult` carries `SceneTransitionStatus.None` until the first transition finishes.
- The target lifecycle reports `SceneTransitionProgress` through `ISceneTransitionProgressSink` during
  `OnInitializeAsync`; the flow forwards every report to the presenter.

## Streaming scene lifecycle

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;

namespace Game.SceneFlow
{
    public sealed class TitleStreamingSceneLifecycle : ISceneLifecycle
    {
        private readonly ISceneLeaseProvider leaseProvider;
        private ISceneLease lightingLayerLease;

        public TitleStreamingSceneLifecycle(ISceneLeaseProvider leaseProvider)
        {
            this.leaseProvider = leaseProvider;
        }

        public async UniTask OnInitializeAsync(
            ISceneLease lease,
            ISceneTransitionProgressSink progress,
            CancellationToken cancellationToken)
        {
            lightingLayerLease = await leaseProvider.LoadAsync(
                new SceneLoadRequest("title-lighting", bucket: "StreamingScene.Title"),
                cancellationToken);

            progress.Report(new SceneTransitionProgress(lease.SceneID, SceneFlowState.Commit, 1f));
        }

        public UniTask OnEnterAsync(ISceneLease lease, CancellationToken cancellationToken) => UniTask.CompletedTask;

        public async UniTask OnExitAsync(ISceneLease lease, CancellationToken cancellationToken)
        {
            if (lightingLayerLease != null)
            {
                await lightingLayerLease.UnloadAsync(cancellationToken);
                lightingLayerLease = null;
            }
        }

        public UniTask OnFinalizeAsync(ISceneLease lease, CancellationToken cancellationToken) => UniTask.CompletedTask;
    }
}
```
