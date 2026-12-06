# Prediction and event contracts

`AbilityTask_PlayChoreography` owns one scheduler instance for one ability task lifetime. The
scheduler and asset remain host or caller owned.

## Activation

1. `PlayChoreography` creates the task and stores the scheduler, asset, request and optional event
   resolver.
2. `Activate` calls the task activation path.
3. The task validates the scheduler, asset and owning AbilitySystemComponent.
4. The task subscribes to scheduler event and instance-end notifications.
5. `ChoreographyScheduler.Play` returns the captured instance id.
6. Failure to acquire an instance ends the task.

## Prediction transitions

| Event | Task result |
| --- | --- |
| Prediction commit | Keeps the existing scheduler instance |
| Prediction rollback | Stops the captured instance and runs interruption cleanup |
| Explicit cancel | Stops once and invokes `OnInterrupted` |
| Natural instance end | Invokes `OnCompleted` and ends the task |
| Task destruction | Unsubscribes from scheduler events and clears callbacks |

The scheduler-local instance id is never copied into AbilitySystemComponent state or network
payloads.

## Event forwarding

`OnChoreographyEvent` runs for events from the captured instance while the task is active. The
optional resolver then maps `EventId` to `GameplayTag`.

A non-`None` tag creates `GameplayEventData` with:

- `EventTag` from the resolver;
- `Instigator` and `Target` set to the owning AbilitySystemComponent;
- `EventMagnitude` from the timeline event;
- `OptionalObject` from the timeline string payload.

Callback and forwarding exceptions are logged and do not prevent task cleanup.

## Naming

The `AbilityTask_*` prefix matches the repository's GameplayAbilities task family. It is the API
name used by core tasks, wait tasks and samples.
