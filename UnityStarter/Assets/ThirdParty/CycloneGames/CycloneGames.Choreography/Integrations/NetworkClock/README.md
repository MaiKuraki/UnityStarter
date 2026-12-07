# CycloneGames.Choreography.NetworkClock

English | [简体中文](README.SCH.md)

| | |
| --- | --- |
| Assemblies | `CycloneGames.Choreography.NetworkClock`, `CycloneGames.Choreography.NetworkClock.Networking` |
| Dependencies | `CycloneGames.Choreography.Core`; the adapter also references `CycloneGames.Networking.Core` |
| Engine references | None |
| Adapter define | `CYCLONEGAMES_HAS_NETWORKING` |

## Features and boundaries

This integration drives `ChoreographyScheduler` playback from an authority-aligned clock. The host supplies clock
samples through `IChoreographyNetworkTimeProvider`; `ChoreographyNetworkClockSource` maps them to section-local time
for `ExternalSectionClockDriver`.

Clock estimation, RTT compensation and smoothing remain host responsibilities. This package maps time only. It does
not send messages, replicate playheads or stop playback.

## Installation and dependencies

The core NetworkClock assembly references only `CycloneGames.Choreography.Core` and has no engine references.

The adapter assembly compiles when `com.cyclone-games.networking` is installed in `[1.0.0,2.0.0)`. Unity emits
`CYCLONEGAMES_HAS_NETWORKING` through `versionDefines`; callers do not set the symbol manually.

## Quick start

```csharp
using CycloneGames.Choreography.Core;
using CycloneGames.Choreography.NetworkClock;

// Runtime composition. networkTimeProvider is owned by the host.
var source = new ChoreographyNetworkClockSource(
    networkTimeProvider,
    playCommand.StartServerSeconds,
    new ChoreographyNetworkClockOptions(
        ChoreographyNetworkClockRewindPolicy.Clamp,
        rewindToleranceSeconds: 0.05d,
        maximumAdvanceSecondsPerSample: 0.25d));

var driver = new ExternalSectionClockDriver(
    source,
    ChoreographyClockKind.ExternalAbsolute,
    fallbackFrameRate: 60d);

var request = new ChoreographyPlayRequest(
    channel: 0,
    priority: 0,
    speed: 1d,
    loop: false,
    clockDriver: driver);

int instanceId = scheduler.Play(asset, request);
```

Drive the scheduler from the same owner thread that produces or consumes the authority clock.

## Core concepts

`IChoreographyNetworkTimeProvider.TryGetTime()` returns a `ChoreographyNetworkTime` with `ServerSeconds`, `TickIndex`
and `TickRate`. Non-finite seconds and non-positive rates are sanitized at construction. `TickIndex = -1` and
`TickRate = 0` describe a provider without a tick domain.

For each evaluation:

```text
elapsed     = max(0, ServerSeconds - StartServerSeconds)
timeline    = elapsed * ClockState.Speed
sectionTime = clamp(timeline - ClockState.SectionStart, 0, ClockState.SectionDuration)
```

The driver resolves `ChoreographyTimelineStep.FromAbsolute(ClockState.SectionStart + sectionTime, ...)`.
`SourceTime` carries raw authority seconds. `TickIndex` and `TickRate` are forwarded to
`ChoreographyPlaybackSample`.

`ChoreographyNetworkClockOptions` controls rewind and forward advance:

| Option | Default | Meaning |
| --- | --- | --- |
| `RewindPolicy` | `Clamp` | Hold the playhead when authority time falls behind |
| `RewindToleranceSeconds` | `0` | Treat rewinds at or below this value as jitter |
| `MaximumAdvanceSecondsPerSample` | `0` | Cap forward advance per evaluation; `0` disables the cap |

`Rewind` replays timeline events when a backward step is accepted. `Clamp` prevents clock resynchronization from
replaying gameplay markers. A rewind beyond tolerance stays within the current section; cross-section seeks require a
new playback anchor.

## First workflow

1. Read an authority-aligned `ChoreographyNetworkTime`.
2. Create `ChoreographyNetworkClockSource` with the playback start time.
3. Configure rewind and maximum-advance policy.
4. Wrap the source in `ExternalSectionClockDriver`.
5. Pass the driver through `ChoreographyPlayRequest.ClockDriver`.
6. Tick the scheduler on the provider's owner thread.

`ExternalSectionClockDriver` queries the source only for sections whose clock source is `External`, `Audio`,
`Animation` or `Timeline`. Other sections keep their internal or fixed-frame clock.

## Progressive tutorial

`Rebase(double startServerSeconds)` re-anchors a playback after clock resynchronization or authority migration. It is
owner-thread only. The rewind policy decides whether the playhead waits for the new anchor.

`ChoreographySectionClock.ExternalEndPolicy` controls the unavailable path:

| Policy | Behavior |
| --- | --- |
| `ContinueInternal` | Fall back to the outer step |
| `Hold` | Freeze the current section |
| `CompleteSection` | Complete the current section |
| `CompleteTimeline` | Complete the timeline |

The gated Networking adapter exposes:

```csharp
using CycloneGames.Choreography.NetworkClock.Networking;

var provider = new ChoreographyNetworkTimeProvider(networkTimeSource);
```

`NetworkTickId` and `NetworkTickRate` become `TickIndex` and `TickRate`. The adapter does not align the source; an
unaligned `INetworkTimeSource` produces unaligned playback.

## Lifecycle and threading

- One source and one driver belong to one playback instance.
- Both classes are owner-thread-affine.
- Do not call `Rebase` concurrently with `TryGetSample`.
- Tick the scheduler from the same thread that evaluates the authority sample.
- Stop the scheduler before discarding a source, driver or anchor.

`TryGetSample` never completes playback. The scheduler or host owns playback termination.

## Performance and capacity

Steady-state work is value-type arithmetic on the owner thread. The mapping keeps no input history and reads the
authority clock once per evaluation. The forward cap and rewind tolerance are scalar comparisons.

This integration has no independent frame-time benchmark. Measure it with the complete Choreography scheduler on the
target authority-clock setup.

## Diagnostics and limits

- Invalid `RewindPolicy` values throw `ArgumentOutOfRangeException` at construction.
- Non-finite authority time is sanitized by `ChoreographyNetworkTime`.
- `ContinueInternal` keeps playback moving when an external sample is unavailable.
- `Hold`, `CompleteSection` and `CompleteTimeline` provide explicit failure policies.

The integration does not report RTT or estimate clock drift. Those diagnostics belong to the host provider.

## Optional integrations

The Networking adapter requires `com.cyclone-games.networking`. The core NetworkClock source still compiles when the
adapter package is absent, which lets hosts supply a custom `IChoreographyNetworkTimeProvider`.

## Validation

Current project test assembly:

```text
CycloneGames.Choreography.Tests.Editor
```

The NetworkClock folders do not contain a separate test assembly. Validate this integration by compiling the active
adapter and running the Choreography core suite with the host clock composition. Do not report absent integration
tests as passing.
