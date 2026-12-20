# Network lifecycle contracts

`ActorAnimationNetworkLifecycleAdapter` is a host-side coordinator. It does not own
`AnimationNetworkEndpoint`, transport peers or AnimationRuntime graph state.

## BeginPlay order

1. Return an existing terminal status if the adapter was destroyed or already ended.
2. Return `AlreadyPlaying` when startup already succeeded.
3. Resolve optional component references.
4. Validate Actor, Runtime lifecycle, presentation and a non-zero stream epoch.
5. Resolve the live World and assert its owner thread.
6. Call `ActorAnimationLifecycleAdapter.BeginPlay`.
7. Reset presentation to the configured stream epoch.
8. Mark the adapter as playing.

Any validation failure returns a status and leaves presentation untouched.

## Epoch replacement

An epoch replacement requires an active adapter, a non-zero epoch and a value different from the
current epoch. The replacement order is:

1. Forget the previous endpoint peer.
2. Reset presentation to the new epoch.
3. Publish the new epoch on the adapter.

The adapter does not transfer playback handles, graph-local state or bone transforms. The new
presentation epoch starts from its own empty presentation state.

## Shutdown order

`EndPlay`, `Dispose` and component destruction use one idempotent path:

1. Stop the presentation controller.
2. Forget the endpoint peer.
3. Delegate shutdown to `ActorAnimationLifecycleAdapter`.
4. Publish the terminal status.
5. Rethrow the first exception after all three cleanup steps have been attempted.

This ordering prevents the old presentation owner from running after Runtime and resource teardown.

## Ownership

The Actor owns invocation order. The endpoint owns protocol registration and peer readiness.
GameplayFramework AnimationRuntime owns Runtime and resource shutdown. The network presentation
adapter owns graph-local presentation state.
