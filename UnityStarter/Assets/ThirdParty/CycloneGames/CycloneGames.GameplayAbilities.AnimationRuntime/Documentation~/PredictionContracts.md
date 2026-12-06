# Prediction and ownership contracts

`AbilityTask_PlayAnimation` owns one presentation intent for one GameplayAbilities task lifetime.
It never owns the Runtime graph or the clip resource.

## Activation

1. `CreateTask` validates the ability and presenter.
2. `GameplayAbility.CreateAbilityTask<AbilityTask_PlayAnimation>` creates the task.
3. The task receives the request and optional cancel fade.
4. `OnActivate` calls `BeginPlayback`.
5. A successful handle marks `HasPlayback`.
6. A failed begin result ends the task.

The task does not call `AnimationRuntimeGraph.Commit`.

## Prediction transitions

| Event | Task result |
| --- | --- |
| Prediction commit | Clears the captured `PredictionKey`; playback continues |
| Prediction rollback | Enters task cancellation; releases the intent once |
| Explicit cancel | Stops playback and invokes the base cancellation path |
| `StopPlayback` | Releases the intent without canceling the task |
| Task destruction | Releases any remaining intent once |

Repeated cancellation is safe because `HasPlayback` is cleared before the presenter call.

## Presenter failures

`EndPlayback` exceptions propagate after the task has cleared its playback flag and entered cleanup.
A second cancellation does not call the presenter again.

## Ownership

GameplayAbilities owns the ability, task and prediction window. `IAbilityAnimationPresenter`
selects the presentation target. The Runtime graph owns playback state and native resources.
Clip and Animator ownership stay with the host Runtime.

## Naming

The `AbilityTask_*` prefix is the established GameplayAbilities family convention. Renaming only
these two adapter tasks would split the public API from the core tasks, wait tasks and samples.
