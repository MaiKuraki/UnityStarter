# Runtime contracts

`AnimationRuntimeChoreographyProvider` owns one fixed-topology `AnimationRuntimeGraph`. The host
owns the scheduler, assets and resource provider.

## Time and commit

- Choreography `LocalTime` becomes `AnimationClipRequest.LocalTime`.
- The graph always uses `AnimationTimePolicy.External`.
- Begin, update and end calls mutate Runtime command state.
- One `OnTickEnd` callback performs one graph commit.
- A repeated step index is ignored.
- When `TickIndex` is unspecified, the adapter generates a monotonic local step.
- A decreasing timeline time is marked as a backward runtime step.
- Clip event dispatch is disabled and events are suppressed in the Runtime tick.

`Animator.fireEvents` is not controlled by `dispatchClipEvents: false`. The host must disable it
when Choreography must be the only clip-event authority.

## Channel mapping

`channelToLayer` is copied during construction. Negative channels, out-of-range channels and
channels outside the copied map are rejected. Without an explicit map, channel index maps directly
to a Runtime layer until the layer count is reached.

Clip channels are registered by Choreography clip id. The dictionary supports at most 256 entries
because Runtime clip channels are byte-sized.

## Native cache

An end command sets a pending cache-clear flag after it succeeds. The next tick end commits the end
command, then clears inactive Playables. `StopAll` stops playback and clears the cache immediately.
`Dispose` releases the Runtime graph.

## Resource ownership

Choreography preload owns `IChoreographyResourceHandle`. The resource resolver owns the backend
lease. This adapter reads resolved clips and never loads, retains or releases them.

At shutdown:

1. Stop Choreography instances.
2. Tick once so pending end commands commit.
3. Dispose or stop the provider so inactive native cache is cleared.
4. Release the Choreography resource handle.
5. Dispose the scheduler and backend resource provider.

Releasing the backend resource before native cache cleanup can leave Playables holding a clip after
backend ownership reaches zero.

## Threading

Schedule commands, tick-end commits, snapshot reads and disposal on Unity's main thread. The
adapter creates no worker thread.
