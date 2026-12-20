# CycloneGames.GameplayFramework.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.GameplayFramework`. The package ID is
`com.cyclone-games.gameplay-framework.sample`; its version matches the core package.

## Contents

- `Samples/Sample.CameraModes/CycloneGames.GameplayFramework.Sample.CameraModes.asmdef` - sample assembly (`autoReferenced: false`) for camera mode examples.
- `Samples/Sample.CameraModes/Scripts/` - `FirstPersonCameraMode`, `OrbitalCameraMode`, `ThirdPersonFollowCameraMode`, and `ThirdPersonCollisionPostProcessor`.
- `Samples/Sample.PureUnity/CycloneGames.GameplayFramework.Sample.PureUnity.asmdef` - sample assembly (`autoReferenced: false`) for the PureUnity sample.
- `Samples/Sample.PureUnity/Scene/UnitySampleScene.unity` - sample scene using `GameplayWorldHost` and `GameplayWorldTerminalCleanupOwner`.
- `Samples/Sample.PureUnity/Prefabs/` - sample prefabs for camera manager, game mode, player controller, player pawn, player state, and spectator pawn.
- `Samples/Sample.PureUnity/Settings/UnitySampleWorldSettings.asset` - `WorldSettings` asset with direct prefab references.
- `Samples/Sample.PureUnity/UnitySampleGameMode.cs`, `UnitySampleRotatingActor.cs` - sample runtime components.
- `Samples/Sample.PureUnity/Diagnostics/GameplayFrameworkSampleLog.cs` - sample log channel facade for the `CycloneGames.GameplayFramework` category.

## Dependencies

- `com.cyclone-games.gameplay-framework`
- `com.cyclone-games.logging`
- `com.unity.mathematics`

## Usage

Add explicit references to `CycloneGames.GameplayFramework.Sample.CameraModes` or
`CycloneGames.GameplayFramework.Sample.PureUnity`. Open
`Samples/Sample.PureUnity/Scene/UnitySampleScene.unity` to run the PureUnity sample, or use the
camera mode components with a `CameraManager`. Core API documentation is in the
[GameplayFramework README](../CycloneGames.GameplayFramework/README.md).
