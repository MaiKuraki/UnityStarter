# CycloneGames.Cheat.Sample

[English](README.md) | 简体中文

`CycloneGames.Cheat` 的示例包。包 ID 为
`com.cyclone-games.cheat.sample`，版本与核心包一致。

## 内容

- `Samples/CycloneGames.Cheat.Sample.asmdef`：示例程序集（`autoReferenced: false`）。
- `Samples/SampleScene.unity`：包含基准测试与多路由示例组件的可运行场景。
- `Samples/MultiRouterSampleRunner.cs`：持有私有 UI 与玩法 Router 并按域路由命令的示例运行器。
- `Samples/CheatSampleBenchmark.cs`：报告单命令耗时与分配量的发布基准测试组件。
- `Samples/CheatSampleGameData.cs`：示例 payload struct。
- `Samples/Diagnostics/CheatSampleLog.cs`：使用 `CycloneGames.Cheat.Sample` 日志分类的示例日志通道。

## 依赖

- `com.cyclone-games.cheat`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`
- `jp.hadashikick.vitalrouter.unity`

本包不声明可选集成依赖。

## 使用

示例程序集保留名称 `CycloneGames.Cheat.Sample`，且不自动引用。消费程序集需要显式引用它，定义 `ENABLE_CHEAT` 以启用运行时分发，并在 Play 模式下打开 `Samples/SampleScene.unity`。核心 API 说明见 [Cheat 文档](../CycloneGames.Cheat/README.SCH.md)。
