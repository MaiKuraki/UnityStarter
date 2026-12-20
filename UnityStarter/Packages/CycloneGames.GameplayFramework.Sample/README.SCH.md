# CycloneGames.GameplayFramework.Sample

[English](README.md) | 简体中文

`CycloneGames.GameplayFramework` 示例包。包 ID：`com.cyclone-games.gameplay-framework.sample`。

## 内容

- `Samples/Sample.CameraModes/CycloneGames.GameplayFramework.Sample.CameraModes.asmdef` - Camera 示例程序集（`autoReferenced: false`）。
- `Samples/Sample.CameraModes/Scripts/` - `FirstPersonCameraMode`、`OrbitalCameraMode`、`ThirdPersonFollowCameraMode` 与 `ThirdPersonCollisionPostProcessor`。
- `Samples/Sample.PureUnity/CycloneGames.GameplayFramework.Sample.PureUnity.asmdef` - PureUnity 示例程序集（`autoReferenced: false`）。
- `Samples/Sample.PureUnity/Scene/UnitySampleScene.unity` - 包含 `GameplayWorldHost` 与 `GameplayWorldTerminalCleanupOwner` 的 PureUnity 示例场景。
- `Samples/Sample.PureUnity/Prefabs/` - camera manager、game mode、player controller、player pawn、player state 与 spectator pawn 示例 Prefab。
- `Samples/Sample.PureUnity/Settings/UnitySampleWorldSettings.asset` - 使用直接 Prefab 引用的 `WorldSettings` 资产。
- `Samples/Sample.PureUnity/UnitySampleGameMode.cs`、`UnitySampleRotatingActor.cs` - 示例运行时组件。
- `Samples/Sample.PureUnity/Diagnostics/GameplayFrameworkSampleLog.cs` - 示例日志通道（category `CycloneGames.GameplayFramework`）。
- `Tests/Editor/` - 验证 PureUnity 示例场景、Prefab 与 `WorldSettings` 资产的 EditMode 测试。

## 依赖

- `com.cyclone-games.gameplay-framework`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`
- `com.unity.mathematics`

## 使用

显式引用 `CycloneGames.GameplayFramework.Sample.CameraModes` 或 `CycloneGames.GameplayFramework.Sample.PureUnity`。打开 `Samples/Sample.PureUnity/Scene/UnitySampleScene.unity` 运行 PureUnity 示例，或将 Camera 示例组件与 `CameraManager` 配合使用。VContainer 示例位于 [CycloneGames.GameplayFramework.Sample.VContainer](../CycloneGames.GameplayFramework.Sample.VContainer/README.SCH.md)。核心 API 见 [GameplayFramework README](../CycloneGames.GameplayFramework/README.SCH.md)。
