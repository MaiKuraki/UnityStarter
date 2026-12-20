# CycloneGames.GameplayFramework.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.GameplayFramework`. Package ID: `com.cyclone-games.gameplay-framework.sample`.

## Contents

- `Samples/Sample.CameraModes/CycloneGames.GameplayFramework.Sample.CameraModes.asmdef` - camera mode sample assembly (`autoReferenced: false`).
- `Samples/Sample.CameraModes/Scripts/` - `FirstPersonCameraMode`, `OrbitalCameraMode`, `ThirdPersonFollowCameraMode`, and `ThirdPersonCollisionPostProcessor`.
- `Samples/Sample.PureUnity/CycloneGames.GameplayFramework.Sample.PureUnity.asmdef` - PureUnity sample assembly (`autoReferenced: false`).
- `Samples/Sample.PureUnity/Scene/UnitySampleScene.unity` - PureUnity sample scene with `GameplayWorldHost` and `GameplayWorldTerminalCleanupOwner`.
- `Samples/Sample.PureUnity/Prefabs/` - camera manager, game mode, player controller, player pawn, player state, and spectator pawn prefabs.
- `Samples/Sample.PureUnity/Settings/UnitySampleWorldSettings.asset` - `WorldSettings` asset with direct prefab references.
- `Samples/Sample.PureUnity/UnitySampleGameMode.cs`, `UnitySampleRotatingActor.cs` - sample runtime components.
- `Samples/Sample.PureUnity/Diagnostics/GameplayFrameworkSampleLog.cs` - sample log channel (`CycloneGames.GameplayFramework` category).
- `Tests/Editor/` - EditMode tests for the PureUnity sample scene, prefabs, and `WorldSettings` asset.

## Dependencies

- `com.cyclone-games.gameplay-framework`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`
- `com.unity.mathematics`

## Usage

Add explicit references to `CycloneGames.GameplayFramework.Sample.CameraModes` or `CycloneGames.GameplayFramework.Sample.PureUnity`. Open `Samples/Sample.PureUnity/Scene/UnitySampleScene.unity` to run the PureUnity sample, or use the camera mode components with a `CameraManager`. VContainer samples live in [CycloneGames.GameplayFramework.Sample.VContainer](../CycloneGames.GameplayFramework.Sample.VContainer/README.md). See the [GameplayFramework README](../CycloneGames.GameplayFramework/README.md) for core API details.
