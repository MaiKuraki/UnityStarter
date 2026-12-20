# CycloneGames.AnimationRuntime.Timeline

English | [简体中文](README.SCH.md)

| | |
| --- | --- |
| Package | `com.cyclone-games.animation-runtime-timeline` |
| Unity | 2022.3 or newer |
| Timeline | `com.unity.timeline 1.7.7` |
| Dependency | `com.cyclone-games.animation-runtime` |

## Features and boundaries

This package adds an `AnimationRuntimeTrack` that drives a fixed-topology `AnimationRuntimeTree` inside an existing
`PlayableDirector` graph.

It provides:

- Timeline clip assets containing one runtime animation clip request;
- a track-owned runtime subtree inside the director graph;
- Timeline time, clip-in, time scale and mix-curve integration;
- one Animator output per compatible track;
- diagnostics for scheduling, capacity, conflicts and cache cleanup.

Timeline owns the root graph, evaluation time, script output, animation output and Animator binding. AnimationRuntime
owns only its subtree and playback state.

## Installation and dependencies

Install `com.cyclone-games.animation-runtime-timeline`. Package Manager resolves AnimationRuntime and
`com.unity.timeline`.

The adapter assembly is gated by `CYCLONEGAMES_HAS_TIMELINE` and the Timeline version range `[1.7.0,2.0.0)`. Normal UPM
installation supplies the define; callers do not add it manually.

## Quick start

1. Create or open a `TimelineAsset`.
2. Add an `AnimationRuntimeTrack`.
3. Bind the track to the target `Animator`.
4. Add `AnimationRuntimeClipPlayableAsset` clips.
5. Set each clip's `AnimationClip`, layer, playback channel, weight and loop flag.
6. Optionally assign an `AnimationLayerProfile`; otherwise the track uses its configured default layer capacity.

The binding can also be set from Editor or Runtime code:

```csharp
using CycloneGames.AnimationRuntime.Timeline;
using UnityEngine;
using UnityEngine.Timeline;

// Runtime binding after the Timeline asset and track already exist.
TimelineAsset timeline = director.playableAsset as TimelineAsset;
AnimationRuntimeTrack track =
    timeline != null ? timeline.GetOutputTrack(0) as AnimationRuntimeTrack : null;

if (track != null)
{
    director.SetGenericBinding(track, animator);
}
```

Play the director, scrub the Timeline or set its time through the normal Timeline APIs.

## Core concepts

### Track ownership

One `AnimationRuntimeTrack` creates one runtime tree and one `AnimationPlayableOutput`. The runtime tree does not create
a graph or output.

Use one runtime track per Animator. If another runtime track or a native Timeline `AnimationTrack` already targets the
same Animator, the later runtime track fails closed and increments `OutputConflictCount`.

### Clip asset

`AnimationRuntimeClipPlayableAsset` stores runtime data. Its `CreatePlayable` method returns `Playable.Null`; the track
mixer creates runtime voices itself.

### Timeline time

Runtime playback uses `AnimationTimePolicy.External`. The track computes local runtime clip time from Timeline sequence
time and passes it unchanged to the runtime tree.

`ProcessFrame` commits at most once per Timeline evaluation. Pause performs no commit. Scrub and backward evaluation
update time directly.

Timeline notifications remain the event authority. Runtime clip-event dispatch is disabled for track playback.

## First workflow

1. Build a Timeline with one `AnimationRuntimeTrack`.
2. Bind it to an Animator that has no other animation output.
3. Add a test clip with an explicit layer and channel.
4. Enter Play Mode and evaluate the director.
5. Inspect `track.LastStats` after playback.
6. Stop the director and verify the runtime cache is cleared.

```csharp
AnimationRuntimeTimelineStats stats = track.LastStats;
Debug.Log(
    $"clips={stats.ScheduledClipCount}, active={stats.ActivePlaybacks}, " +
    $"conflicts={stats.OutputConflictCount}");
```

## Progressive tutorial

### Add a second clip

Add another `AnimationRuntimeClipPlayableAsset` to the same track. Use separate playback channels when both clips may
overlap.

### Rebuild a track

When the track topology changes, dispose the old runtime subtree before creating a new one. The track performs this
rebuild during its own lifecycle; host code should not destroy runtime-owned nodes directly.

### Use another Timeline provider

The runtime integration only adds an animation output. Root motion remains with Timeline's single Animator output, and
other outputs or notifications continue to use Timeline ownership rules.

## Lifecycle and threading

- Create, bind and evaluate Timeline tracks on the Unity main thread.
- Let the track create and clear its runtime subtree.
- Do not call `AnimationRuntimeGraph` methods as a second owner of the track subtree.
- Dispose the director or rebuild the track before releasing runtime clip leases.
- Stop playback before clearing the runtime cache.

## Performance and capacity

Graph build allocates one descriptor array, one clip-state array and one runtime tree. Steady evaluation scans the
fixed clip array without LINQ, reflection, closures or string construction. Clip assets create no Playable nodes.

Begin, update and end operations change runtime state only. One tree commit occurs per Timeline evaluation. Cache
clear runs on stop or destroy.

## Diagnostics and limits

`AnimationRuntimeTrack.LastStats` reports:

- scheduled clip count;
- active and peak runtime playbacks;
- Playable count;
- commit, evaluation and native-write counters;
- capacity rejection, invalid layer and missing clip counts;
- stale lifecycle and output conflict counts;
- native cache cleanup.

Check `LastStats` before adding more tracks or increasing capacity. Do not treat the counters as frame-time
measurements.

## Optional integrations

This adapter depends on AnimationRuntime and Timeline only. AssetManagement, Networking and Choreography remain
separate choices. If an asset lease supplies a clip, clear the track cache before releasing that lease.

## Validation

Run:

```text
CycloneGames.AnimationRuntime.Timeline.Tests.Editor
CycloneGames.AnimationRuntime.Timeline.Tests.PlayMode
```

The PlayMode suite verifies play, pause, scrub, restart and stop while asserting that the track retains one
`AnimationPlayableOutput`.
