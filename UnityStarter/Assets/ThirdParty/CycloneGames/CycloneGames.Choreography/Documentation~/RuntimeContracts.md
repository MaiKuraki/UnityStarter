# Choreography runtime contracts

[简体中文](RuntimeContracts.SCH.md) | [Package README](../README.md)

This document covers the lifecycle, scheduling, preload, clock and ownership contracts behind the package entry.

## Playback lifecycle

`ChoreographyPlayer.Load()` flattens the asset and resets all cursors. It does not start playback.

```text
Idle -> Playing -> Paused -> Playing
                  |
                  +-> Completed
                  +-> Stopped
```

`Play()` is idempotent while already playing. `Pause()` and `Resume()` only change the player status. `Stop()` ends
active clips and event states as interrupted. Reaching the timeline end ends them as completed, unless the playback
context loops.

A backward absolute step performs a full rewind: active state is interrupted, cursors reset, and crossed events are
dispatched again from the new position.

## Tick order

Each playing tick performs these steps in order:

1. Calculate the target time.
2. Handle a backward rewind.
3. Update the current section.
4. Dispatch crossed point events.
5. Begin and update event states.
6. Begin and update clips.
7. Complete or loop at the timeline end.

Clip events are half-open and monotonic during forward playback. A one-shot clip can emit begin and complete in one
tick. A clip whose full span is crossed by a large delta still emits start and completion.

`ChoreographyTimelineStep` carries the clock kind, tick index, source time and absolute or delta mode. Providers receive
those fields in `ChoreographyPlaybackSample`.

## Scheduling

`ChoreographyScheduler` owns multiple players and resolves competition per channel. The strategy decides which active
samples contribute:

| Strategy | Behavior |
| --- | --- |
| `Override` | New playback replaces the channel |
| `Queue` | New playback waits for an active playback to end |
| `Additive` | Active and queued playbacks contribute together |
| `Priority` | Higher-priority playback wins |
| `Blend` | Active samples are weighted for a transition |

`ChoreographySchedulerOptions` immediately rejects work beyond the configured active and queued limits. The retained
player pool is separately bounded. `GetMemoryStats()` exposes rejected counts and high-water values.

Requests on different channels do not compete. Do not use one channel for unrelated actor or presentation features.

## Preload and resource ownership

`PreloadRunner` has three current constructor forms:

| Form | Meaning |
| --- | --- |
| `(provider, diagnostics)` | Default reference, concurrency and asset-scan limits |
| `(provider, diagnostics, referenceLimit, concurrencyLimit)` | Explicit limits; scan ceiling is derived |
| `(provider, diagnostics, referenceLimit, concurrencyLimit, scanLimit)` | Fully explicit limits |

All forms require an `IChoreographyDiagnostics`. `NullChoreographyDiagnostics.Instance` is the explicit no-log option.

`TryBegin()` releases the previous batch, deduplicates references and rejects a batch before backend work when a limit
is exceeded. `Update()` polls active handles. Successful handles remain retained; failed handles are released and
reported.

`ReleaseAll()` releases every active and completed handle and is safe to repeat. The runner does not load before
`Begin` or `TryBegin`.

## Clock ownership

`ChoreographyPlayer` accepts explicit `ChoreographyTimelineStep` values. `SectionClockDriver` selects internal,
fixed-frame or external behavior from the current section. `ExternalSectionClockDriver` delegates authoritative time to
an `IChoreographyExternalClockSource`.

The external source owns clock estimation and smoothing. Choreography only maps the sample to timeline time.

Clock callbacks and scheduler ticks must use one owner thread. The Core classes do not create worker threads or
synchronize concurrent access.

## Event-state transitions

An event state emits:

- `Begin` at or after its start;
- `Update` while active;
- `End` at its end, completion, stop, rewind or loop reset.

`Interrupted` is true for stop and rewind. Natural completion and loop reset use false. The signal carries instance,
section-local time, normalized time, clock kind, tick index and interruption state.

## Provider boundary

Provider methods receive value-type samples and stop records. The package does not catch arbitrary provider failures to
continue playback:

- `OutOfMemoryException` and cancellation remain visible to the host.
- Ordinary diagnostics failures are isolated by `ChoreographyDiagnosticsGuard`.
- A provider must tolerate a failed preload operation without crashing the process.

Provider-specific ownership stays with the provider. Choreography owns timeline state, not the scene resources or
backend handles behind a provider.

## Capacity limits

| Component | Default | Absolute |
| --- | ---: | ---: |
| Scheduler active | 4,096 | 65,536 |
| Scheduler queued | 16,384 | 262,144 |
| Scheduler retained players | 256 | 4,096 |
| Preload references | 4,096 | 65,536 |
| Preload concurrent loads | 256 | 4,096 |
| Preload asset-node scans | 65,536 | 1,048,576 |

The limits prevent unbounded retained work. They do not establish frame-time cost for a particular platform.
