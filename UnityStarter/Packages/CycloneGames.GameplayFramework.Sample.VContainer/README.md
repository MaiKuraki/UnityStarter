# CycloneGames.GameplayFramework.Sample.VContainer

English | [简体中文](README.SCH.md)

VContainer composition samples for `CycloneGames.GameplayFramework`. Package ID: `com.cyclone-games.gameplay-framework.sample.vcontainer`.

## Contents

- `Samples/Sample.VContainer/CycloneGames.GameplayFramework.Sample.VContainer.asmdef` - sample assembly (`autoReferenced: false`, constrained by `CYCLONEGAMES_HAS_VCONTAINER` and `CYCLONEGAMES_HAS_FACTORY`).
- `Samples/Sample.VContainer/` - `VContainerSampleLifetimeScope`, `VContainerSampleEntryPoints`, `VContainerSampleObjectSpawner`, `VContainerActorLifetime`, and `VContainerSampleGameMode`.
- `Samples/Sample.VContainer/Scene/VContainerSampleScene.unity` - sample scene.
- `Samples/Sample.VContainer/Prefabs/`, `Resources/VContainerSampleWorldSettings.asset` - sample prefabs and `WorldSettings` asset.
- `Samples/Sample.VContainer/Diagnostics/VContainerSampleLog.cs` - sample log channel (`CycloneGames.GameplayFramework.Sample.VContainer`).

## Dependencies

- `com.cyclone-games.gameplay-framework`
- `com.cyclone-games.factory`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

The sample assembly compiles when `jp.hadashikick.vcontainer` is installed.

## Usage

Add an explicit reference to `CycloneGames.GameplayFramework.Sample.VContainer` and open `Samples/Sample.VContainer/Scene/VContainerSampleScene.unity`. See the [GameplayFramework README](../CycloneGames.GameplayFramework/README.md) for core API details.
