# CycloneGames.GameplayFramework.Sample.VContainer

[English](README.md) | 简体中文

`CycloneGames.GameplayFramework` 的 VContainer 组合示例。包 ID：`com.cyclone-games.gameplay-framework.sample.vcontainer`。

## 内容

- `Samples/Sample.VContainer/CycloneGames.GameplayFramework.Sample.VContainer.asmdef` - 示例程序集（`autoReferenced: false`，约束为 `CYCLONEGAMES_HAS_VCONTAINER` 与 `CYCLONEGAMES_HAS_FACTORY`）。
- `Samples/Sample.VContainer/` - `VContainerSampleLifetimeScope`、`VContainerSampleEntryPoints`、`VContainerSampleObjectSpawner`、`VContainerActorLifetime` 与 `VContainerSampleGameMode`。
- `Samples/Sample.VContainer/Scene/VContainerSampleScene.unity` - 示例场景。
- `Samples/Sample.VContainer/Prefabs/`、`Resources/VContainerSampleWorldSettings.asset` - 示例 Prefab 与 `WorldSettings` 资产。
- `Samples/Sample.VContainer/Diagnostics/VContainerSampleLog.cs` - 示例日志通道（category `CycloneGames.GameplayFramework.Sample.VContainer`）。

## 依赖

- `com.cyclone-games.gameplay-framework`
- `com.cyclone-games.factory`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

安装 `jp.hadashikick.vcontainer` 后示例程序集参与编译。

## 使用

显式引用 `CycloneGames.GameplayFramework.Sample.VContainer`，并打开 `Samples/Sample.VContainer/Scene/VContainerSampleScene.unity`。核心 API 见 [GameplayFramework README](../CycloneGames.GameplayFramework/README.SCH.md)。
