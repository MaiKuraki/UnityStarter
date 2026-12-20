# CycloneGames.Factory.Sample.VContainer

[English](README.md) | 简体中文

`CycloneGames.Factory` 的 VContainer 依赖注入示例。包 ID：`com.cyclone-games.factory.sample.vcontainer`。

## 内容

- `Samples/DI.VContainer/CycloneGames.Factory.Samples.VContainer.asmdef` - 示例程序集（`autoReferenced: false`，约束为 `CYCLONEGAMES_HAS_VCONTAINER`）。
- `Samples/DI.VContainer/ObjectPoolSampleLifetimeScope.cs`、`VContainerSampleObjectSpawner.cs` - 作用域注册与 `IUnityObjectSpawner`。
- `Samples/DI.VContainer/ObjectPoolSampleEnemy.cs`、`OjbectPoolSamplePlayerController.cs` - 池化 enemy 与示例 controller。
- `Samples/DI.VContainer/Diagnostics/FactoryVContainerSamplesLog.cs` - 示例日志通道（category `CycloneGames.Factory.Samples.VContainer`）。

## 依赖

- `com.cyclone-games.factory`
- `com.cyclone-games.logging`

安装 `jp.hadashikick.vcontainer` 后示例程序集参与编译。

## 使用

显式引用 `CycloneGames.Factory.Samples.VContainer`。核心 API 见 [Factory README](../CycloneGames.Factory/README.SCH.md)。
