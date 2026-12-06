# CycloneGames.Logging.Pipeline

[English | 简体中文](README.SCH.md)

`CycloneGames.Logging.Pipeline` is the Unity-free backend for `CycloneGames.Logging`. It provides bounded queueing, filtering, sink dispatch, operational statistics, built-in sinks, assertions, and deterministic shutdown.

## Features

- Explicitly owned `LogPipeline` instances.
- Threaded processing for supported players and caller-driven single-thread processing for WebGL-style hosts.
- Bounded message count, retained characters, per-field lengths, and filter budgets.
- `DropNewest`, `DropOldest`, and bounded `Block` admission policies.
- Copy-on-write category filters.
- Fault-isolated sinks with quarantine and retry-aware disposal.
- Console and UTF-8 file sinks.
- Pipeline, memory-pool, and sink statistics.
- Buffered and durable flush requests where a sink supports them.

## Installation and dependencies

| Item | Value |
| --- | --- |
| Package | `com.cyclone-games.logging.pipeline` `1.0.0` |
| Unity | `2022.3` |
| Runtime dependency | `com.cyclone-games.logging` `1.0.0` |
| Assembly | `CycloneGames.Logging.Pipeline` |
| Engine dependency | None |

Business assemblies should reference `CycloneGames.Logging.Core`. Pure C# hosts and application composition roots reference this package directly.

## Quick start

Runtime context:

```csharp
using CycloneGames.Logging;
using CycloneGames.Logging.Pipeline;

var options = new LogPipelineOptions
{
    MaxQueuedMessages = 4096,
    MaxQueuedCharacters = 2 * 1024 * 1024,
    OverflowPolicy = LogQueueOverflowPolicy.DropNewest,
    CriticalSeverity = LogSeverity.Error
};

LogPipeline pipeline = LogPipelineFactory.CreateThreaded(options);
var consoleSink = new ConsoleLogSink();
LogSinkRegistrationResult registered = pipeline.RegisterSink(
    consoleSink,
    LogSinkRegistrationMode.UniqueExactType);

if (!registered.IsRegistered)
{
    if (registered.CallerRetainsOwnership)
    {
        consoleSink.Dispose();
    }

    pipeline.Shutdown();
    throw new InvalidOperationException("Console sink registration failed.");
}

if (!LogRuntime.TryInstallWriter(pipeline))
{
    pipeline.Shutdown();
    throw new InvalidOperationException("Another writer is installed.");
}
```

Inspect the shutdown result and retry when ownership remains incomplete.

## Core concepts

| Concept | Owner | Contract |
| --- | --- | --- |
| `ILogWriter` | Producer reference | Never disposed by a business producer |
| `LogPipeline` | Composition root | Owns processing state and successfully registered sinks |
| `ILogSink.Emit` | Pipeline after registration | Receives a borrowed `LogEvent` that must not be retained |

Use `LogPipelineFactory` so the processing model is explicit. `CreateThreaded` is unavailable in WebGL players. `CreateSingleThreaded` delivers records only when the owner calls `Pump` or shuts the pipeline down.

## First workflow

Write through the installed writer, remove the exact instance, and shut down:

```csharp
LogChannel log = LogChannel.Create("CycloneGames.Host");
log.Info("Host started.");

LogRuntime.TryResetWriter(pipeline);
LogPipelineShutdownResult shutdown =
    pipeline.Shutdown(LogFlushMode.Buffered, timeoutMs: 2000);
```

If `shutdown.IsComplete` is false, keep the pipeline and retry after releasing the blocking sink or dependency.

## Lifecycle and limits

- Stop producers before shutdown.
- Remove the exact pipeline from `LogRuntime.Writer` only after stopping new installation attempts.
- A registration result decides sink ownership.
- `RemoveSink` transfers ownership back only when it returns `true`.
- `Dispose` invokes a default shutdown but cannot make an incomplete shutdown successful.
- A finite queue can drop records even when critical capacity is present.
- A thread-safe sink still needs an explicitly owned handoff before touching Unity APIs.

## Validation

- `CycloneGames.Logging.Pipeline.Tests.Editor`
- `CycloneGames.Logging.Pipeline.Tests.Performance`

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.Logging.Pipeline.Tests.Editor;CycloneGames.Logging.Pipeline.Tests.Performance' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/logging-pipeline-editmode'
```

## Deep references

- [Pipeline reference](Documentation~/PipelineReference.md)
- [完整中文 Pipeline 参考](Documentation~/PipelineReference.SCH.md)
