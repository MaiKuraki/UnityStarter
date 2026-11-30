# CycloneGames.Choreography.NetworkClock

[English | 简体中文](README.SCH.md)

| | |
| --- | --- |
| Assemblies | `CycloneGames.Choreography.NetworkClock`, `CycloneGames.Choreography.NetworkClock.Networking` |
| Dependencies | `CycloneGames.Choreography.Core`; the adapter assembly additionally references `CycloneGames.Networking.Core` |
| Engine references | none |
| Adapter gate | `CYCLONEGAMES_HAS_NETWORKING`, emitted by `versionDefines` for `com.cyclone-games.networking` `[1.0.0,2.0.0)` |

## 1. Scope

Drives `ChoreographyScheduler` playback from an authority-aligned clock. The core assembly references
only `CycloneGames.Choreography.Core`: a host supplies clock samples through
`IChoreographyNetworkTimeProvider`, and the source converts them into section-local time consumed by
`ExternalSectionClockDriver`. The adapter is a separate assembly, so the core can be used without it.

`CycloneGames.Choreography.NetworkClock` compiles unconditionally. The adapter assembly is gated by
`CYCLONEGAMES_HAS_NETWORKING` and compiles only when `com.cyclone-games.networking` is installed as a
package in the `[1.0.0,2.0.0)` range.

Clock estimation, RTT compensation, and smoothing are owned by the provider. This package maps time only;
it does not send messages, replicate playheads, or stop playback.

## 2. Contract

```csharp
public interface IChoreographyNetworkTimeProvider
{
    bool TryGetTime(out ChoreographyNetworkTime time);
}
```

`ChoreographyNetworkTime` is a value type carrying `ServerSeconds`, `TickIndex`, and `TickRate`.
Non-finite seconds and non-positive rates are sanitized at construction. `TickIndex = -1` and
`TickRate = 0` describe a provider without a tick domain. Returning `false` means the authority clock
is currently unavailable.

## 3. Time mapping

`ChoreographyNetworkClockSource` is constructed with the authority clock value at which this playback
starts. For each evaluation:

```text
elapsed     = max(0, ServerSeconds - StartServerSeconds)
timeline    = elapsed * ClockState.Speed
sectionTime = clamp(timeline - ClockState.SectionStart, 0, ClockState.SectionDuration)
```

The driver resolves `ChoreographyTimelineStep.FromAbsolute(ClockState.SectionStart + sectionTime, ...)`.
`SourceTime` carries the raw authority seconds; `TickIndex` and `TickRate` are propagated into
`ChoreographyPlaybackSample` for providers that align against a tick domain.

The source keeps no playhead history; the monotonic reference is `ClockState.SectionLocalTime`. Each
evaluation is O(1) and allocation-free.

## 4. Configuration

`ChoreographyNetworkClockOptions` is embedded by value.

| Option | Default | Meaning |
| --- | --- | --- |
| `RewindPolicy` | `Clamp` | `Clamp` holds the playhead when the authority clock falls behind. `Rewind` passes a rewind through within the active section and replays timeline events. |
| `RewindToleranceSeconds` | `0` | Rewinds no larger than this value are treated as clock jitter and clamped regardless of `RewindPolicy`. `0` disables tolerance-based classification. |
| `MaximumAdvanceSecondsPerSample` | `0` | Maximum playhead advance per evaluation in seconds; `0` disables the cap. |

`ChoreographyPlayer` treats a backwards absolute step as a full rewind: cursors reset, active clips stop, and
timeline events are dispatched again. `Clamp` prevents a clock resynchronization from replaying gameplay
markers. A `Rewind` beyond the tolerance stays within the active section, because
`ExternalSectionClockDriver` resolves `SectionStart + LocalTime` with `LocalTime` in
`[0, SectionDuration]`. To seek across sections, the host stops the instance and starts a new playback
with a new anchor.

The advance cap applies on every evaluation, so a large forward resynchronization is absorbed gradually
rather than in one step. It also paces recovery after a `Clamp` hold: without it, the playhead jumps
straight to the authority position once the clock catches up and dispatches every crossed event in one tick.

Invalid `RewindPolicy` values are rejected with `ArgumentOutOfRangeException` at construction.

`Rebase(double startServerSeconds)` re-anchors playback after clock resynchronization or authority
migration. It is owner-thread only; the rewind policy determines whether the playhead waits for the new
anchor to catch up.

## 5. Composition

```csharp
using CycloneGames.Choreography.Core;
using CycloneGames.Choreography.NetworkClock;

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

One source and one driver belong to one playback instance. `ChoreographyPlayRequest.ClockDriver` binds
them at `Play`. Instances hold independent anchors and policies.

## 6. Authoring requirements

`ExternalSectionClockDriver` queries the source only for sections whose
`ChoreographySectionClock.Source` is `External`, `Audio`, `Animation`, or `Timeline`. Other sections
continue with the internal or fixed-frame driver. A timeline driven entirely by the authority clock sets
every section to `External`.

`ChoreographySectionClock.ExternalEndPolicy` governs the unavailable-clock path: `ContinueInternal`
falls back to the outer step, `Hold` freezes the section, and `CompleteSection` / `CompleteTimeline`
end playback.

## 7. Runtime behaviour

- `TryGetSample` never sets `Completed`. Playback lifecycle is owned by the host through
  `ChoreographyScheduler.Stop` or by the timeline reaching `TotalDuration`.
- All steady-state work is value-type arithmetic on the owner thread. There are no locks, delegates,
  subscriptions, static mutable fields, or pooled buffers.
- `ChoreographyNetworkClockSource` is not thread-safe for concurrent `Rebase` and `TryGetSample`. Drive
  both from the thread that ticks the scheduler.

## 8. Networking adapter

`CycloneGames.Choreography.NetworkClock.Networking` references `CycloneGames.Networking.Core` and is
gated by `CYCLONEGAMES_HAS_NETWORKING`. It exposes `ChoreographyNetworkTimeProvider`, which adapts an
`INetworkTimeSource` whose `LocalTimeSeconds` already tracks the authority timeline:

```csharp
using CycloneGames.Choreography.NetworkClock.Networking;

var provider = new ChoreographyNetworkTimeProvider(networkTimeSource);
```

`NetworkTickId` and `NetworkTickRate` are carried through as `TickIndex` and `TickRate`. The adapter does
not perform clock synchronization; an unaligned `INetworkTimeSource` produces an unaligned playback.
`versionDefines` emits the gate for installed packages only, so an asset-style source checkout skips this
assembly while the core assembly remains available.
