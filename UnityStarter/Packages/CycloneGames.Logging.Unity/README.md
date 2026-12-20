# CycloneGames.Logging.Unity

English | [简体中文](README.SCH.md)

`CycloneGames.Logging.Unity` composes the logging contract and pipeline for Unity. It provides Unity lifecycle integration, a serialized `LoggingSettings` asset, Unity Console delivery, Editor tooling, and build-time overrides.

## Features

- Automatic Unity lifecycle bootstrap before the first scene.
- Optional explicit main-thread initialization.
- Deterministic settings resolution with an optional provider, profile ids, and resolution metadata.
- Threaded or caller-pumped processing based on target and settings.
- Bounded Unity Console handoff with source locations in the Editor.
- Process console, Unity Console, and file sink configuration.
- Edit Mode pipeline ownership with domain-reload handling.
- Fail-closed build-time settings overrides and recovery tooling.

Business assemblies continue to reference only the logging contract.

## Installation and dependencies

| Item | Value |
| --- | --- |
| Package | `com.cyclone-games.logging.unity` `1.0.0` |
| Unity | `2022.3` |
| Verified compilation | `2022.3 LTS`, `6000.0 LTS`, `6000.3 LTS`, `6000.7` (zero warnings/errors) |
| Runtime dependencies | Logging `1.0.0`, Logging.Pipeline `1.0.0` |
| Runtime assembly | `CycloneGames.Logging.Unity` |
| Editor assembly | `CycloneGames.Logging.Unity.Editor` |

The opt-in `CycloneGames.Logging.Unity.Samples` assembly and sample content are not part of this package. They live in the separate [CycloneGames.Logging.Unity.Sample](../CycloneGames.Logging.Unity.Sample/README.md) package with `autoReferenced: false`.

Use this package at the application composition root.

## Quick start

1. Choose `Tools/CycloneGames/Logging/Create Default Settings`.
2. Edit `Assets/Resources/CycloneGames.Logging.Unity/LoggingSettings.asset`.
3. Enable at least one sink.
4. Let automatic bootstrap run, or initialize explicitly on the main thread.

Runtime context:

```csharp
using CycloneGames.Logging.Unity;

LoggingInitializationResult initialized =
    LoggingBootstrap.Initialize(settings);

if (!initialized.IsInitialized)
{
    Debug.LogError($"Logging initialization failed: {initialized.Status}");
}
```

`settings` is a Unity-authored `LoggingSettings` asset or an explicitly supplied instance.

## Core concepts

`LoggingBootstrap` owns the pipeline it creates. `LogRuntime.Writer` remains the only ambient writer slot. Business code writes through `LogChannel` or `ILogWriter`.

Unity Console delivery has two independent boundaries:

1. `LogPipeline` queue limits and overflow policy.
2. `UnityConsoleLogSink` main-thread handoff limits and overflow policy.

A sink registration is successful only when ownership transfers to the owning pipeline. Explicitly constructed sinks remain caller-owned until then.

## First workflow

Write a record and then shut down the owned Unity pipeline:

```csharp
LogChannel log = LogChannel.Create("MyGame.Startup");
log.Info("Startup complete.");

LogPipelineShutdownResult shutdown =
    LoggingBootstrap.Shutdown(LogFlushMode.Buffered);
```

If shutdown is incomplete, release the blocking sink or dependency and call `Shutdown` or `Reinitialize` again. `Reinitialize` never replaces a pipeline that has not finished shutdown.

## Lifecycle and limits

- `Initialize`, `Reinitialize`, and `Shutdown` run on the Unity main thread.
- WebGL Player forces single-thread processing and disables file output.
- Dedicated Server defaults to process console output when settings are absent.
- Runtime settings are copied at initialization and are not written back to the asset.
- Settings resolve from explicit input, an optional provider, the Player build override, the Resources asset, then built-in defaults; `LoggingInitializationResult` reports the source, profile id, and platform adjustments.
- File output is plaintext. Redact secrets before they reach a sink.
- Build overrides are Editor preprocessing inputs, not Player runtime command-line settings.

## Validation

`CycloneGames.Logging.Unity.Tests.Editor` is the current test assembly.

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.Logging.Unity.Tests.Editor' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/logging-unity-editmode'
```

## Samples

- [CycloneGames.Logging.Unity.Sample](../CycloneGames.Logging.Unity.Sample/README.md)
- [Sample workflow and ownership guide](../CycloneGames.Logging.Unity.Sample/Samples/README.md)
- [示例工作流与所有权指南](../CycloneGames.Logging.Unity.Sample/Samples/README.SCH.md)

## Deep references

- [Unity integration reference](Documentation~/UnityIntegrationReference.md)
- [完整中文 Unity Integration 参考](Documentation~/UnityIntegrationReference.SCH.md)
