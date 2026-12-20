# CycloneGames.GameplayFramework.Sample.StrangeIoC

[English](README.md) | 简体中文

`CycloneGames.GameplayFramework` 的 StrangeIoC 组合示例。包 ID：`com.cyclone-games.gameplay-framework.sample.strangeioc`。

## 内容

- `Samples/Sample.StrangeIoC/CycloneGames.GameplayFramework.Sample.StrangeIoC.asmdef` - 示例程序集（`autoReferenced: false`，约束为 `CYCLONEGAMES_HAS_FACTORY`）。
- `Samples/Sample.StrangeIoC/` - `StrangeIoCSampleBootstrapper`、`StrangeIoCSampleMainContext`、`StrangeIoCSampleLaunchCommand`、`StrangeIoCSampleObjectSpawner`、`StrangeIoCSampleGameMode` 与 `StrangeIoCSampleActorLifetime`。
- `Samples/Sample.StrangeIoC/Scene/StrangeIoCSampleScene.unity` - 示例场景。
- `Samples/Sample.StrangeIoC/Prefabs/`、`Resources/StrangeIoCWorldSettings.asset` - 示例 Prefab 与 `WorldSettings` 资产。
- `Samples/Sample.StrangeIoC/Diagnostics/StrangeIoCSampleLog.cs` - 示例日志通道（category `CycloneGames.GameplayFramework.Sample.StrangeIoC`）。

## 依赖

- `com.cyclone-games.gameplay-framework`
- `com.cyclone-games.factory`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

需要 `Assets/ThirdParty/StrangeIoC/StrangeIoC.asmdef` 中的 StrangeIoC 插件。

## 使用

显式引用 `CycloneGames.GameplayFramework.Sample.StrangeIoC`，并打开 `Samples/Sample.StrangeIoC/Scene/StrangeIoCSampleScene.unity`。核心 API 见 [GameplayFramework README](../CycloneGames.GameplayFramework/README.SCH.md)。
