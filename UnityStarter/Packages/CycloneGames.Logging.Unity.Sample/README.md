# CycloneGames.Logging.Unity.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.Logging.Unity`. The package ID is
`com.cyclone-games.logging.unity.sample`; its version matches the core package.

## Contents

- `Samples/CycloneGames.Logging.Unity.Samples.asmdef` - sample assembly (`autoReferenced: false`).
- `Samples/SampleScene.unity` - runnable scene hosting the example components.
- `Samples/LoggingSample.cs` - minimal producer using the project-owned bootstrap.
- `Samples/LoggingPerformanceTest.cs` - finite mixed-severity load generator.
- `Samples/LoggingPoolMonitor.cs` - pipeline queue and process-wide idle-pool monitor.
- `Samples/LoggingBenchmark.cs` - local comparison harness for logging paths.
- `Samples/Diagnostics/LoggingSamplesLog.cs` - sample log channel factory.
- `Samples/README.md` - setup steps, workflow, ownership, and validation.

## Dependencies

- `com.cyclone-games.logging.unity`
- `com.cyclone-games.logging`
- `com.cyclone-games.logging.pipeline`

The package declares no optional integration dependencies.

## Usage

The sample assembly keeps the name `CycloneGames.Logging.Unity.Samples` and is not auto-referenced. Add an explicit
reference to it from the consuming assembly and open `Samples/SampleScene.unity` in Play mode. See
[Samples/README.md](Samples/README.md) for setup steps and the
[Logging.Unity README](../CycloneGames.Logging.Unity/README.md) for core API details.
