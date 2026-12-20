# Runtime contracts

`CycloneAudioProvider` is a bridge from Choreography samples to `IAudioService`. It owns tracked
voice records, not audio banks or backend audio memory.

## Constructor policy

The public constructor overloads support these combinations:

| Service | Emitter | Bank state | Log writer | Active ceiling |
| --- | --- | --- | --- | --- |
| required | required | optional | default channel | `1_024` |
| required | required | optional | default channel | explicit |
| required | required | optional | explicit | `1_024` |
| required | required | optional | explicit | explicit |

The explicit ceiling must be positive and no greater than `65_536`. The scene component uses the
default ceiling.

## Event resolution

`AudioEvent`, `BackendCue` and `Generic` references are accepted. The event name is
`ChoreographyResourceReference.Address` when non-empty; otherwise it is
`ChoreographyClip.Id`.

An optional `ICycloneAudioBankState` checks `ChoreographyResourceReference.Group`. A missing bank
rejects playback before `IAudioService.PlayEvent` is called.

## Voice identity

The provider tracks a voice only when `ChoreographyClip.HasDuration` is true or the clip loops.
The voice key contains:

- instance id;
- playback channel;
- clip channel;
- clip id.

Replacing an existing key stops the previous tracked voice only after the replacement event starts
successfully. `UpdateClip` applies clamped sample weight as volume. `EndClip` removes and stops the
matching tracked voice.

## Capacity and diagnostics

The active-handle ceiling counts tracked voices. A new voice at the ceiling is rejected and counted
in both failed and rejected request totals. `StopAll` stops every tracked voice and clears the
table.

`ChoreographyCycloneAudioMemoryStats` contains bridge counters only. Bank memory, clip bytes and
backend voices remain owned by CycloneGames.Audio.

## Component lifecycle

`CycloneAudioProviderBehaviour` can be discovered as `IAudioProvider`. On destruction it stops
tracked events when `StopTrackedEventsOnDestroy` is enabled.

All playback calls and destruction require the Unity main thread.
