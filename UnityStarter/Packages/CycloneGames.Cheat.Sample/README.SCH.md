# CycloneGames.Cheat.Sample

[English](README.md) | 简体中文

`CycloneGames.Cheat` 示例包。包 ID：`com.cyclone-games.cheat.sample`。

## 内容

- `Samples/CycloneGames.Cheat.Sample.asmdef` - 示例程序集（`autoReferenced: false`）。
- `Samples/SampleScene.unity` - 包含基准测试与多路由示例组件的场景。
- `Samples/MultiRouterSampleRunner.cs` - 持有私有 UI 与玩法 Router，并按域路由命令。
- `Samples/CheatSampleBenchmark.cs` - 报告单条命令耗时与分配量的基准测试。
- `Samples/CheatSampleGameData.cs` - 示例 payload struct。
- `Samples/Diagnostics/CheatSampleLog.cs` - 示例日志通道（category `CycloneGames.Cheat.Sample`）。

## 依赖

- `com.cyclone-games.cheat`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`
- `jp.hadashikick.vitalrouter.unity`

## 使用

显式引用 `CycloneGames.Cheat.Sample`，定义 `ENABLE_CHEAT` 以启用运行时分发，并在 Play 模式下打开 `Samples/SampleScene.unity`。核心 API 见 [Cheat README](../CycloneGames.Cheat/README.SCH.md)。
