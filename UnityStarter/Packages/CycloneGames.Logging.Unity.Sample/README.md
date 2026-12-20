# CycloneGames.Logging.Unity.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.Logging.Unity`. Package ID: `com.cyclone-games.logging.unity.sample`.

## Contents

- `Samples/CycloneGames.Logging.Unity.Samples.asmdef` - sample assembly (`autoReferenced: false`).
- `Samples/SampleScene.unity` - sample scene.
- `Samples/LoggingSample.cs` - sample producer using the project-owned bootstrap.
- `Samples/LoggingPerformanceTest.cs` - finite mixed-severity load generator.
- `Samples/LoggingPoolMonitor.cs` - pipeline queue and idle-pool monitor.
- `Samples/LoggingBenchmark.cs` - logging comparison harness.
- `Samples/Diagnostics/LoggingSamplesLog.cs` - sample log channel factory.
- `Samples/README.md` - setup and usage.

## Dependencies

- `com.cyclone-games.logging.unity`
- `com.cyclone-games.logging`
- `com.cyclone-games.logging.pipeline`

## Usage

Add an explicit reference to `CycloneGames.Logging.Unity.Samples` and open `Samples/SampleScene.unity` in Play mode. See [Samples/README.md](Samples/README.md) for setup and the [Logging.Unity README](../CycloneGames.Logging.Unity/README.md) for core API details.
