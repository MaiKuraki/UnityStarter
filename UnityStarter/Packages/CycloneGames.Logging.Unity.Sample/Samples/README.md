# CycloneGames.Logging.Unity Samples

English | [简体中文](README.SCH.md)

Samples for `CycloneGames.Logging.Unity`: a producer example, finite load generator, queue and pool monitor, comparison harness, and custom sink example. The scripts compile into `CycloneGames.Logging.Unity.Samples` (`autoReferenced: false`).

## Contents

| File | Purpose | Ownership or side effect |
| --- | --- | --- |
| `Diagnostics/LoggingSamplesLog.cs` | Sample categories and `LogChannel` creation | Centralizes sample channel construction |
| `LoggingSample.cs` | Producer using the project-owned bootstrap | Produces three records; owns no backend |
| `LoggingPerformanceTest.cs` | Finite mixed-severity load with cached state builders | Temporarily changes minimum severity and may register a file sink; restores/removes both on destroy |
| `LoggingPoolMonitor.cs` | Pipeline queue and process-wide idle-pool statistics | Runs a bounded burst two seconds after attach |
| `LoggingBenchmark.cs` | Comparison of disabled, no-sink, pipeline, burst, file, and Unity Console paths | Owns one explicit single-threaded pipeline per case, forces GC, performs I/O, and writes a report |
| `SampleScene.unity` | Sample host scene | `Benchmark` is active; `LoggingSample` and `PerformanceTest` are inactive |

`LoggingPoolMonitor` is not in the scene. Add it to a temporary GameObject when needed.

## Setup

1. Open `UnityStarter/Packages/CycloneGames.Logging.Unity.Sample/Samples/SampleScene.unity`.
2. Create or verify `Assets/Resources/CycloneGames.Logging.Unity/LoggingSettings.asset`.
3. Keep only one of `Benchmark`, `LoggingSample`, or `PerformanceTest` active.
4. Enter Play Mode.

`Benchmark` forces full garbage collections and performs file and Console I/O.

## Producer sample

Disable `Benchmark`, enable the `LoggingSample` GameObject, and enter Play Mode:

```csharp
private static readonly LogChannel Log = LoggingSamplesLog.Channel;

private void Start()
{
    Log.Info("Logging sample started.");
    Log.Warning("This is a warning example.");
    Log.Error("This is an error example.");
}
```

Records appear when `LoggingSettings` admits the severity and `CycloneGames.Logging.Sample` category and a sink is active. Unity Console output includes a source location when `UnityConsoleLogSink` is active. The component does not initialize, replace, flush, or shut down the process writer.

## Deferred message formatting

An interpolated string is created before the backend can reject it:

```csharp
Log.Debug($"Entity {entityId} updated.");
```

Use state and a static or cached delegate on measured paths:

```csharp
Log.Debug(
    entityId,
    static (value, builder) => builder.Append("Entity ").Append(value).Append(" updated."));
```

The pipeline invokes the builder after severity, category, active-sink, lifecycle, and queue-reservation checks pass.

## Load generator

Disable the other scenarios and enable `PerformanceTest`. `LoggingPerformanceTest`:

1. requires the current `LogRuntime.Writer` to be a `LogPipeline`;
2. creates `Application.temporaryCachePath/CycloneGames.Logging/LoadExample.log` outside WebGL Player builds;
3. registers that sink with `RegisterSink(UniqueExactType)` and disposes it immediately if registration leaves ownership with the sample;
4. stores the prior `MinimumSeverity`, then selects `Trace`;
5. submits 10,000 records, up to six per frame across all active severities;
6. restores the prior minimum severity when the run completes, the component is disabled, or the object is destroyed;
7. disposes the temporary file sink after `RemoveSink(...)=true` transfers ownership back, and retries cleanup on later completion frames when quiescence times out.

The displayed duration measures frame-distributed submission, not completed sink delivery or persistence. Inspect `LogPipeline.GetStatistics()`, `FileLogSink.Statistics`, `UnityConsoleLogSink.GetStatistics()`, and `temporaryCachePath` files when interpreting the run.

WebGL skips the file sink. Disabling or destroying the component attempts idempotent cleanup.

## Queue and pool monitor

