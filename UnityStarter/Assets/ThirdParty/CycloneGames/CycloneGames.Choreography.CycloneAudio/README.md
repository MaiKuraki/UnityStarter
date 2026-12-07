# CycloneGames.Choreography.CycloneAudio

English | [简体中文](README.SCH.md)

## Features and Boundaries

This optional provider drives CycloneGames.Audio events from Choreography audio samples.
`CycloneAudioProvider` maps `AudioEvent`, `BackendCue` and generic audio resources to the existing
`IAudioService`.

The package tracks duration-spanning or looping voices, forwards weight changes as volume and
exposes a bounded active-handle count. It does not load banks, own audio clip bytes or replace
CycloneGames.Audio routing and cache policy.

## Installation

Install `com.cyclone-games.choreography.cyclone-audio` in Unity `2022.3.0f1` or newer. The current
project uses Unity `2022.3.62f3`.

| Item | Value |
| --- | --- |
| UPM package | `com.cyclone-games.choreography.cyclone-audio` |
| Runtime assembly | `CycloneGames.Choreography.CycloneAudio` |
| Direct dependencies | `com.cyclone-games.choreography`, `com.cyclone-games.audio`, `com.cyclone-games.logging` |
| Runtime namespace | `CycloneGames.Choreography.CycloneAudio` |

The Runtime assembly references `CycloneGames.Choreography.Core`,
`CycloneGames.Choreography.Interaction`, `CycloneGames.Audio.Runtime` and
`CycloneGames.Logging.Core`.

## Quick Start

Create the provider once, register it as the Choreography audio provider and stop tracked voices
during host shutdown. The following code runs in the Runtime context:

```csharp
using CycloneGames.Choreography;
using CycloneGames.Choreography.CycloneAudio;

var audio = new CycloneAudioProvider(
    audioService,
    emitter,
    bankState: new AudioManagerBankState(),
    maximumActiveHandleCount: 1_024);

var registry = new ChoreographyProviderRegistry();
registry.RegisterAudio(audio);

// Stop tracked voices before destroying the scheduler or audio service.
audio.StopAll();
```

For scene-driven setup, add `CycloneAudioProviderBehaviour` to the scheduler hierarchy. Its
`Emitter` field selects the GameObject passed to `IAudioService.PlayEvent`. An empty field uses
the component GameObject.

## Core Concepts

The provider resolves an event name from `ChoreographyResourceReference.Address`. If the address
is empty, it uses `ChoreographyClip.Id`.

Banks remain owned by the host audio setup. When an `ICycloneAudioBankState` is supplied,
`ChoreographyResourceReference.Group` is checked before playback. The default
`AudioManagerBankState` scans the banks returned by `AudioManager.GetLoadedBanks`.

Only clips with a duration or loop are retained in the voice table. Untracked one-shot events
still receive their initial weight as volume but are not updated or stopped through `EndClip`.

## First Workflow

1. Load the required CycloneGames.Audio banks.
2. Provide an initialized `IAudioService`.
3. Choose the emitter GameObject.
4. Create `CycloneAudioProvider` with a bounded active-handle count.
5. Register the provider with `ChoreographyProviderRegistry`.
6. Start a Choreography asset with an audio track.
7. Let `BeginClip`, `UpdateClip` and `EndClip` drive event playback.
8. Call `StopAll` before destroying the provider host.

See [Runtime contracts](Documentation~/RuntimeContracts.md) for voice identity, bank validation
and teardown rules.

## Lifecycle and Threading

All provider methods are main-thread-affine because `IAudioService` and Unity emitter objects are
main-thread state. The component stops tracked events on destruction by default.

The scene component tries an explicitly assigned service first and falls back to
`AudioManager.Instance`. A missing service suppresses playback and logs one warning.

## Performance and Capacity

The default active-handle ceiling is `1_024`; the absolute limit is `65_536`. Begin, update and
end use a fixed dictionary keyed by instance, playback channel, clip channel and clip id.

New tracked voices allocate dictionary storage. Warning strings are emitted at most once for each
missing-event, missing-bank or unsupported-kind category.

## Diagnostics and Limitations

`GetMemoryStats()` reports active and peak handles, pending and peak requests, playback requests,
successful, failed and rejected requests, and released handles.

Missing event, unloaded bank and unsupported resource kinds fail closed. Playback weight is clamped
to the inclusive range from `0` to `1`.

## Validation

`CycloneGames.Choreography.CycloneAudio.Tests.Editor` checks the explicit log-writer constructor.
The provider's playback and capacity paths require a host-specific `IAudioService` fixture before
adding playback contract tests.
