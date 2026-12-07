# CycloneGames.AnimationRuntime

English | [简体中文](README.SCH.md)

| | |
| --- | --- |
| Package | `com.cyclone-games.animation-runtime` |
| Unity | 2022.3 or newer |
| Dependencies | `com.cyclone-games.logging`, `com.unity.burst`, `com.unity.collections` |
| Assemblies | `CycloneGames.AnimationRuntime.Core`, `.Runtime`, `.Editor` |

## Features and boundaries

The package maps animation clip requests to one skeleton pose through a single `PlayableGraph`. It provides:

- fixed layer and playback topology;
- external or tick-driven clip clocks;
- clips, fades, exit times and normalized clip ranges;
- linear and directional blend nodes;
- Avatar masks and per-bone soft masks;
- clip events, root-motion filtering and playback snapshots.

The package owns its `PlayableGraph`, layer mixers and clip Playables. It does not own animation clips, load assets,
schedule gameplay states or choose a camera update model. Those decisions belong to the host.

`CycloneGames.Choreography` is the separate scheduling and presentation layer. The AssetManagement, Networking and
Timeline integrations are optional packages and do not become dependencies of this package.

## Installation and dependencies

Install `com.cyclone-games.animation-runtime` through Unity Package Manager. The package declares:

| Dependency | Purpose |
| --- | --- |
| `com.cyclone-games.logging` | Optional diagnostics bridge |
| `com.unity.burst` | Per-bone soft-mask jobs |
| `com.unity.collections` | Native mask storage |

`CycloneGames.AnimationRuntime.Core` has `noEngineReferences: true`. Runtime and Editor APIs are in separate
assemblies. Code examples in this README use the Runtime assembly unless a section says otherwise.

## Quick start

The following Runtime component owns one graph for its lifetime:

```csharp
using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Core;
using UnityEngine;

public sealed class PoseDriver : MonoBehaviour
{
    [SerializeField] private Animator _animator;
    [SerializeField] private AnimationClip _clip;

    private AnimationRuntimeGraph _graph;
    private long _step;

    private void Awake()
    {
        _graph = new AnimationRuntimeGraph(
            _animator,
            new[] { AnimationLayerDescriptor.Default });
        _graph.BeginPlayback(
            new AnimationClipRequest(1, 0, 0, _clip, 0d, 1f));
    }

    private void Update()
    {
        double localTime = Time.timeAsDouble % _clip.length;
        _graph.UpdatePlayback(
            new AnimationClipRequest(1, 0, 0, _clip, localTime, 1f));

        _step = _step == long.MaxValue ? 0L : _step + 1L;
        _graph.Commit(new AnimationTick(
            Time.timeAsDouble,
            _step,
            AnimationTimeSource.Update));
    }

    private void OnDestroy()
    {
        if (_graph == null)
        {
            return;
        }

        _graph.ClearCachedPlayables();
        _graph.Dispose();
        _graph = null;
    }
}
```

Do not create a second `AnimationRuntimeGraph` for the same Animator. `AnimationRuntimeRegistry` rejects the second
binding.

## Core concepts

### Graph ownership

`AnimationRuntimeGraph` creates one manual `PlayableGraph`, one `AnimationPlayableOutput` and a fixed layer tree.
The graph remains valid until `Dispose()` is called.

`AnimationRuntimeTree` embeds the same runtime topology in a graph owned by the host. The host creates and evaluates
the root graph and output; the tree owns only its subtree.

### Layers and playbacks

`AnimationLayerDescriptor` defines one layer. Each layer has a fixed playback capacity. `AnimationClipRequest`
identifies a playback by four stable parts:

| Field | Role |
| --- | --- |
| `InstanceId` | Owner identity |
| `PlaybackChannel` | Competition group |
| `Layer` | Runtime layer |
| `ClipChannel` | Overlapping clip variant |

Repeated requests with the same key replace the current playback. Slot reuse increments a generation, so an old
`AnimationPlaybackHandle` cannot control the new playback.

### Time

`AnimationTick` carries the clip clock, transition clock, step index and source. A repeated committed step index is
a no-op. `AnimationPlaybackTimeMode` selects `External` or `TickDriven` per playback, or inherits the graph policy.

The full time model is in [RuntimeContracts.md](Documentation~/RuntimeContracts.md).

### Results

`AnimationPlaybackResult` and `AnimationOperationStatus` report failure without throwing for normal playback errors.
Check `Succeeded` or compare the status when continuing after a rejected request.

## First workflow

Start a clip, fade its weight and stop it:

```csharp
AnimationPlaybackKey key = new AnimationPlaybackKey(7, 0, 0);
AnimationPlaybackResult result = _graph.BeginPlayback(
    new AnimationClipRequest(key.InstanceId, key.PlaybackChannel, key.Layer, _clip, 0d, 1f),
    new AnimationFade(
        0.2f,
        1f,
        Time.timeAsDouble,
        AnimationFadeEasing.SmoothStep));

if (!result.Succeeded)
{
    Debug.LogWarning(result.Status);
}

_graph.FadePlayback(key, new AnimationFade(
    0.15f,
    0f,
    Time.timeAsDouble));
_graph.EndPlayback(key);
```