Add `LoggingPoolMonitor` to a temporary GameObject. After two seconds it submits `BurstLogCount` `Info` records, then reports once per `MonitorIntervalSeconds`. Its context menu also has `Run Bounded Burst Example` and `Show Logging Statistics`.

The report includes current and peak pipeline queue message occupancy, retained-character occupancy, total pipeline drops, retained and peak cached `LogEvent` and `StringBuilder` counts, and pool misses. The burst is subject to the active pipeline's count/character limits, reserved critical capacity, and overflow policy.

## Comparison harness

Enable only `Benchmark`. `LoggingBenchmark` creates an explicit single-threaded `LogPipeline` for each case and binds a `LogChannel` directly to it. It does not replace or stop the project-owned ambient writer.

The harness warms pools, then measures:

- filtered generic-state records;
- a pipeline with no sink;
- pipeline string, capturing-builder, and generic-state builder cases using `NullLogSink`;
- a generic-state burst without intermediate pumping;
- file output outside WebGL Player builds;
- Unity Console handoff.

It writes UTF-8 without BOM files under `Application.temporaryCachePath/CycloneGames.Logging/`:

- `LoggingBenchmarkReport.txt`;
- `LoggingBenchmarkFile.log`.

Each pipeline is shut down with a five-second buffered budget before the next case. The report includes elapsed time, microseconds per record, records per second, current-thread allocations when available, Gen0 count, pool misses/discards, and pipeline drops. Cases perform different work and iteration counts, and GC is forced between cases.

Use `CycloneGames.Logging.Pipeline.Tests.Performance` for package regression cases.

## Custom sink example

A sink receives a borrowed `LogEvent` valid only until `Emit` returns:

```csharp
using System.Text;
using CycloneGames.Logging;
using CycloneGames.Logging.Pipeline;

public sealed class ExampleSink : ILogSink
{
    private readonly object _syncRoot = new object();
    private readonly StringBuilder _scratch = new StringBuilder(256);

    public void Emit(LogEvent logEvent)
    {
        lock (_syncRoot)
        {
            _scratch.Clear();
            logEvent.AppendMessageTo(_scratch, escapeControlCharacters: true);
            // Consume or copy bounded data before returning.
        }
    }

    public void Dispose()
    {
    }
}
```

Do not retain `LogEvent`. Handoffs must copy bounded data and own their count/character limits, overflow policy, thread affinity, flush behavior, and shutdown.

## Ownership

- `LoggingBootstrap` owns the ambient Unity pipeline it creates.
- `LoggingSample` only produces records.
- `LoggingPerformanceTest` owns a new file sink until successful registration transfers it to the ambient pipeline.
- Only a successful `RemoveSink` transfers that file sink back for caller disposal.
- `LoggingPerformanceTest` restores the minimum severity it changed.
- `LoggingBenchmark` owns every explicit pipeline and sink it creates and calls `Shutdown` before discarding them.
- No sample accesses a global pipeline singleton; ambient observation uses `LogRuntime.Writer`.

## Output and cleanup

| Output | Persistence | Cleanup |
| --- | --- | --- |
| Unity Console records | Editor/Player dependent | Clear through the Console |
| `LoadExample.log` | UTF-8 in `temporaryCachePath` | Delete after `PerformanceTest` teardown |
| `LoggingBenchmarkReport.txt` | UTF-8 in `temporaryCachePath` | Delete after inspection |
| `LoggingBenchmarkFile.log` | UTF-8 in `temporaryCachePath` | Delete after benchmark shutdown |

Do not commit temporary outputs.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| No sample records | Check an active sink, `minimumSeverity`, `categoryFilter`, and bootstrap initialization |
| Load sample disables itself | Confirm `LogRuntime.Writer` is a `LogPipeline` owned by the Unity bootstrap |
| Drop counters increase | Inspect pipeline queue count and character peaks before changing capacity |
| WebGL creates no sample file | Expected; the file path is excluded for WebGL Player |
| Allocation counter unavailable or zero | Use Profiler and target tools |
| Timing is unstable | Reduce unrelated Editor/Console work and measure in a Player |

For lifecycle, build overrides, platform behavior, persistence, and validation, see the [Logging.Unity README](../../CycloneGames.Logging.Unity/README.md).
