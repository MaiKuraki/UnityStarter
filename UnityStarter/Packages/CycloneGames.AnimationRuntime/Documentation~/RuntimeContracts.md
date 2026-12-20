# AnimationRuntime contracts

[简体中文](RuntimeContracts.SCH.md) | [Package README](../README.md)

This document covers the contracts that callers must preserve when embedding, extending or changing the runtime.

## Time model

`AnimationTick` is the only commit clock:

| Field | Contract |
| --- | --- |
| `ClipTime` | Absolute clock folded into clip-local time for `TickDriven` playbacks |
| `TransitionTime` | Clock used by fades, layer ramps and exit windows |
| `StepIndex` | Monotonic step identity; a committed value is idempotent |
| `Source` | Diagnostic source of the tick |
| `IsBackward` | Host clock moved backwards |
| `SuppressEvents` | Advance pose and weights without dispatching markers |

Non-finite clocks are clamped to zero. A finite clock multiplied by a finite speed can still overflow;
`AnimationClockMath` rejects that step and the graph keeps the last finite pose.

`AnimationTimePolicy` is the graph default. `AnimationClipRequest.TimeMode` can override it per playback:

| Mode | Effective clock |
| --- | --- |
| `Inherit` | Use the graph policy |
| `External` | Read `LocalTime` from each request |
| `TickDriven` | Fold `ClipTime`, speed, loop mode and the range start |

External and tick-driven playbacks can share one graph. Changing tick-driven playback to external seeks to the
request time on the next update.

## Playback identity

`AnimationPlaybackKey` combines `InstanceId`, `PlaybackChannel`, `Layer` and `ClipChannel`. A graph can own one active
request for each key. Starting the same key again replaces the existing playback.

Each slot reuse increments a 32-bit generation. `AnimationPlaybackHandle` carries the generation, so
`IsPlaybackAlive(handle)` returns false after the slot has been reused.

Normal failures return `AnimationPlaybackResult` or `AnimationOperationStatus`. The statuses distinguish invalid
clips, range mismatches, capacity rejection, external sources, stale handles and graph mismatches.

## Commit sequence

Playback mutation APIs only update queued runtime state. `Commit(tick)` performs the following work:

1. Reject a repeated committed `StepIndex`.
2. Resolve clock and effective time mode for live playbacks.
3. Apply weights, fades, ranges and root-motion policies.
4. Write changed clip times and mixer inputs.
5. Evaluate the owned graph when native state is dirty.
6. Dispatch clip events, exit-time transitions and fade completion.
7. Publish the new step identity.

A failed commit does not publish the step index, so the same step can be retried.

## Clip events

Clip markers are copied from `AnimationClip.events`, stably sorted once and retained as runtime data.

- The first commit scans `[0, current]`.
- Later sweeps use `(previous, current]`.
- A loop wrap scans `(previous, 1]` and `[0, current]`.
- Non-full ranges remap marker times to range-relative progress.
- Backward seeks suppress markers.
- Dispatch order is clip events, exit time, then fade completion.

The event sweep is bounded by `AnimationRuntimeLimits.MaxSweepLegs`. Pending markers are capped per commit and retained
up to `SteadyClipEventQueueCapacity`. `EnsureClipEventCapacity()` is the cold-path reservation API;
`TrimEventBuffers()` is the only normal shrink point.

## Layers and masks

The graph supports at most 8 layers. Layer zero is the base pose and cannot use a soft mask. A descriptor can carry:

- `AvatarMask`;
- additive mode and layer weight;
- playback capacity;
- foot IK and Playable IK flags;
- a root-motion policy;
- a `WeightedBoneMask`.

`WeightedBoneMask` stores transform paths relative to the Animator root. Binary weights backed by an AvatarMask use the
native mask path. Zero and fractional weights use Burst jobs that capture the lower pose and compose the layer result.
Full-weight bones are omitted because the complete layer already contains their result.

Exact soft masks allocate one compact persistent native binding array per enabled layer. Graphs without exact soft
masks create no mask jobs or native soft-mask buffers.

## Determinism and replay

`ResetToTick(tick)` clears transition anchors, exit cursors, event windows and queued events without rebuilding the
Playable topology. Replay commits can use `SuppressEvents` to advance poses without repeating gameplay markers.

`ComputePoseHash()` hashes live layer and playback state with FNV-1a. Animation state is not stored in gameplay
snapshots; the host records inputs and replays them from a clean tick.

## Unity phases and root motion

`AnimationRuntimeBehaviour` works in the selected `AnimationCommitPhase`:

| Phase | Requirement |
| --- | --- |
| `Update` | `Animator.updateMode` is `Normal` |
| `LateUpdate` | `Animator.updateMode` is `Normal` |
| `FixedUpdate` | `Animator.updateMode` is the fixed-step mode |

The runtime does not write `Transform`. With `RootMotionOwnership.Backend`, `OnAnimatorMove` forwards the merged delta
once through `RootMotionApplied`. With `External`, a movement component consumes `Animator.deltaPosition`. With
`Disabled`, root motion is ignored.

Layer and request policies can suppress or provide horizontal, vertical and rotation axes. Suppress wins on a
conflicting axis. One host component must remain the only root-motion consumer for an Animator.

`FixedUpdate` commits require the movement code to consume the delta during the same physics step. Camera and physics
configuration remain host responsibilities.

## Native ownership

The owned `AnimationRuntimeGraph` creates and destroys its graph, output, mixers and cached clip Playables. The caller
owns all `AnimationClip` assets.

`AnimationRuntimeTree` never destroys the caller's root graph or output. It destroys only runtime-owned subtree nodes
when `Dispose()` is called.

Release sequence:

1. Stop playback.
2. Call `ClearCachedPlayables()`.
3. Release clip assets or leases.
4. Dispose the owned graph or the runtime tree.

## Capacity and allocation boundaries

| Boundary | Behavior |
| --- | --- |
| Graph construction | Allocates fixed layer, mixer, slot and transition storage |
| First non-full range | Allocates a fixed-slot range table |
| First non-external root-motion policy | Allocates a fixed-slot policy table |
| Exact soft-mask setup | Allocates compact native binding records per enabled layer |
| Event prewarm | Allocates the sorted marker array and retained dispatch capacity |
| Steady commit | Should allocate no managed memory when queues fit and callbacks do not allocate |

The Evidence suite checks the 64-byte playback layout, the 188-byte fixed hot/cold slot footprint and warm commit
allocations. Frame-time or platform performance claims require separate measurements.
