# CycloneGames.GameplayFramework.Sample.Zenject

[English](README.md) | 简体中文

`CycloneGames.GameplayFramework` 的 Zenject 示例。包 ID：`com.cyclone-games.gameplay-framework.sample.zenject`。

## 内容

- `Samples/Sample.Zenject/CycloneGames.GameplayFramework.Sample.Zenject.asmdef` - 示例程序集（`autoReferenced: false`，需要 `CYCLONEGAMES_HAS_FACTORY`）。
- `Samples/Sample.Zenject/` - `ZenjectSampleSceneContext`、`ZenjectSampleSceneInstaller`、`ZenjectSampleObjectSpawner`、`ZenjectSampleActorLifetime`、`ZenjectSampleGameMode` 与 `ZenjectSampleSceneLogic`。
- `Samples/Sample.Zenject/Scene/ZenjectSampleScene.unity` - 示例场景。
- `Samples/Sample.Zenject/Prefabs/`、`Resources/ZenjectSampleWorldSettings.asset` - Prefab 与 `WorldSettings` 资产。
- `Samples/Sample.Zenject/Diagnostics/ZenjectSampleLog.cs` - 日志通道（category `CycloneGames.GameplayFramework.Sample.Zenject`）。

## 依赖

- `com.cyclone-games.gameplay-framework`
- `com.cyclone-games.factory`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

需要 `com.svermeulen.extenject` 提供 `Zenject` 程序集。

## 使用

显式引用 `CycloneGames.GameplayFramework.Sample.Zenject`，并打开 `Samples/Sample.Zenject/Scene/ZenjectSampleScene.unity`。核心 API 见 [GameplayFramework README](../CycloneGames.GameplayFramework/README.SCH.md)。
