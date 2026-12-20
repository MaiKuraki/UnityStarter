# CycloneGames.Cheat.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.Cheat`. Package ID: `com.cyclone-games.cheat.sample`.

## Contents

- `Samples/CycloneGames.Cheat.Sample.asmdef` - sample assembly (`autoReferenced: false`).
- `Samples/SampleScene.unity` - scene with the benchmark and multi-router sample components.
- `Samples/MultiRouterSampleRunner.cs` - owns private UI and gameplay routers and routes commands per domain.
- `Samples/CheatSampleBenchmark.cs` - benchmark reporting timing and allocation per command.
- `Samples/CheatSampleGameData.cs` - sample payload struct.
- `Samples/Diagnostics/CheatSampleLog.cs` - sample log channel (`CycloneGames.Cheat.Sample` category).

## Dependencies

- `com.cyclone-games.cheat`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`
- `jp.hadashikick.vitalrouter.unity`

## Usage

Add an explicit reference to `CycloneGames.Cheat.Sample`, define `ENABLE_CHEAT` to enable runtime dispatch, and open `Samples/SampleScene.unity` in Play mode. See the [Cheat README](../CycloneGames.Cheat/README.md) for core API details.
