# CycloneGames.GameplayFramework.Sample.StrangeIoC

English | [简体中文](README.SCH.md)

StrangeIoC composition sample for `CycloneGames.GameplayFramework`. Package ID: `com.cyclone-games.gameplay-framework.sample.strangeioc`.

## Contents

- `Samples/Sample.StrangeIoC/CycloneGames.GameplayFramework.Sample.StrangeIoC.asmdef` - sample assembly (`autoReferenced: false`, gated by `CYCLONEGAMES_HAS_FACTORY`).
- `Samples/Sample.StrangeIoC/` - `StrangeIoCSampleBootstrapper`, `StrangeIoCSampleMainContext`, `StrangeIoCSampleLaunchCommand`, `StrangeIoCSampleObjectSpawner`, `StrangeIoCSampleGameMode`, and `StrangeIoCSampleActorLifetime`.
- `Samples/Sample.StrangeIoC/Scene/StrangeIoCSampleScene.unity` - sample scene.
- `Samples/Sample.StrangeIoC/Prefabs/`, `Resources/StrangeIoCWorldSettings.asset` - sample prefabs and `WorldSettings` asset.
- `Samples/Sample.StrangeIoC/Diagnostics/StrangeIoCSampleLog.cs` - sample log channel (`CycloneGames.GameplayFramework.Sample.StrangeIoC`).

## Dependencies

- `com.cyclone-games.gameplay-framework`
- `com.cyclone-games.factory`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

Requires the StrangeIoC plugin at `Assets/ThirdParty/StrangeIoC/StrangeIoC.asmdef`.

## Usage

Add an explicit reference to `CycloneGames.GameplayFramework.Sample.StrangeIoC` and open `Samples/Sample.StrangeIoC/Scene/StrangeIoCSampleScene.unity`. See the [GameplayFramework README](../CycloneGames.GameplayFramework/README.md) for core API details.