Requests change runtime state. Native Playable writes occur on `Commit`.

## Progressive tutorial

### Use the authored component

`AnimationRuntimeBehaviour` provides the same owned graph flow as a `MonoBehaviour`. Configure its commit phase,
layer profile and root-motion ownership in the Inspector, then call `BeginPlayback` and `CommitNow` from gameplay code.

### Blend within a layer

Create a blend node on the graph exposed by `PlayableGraph`, then attach it to a layer:

```csharp
LinearBlendNode gait = LinearBlendNode.Create(
    _graph.PlayableGraph,
    new[] { idle, walk, run },
    new[] { 0f, 0.5f, 1f },
    BlendTimeMode.Normalized);

gait.SetParameter(speed01);
gait.SetTime(phase01);
_graph.SetLayerSource(0, gait.Playable);
_graph.SetLayerSourceWeight(0, 0.9f);
```

The host owns the blend node and must dispose it before clearing the layer source.

### Embed in a host graph

Use `AnimationRuntimeTree` when another system creates the graph and output:

```csharp
PlayableGraph hostGraph = PlayableGraph.Create("GameplayGraph");
hostGraph.SetTimeUpdateMode(DirectorUpdateMode.Manual);

var tree = new AnimationRuntimeTree(
    hostGraph,
    new[] { AnimationLayerDescriptor.Default },
    animator: _animator);

AnimationPlayableOutput output =
    AnimationPlayableOutput.Create(hostGraph, "Animation", _animator);
output.SetSourcePlayable(tree.RootPlayable);

tree.BeginPlayback(request);
tree.Commit(tick);
hostGraph.Evaluate(0f);

tree.Dispose();
hostGraph.Destroy();
```

The tree does not create an output or evaluate the host graph.

## Lifecycle and threading

- Construct and dispose a graph on the Unity main thread.
- Call playback mutation APIs before `Commit`. They only mark runtime state.
- Call `Commit` from the selected Unity phase. `FixedUpdate` commits require the matching `Animator.updateMode`.
- `StopAll()` retains inactive clip Playables for replay. `ClearCachedPlayables()` destroys that cache.
- Stop playback before releasing `AnimationClip` assets or AssetManagement leases.
- `Dispose()` releases graph-owned Playables and native soft-mask storage.

The runtime does not write the character `Transform`. Root motion is exposed through the filter and `RootMotionApplied`
events described in [RuntimeContracts.md](Documentation~/RuntimeContracts.md).

## Deep runtime contracts

- [Runtime, time, events, masks and root motion](Documentation~/RuntimeContracts.md)

Use the deep contract when a change touches Playable ownership, tick semantics, native buffers, event sweep bounds,
root-motion arbitration or required Unity callback order.

## Performance and capacity

The package caps layers at 8 and each layer at 8 playback slots. `AnimationRuntimeLimits` fixes layer, event-sweep and
event-queue ceilings. `Commit` walks occupied slots and skips graph evaluation when nothing is dirty.

The Evidence assembly covers the following boundaries:

- `Playback` stays within one 64-byte cache line.
- The fixed hot/cold slot footprint remains 188 bytes.
- Warm commits do not allocate when diagnostics and callbacks do not allocate.
- Event queues grow to the configured limit and retain capacity until `TrimEventBuffers()`.
- Full-range graphs do not allocate range tables; exact soft-mask graphs allocate compact binding arrays only.

Do not infer frame-time budgets from these structural guarantees. Measure the target scene and hardware through the
Evidence suite.

## Diagnostics and limits

Use `GetStats()` and `CopyPlaybackSnapshots()` to read runtime state without allocating:

```csharp
AnimationRuntimeStats stats = _graph.GetStats();
var snapshots = new AnimationPlaybackSnapshot[8];
int count = _graph.CopyPlaybackSnapshots(0, snapshots);
```

`IAnimationDiagnostics` gates message formatting. `LoggingAnimationDiagnostics` routes messages through
`CycloneGames.Logging`.

The Play Mode Runtime panel can inspect playbacks, playable reuse, dropped requests, pose hash and callback phases.
The panel remains available when Console diagnostics are disabled.

## Optional integrations

| Package | Responsibility |
| --- | --- |
| `CycloneGames.AnimationRuntime.AssetManagement` | Resolves clips through AssetManagement scopes and leases |
| `CycloneGames.AnimationRuntime.Networking` | Projects authoritative animation intent into a local graph |
| `CycloneGames.AnimationRuntime.Timeline` | Drives a runtime tree from a Unity Timeline track |

Release order for resolved clips is:

1. Stop playback.
2. Call `ClearCachedPlayables()`.
3. Release clip leases or close the asset scope.
4. Dispose the graph or return the caller-owned tree.

## Validation

The package test assemblies are:

```text
CycloneGames.AnimationRuntime.Tests.Editor
CycloneGames.AnimationRuntime.Tests.Evidence
CycloneGames.AnimationRuntime.Tests.PlayMode
```

Run them through the Unity Test Framework. The Wave 8 validation record contains the exact batchmode commands, exit
codes, test counts and artifacts.
