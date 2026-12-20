# Lifecycle and ownership

`ActorAnimationLifecycleAdapter` coordinates an existing `AnimationRuntimeBehaviour`. The owning
GameplayFramework Actor decides when the adapter is invoked.

## Successful startup

1. The Actor enters a live `World`.
2. The Actor subclass calls `Bind` or provides the two serialized component references.
3. `BeginPlay` resolves the World and asserts the owner thread.
4. The adapter calls `AnimationRuntimeBehaviour.Initialize`.
5. A successful Runtime reports the adapter status `Success`.

The adapter reports `AlreadyPlaying` when the same component receives another startup call.

## Failure mapping

| Condition | Status | Runtime side effect |
| --- | --- | --- |
| No Actor reference | `MissingActor` | None |
| No Runtime reference | `MissingRuntime` | None |
| Actor not in a live World | `ActorNotInWorld` | None |
| Wrong World owner thread | `WrongOwnerThread` | None |
| Runtime did not initialize | `RuntimeInitializationFailed` | No successful state |
| Adapter already shut down | `Ended` | None |
| Unity component destroyed | `Disposed` | None |

## Shutdown order

`EndPlay`, `Dispose` and component destruction enter one bounded shutdown path:

1. Mark the adapter ended.
2. Call `AnimationRuntimeBehaviour.Shutdown`.
3. Dispose the optional owned resource scope.
4. Publish the terminal status.
5. Rethrow the first cleanup exception after both cleanup steps have been attempted.

The resource scope is intentionally released after the Runtime shutdown. A clip remains owned while
the Runtime graph can still reference it.

## Ownership

The GameplayFramework Actor owns lifecycle invocation. The assigned
`AnimationRuntimeBehaviour` owns its Animator, graph and native Playables. The adapter owns only
the optional `IDisposable` scope passed to `Bind`, and only after the bind succeeds.

The adapter does not own gameplay possession, Actor destruction policy or World shutdown order.
