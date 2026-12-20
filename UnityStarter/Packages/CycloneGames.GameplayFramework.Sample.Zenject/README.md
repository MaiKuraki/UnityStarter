# CycloneGames.GameplayFramework.Sample.Zenject

English | [简体中文](README.SCH.md)

Zenject sample for `CycloneGames.GameplayFramework`. Package ID: `com.cyclone-games.gameplay-framework.sample.zenject`.

## Contents

- `Samples/Sample.Zenject/CycloneGames.GameplayFramework.Sample.Zenject.asmdef` - sample assembly (`autoReferenced: false`, requires `CYCLONEGAMES_HAS_FACTORY`).
- `Samples/Sample.Zenject/` - `ZenjectSampleSceneContext`, `ZenjectSampleSceneInstaller`, `ZenjectSampleObjectSpawner`, `ZenjectSampleActorLifetime`, `ZenjectSampleGameMode`, and `ZenjectSampleSceneLogic`.
- `Samples/Sample.Zenject/Scene/ZenjectSampleScene.unity` - sample scene.
- `Samples/Sample.Zenject/Prefabs/`, `Resources/ZenjectSampleWorldSettings.asset` - prefabs and `WorldSettings` asset.
- `Samples/Sample.Zenject/Diagnostics/ZenjectSampleLog.cs` - log channel (`CycloneGames.GameplayFramework.Sample.Zenject`).

## Dependencies

- `com.cyclone-games.gameplay-framework`
- `com.cyclone-games.factory`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

Requires `com.svermeulen.extenject` for the `Zenject` assembly.

## Usage

Reference `CycloneGames.GameplayFramework.Sample.Zenject` explicitly and open `Samples/Sample.Zenject/Scene/ZenjectSampleScene.unity`. Core API: [GameplayFramework README](../CycloneGames.GameplayFramework/README.md).
