# CycloneGames.Factory.Sample.VContainer

English | [简体中文](README.SCH.md)

VContainer dependency injection samples for `CycloneGames.Factory`. Package ID: `com.cyclone-games.factory.sample.vcontainer`.

## Contents

- `Samples/DI.VContainer/CycloneGames.Factory.Samples.VContainer.asmdef` - sample assembly (`autoReferenced: false`, constrained by `CYCLONEGAMES_HAS_VCONTAINER`).
- `Samples/DI.VContainer/ObjectPoolSampleLifetimeScope.cs`, `VContainerSampleObjectSpawner.cs` - scope registration and `IUnityObjectSpawner`.
- `Samples/DI.VContainer/ObjectPoolSampleEnemy.cs`, `OjbectPoolSamplePlayerController.cs` - pooled enemy and sample controller.
- `Samples/DI.VContainer/Diagnostics/FactoryVContainerSamplesLog.cs` - sample log channel (`CycloneGames.Factory.Samples.VContainer`).

## Dependencies

- `com.cyclone-games.factory`
- `com.cyclone-games.logging`

The sample assembly compiles when `jp.hadashikick.vcontainer` is installed.

## Usage

Add an explicit reference to `CycloneGames.Factory.Samples.VContainer`. See the [Factory README](../CycloneGames.Factory/README.md) for core API details.
