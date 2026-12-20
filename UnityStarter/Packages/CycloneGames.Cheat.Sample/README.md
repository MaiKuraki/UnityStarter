# CycloneGames.Cheat.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.Cheat`. The package ID is
`com.cyclone-games.cheat.sample`; its version matches the core package.

## Contents

- `Samples/CycloneGames.Cheat.Sample.asmdef` - sample assembly (`autoReferenced: false`).
- `Samples/SampleScene.unity` - runnable scene with the benchmark and multi-router sample components.
- `Samples/MultiRouterSampleRunner.cs` - sample runner that owns private UI and gameplay routers and routes commands per domain.
- `Samples/CheatSampleBenchmark.cs` - publishing benchmark component that reports timing and allocation per command.
- `Samples/CheatSampleGameData.cs` - sample payload struct.
- `Samples/Diagnostics/CheatSampleLog.cs` - sample log channel using the `CycloneGames.Cheat.Sample` category.

## Dependencies

- `com.cyclone-games.cheat`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`
- `jp.hadashikick.vitalrouter.unity`

The package declares no optional integration dependencies.

## Usage

The sample assembly keeps the name `CycloneGames.Cheat.Sample` and is not auto-referenced. Add an explicit
reference to it from the consuming assembly, define `ENABLE_CHEAT` to enable runtime dispatch, and open
`Samples/SampleScene.unity` in Play mode. See the [Cheat README](../CycloneGames.Cheat/README.md) for core API details.
