# CycloneGames.Logging.Unity.Sample

[English](README.md) | 简体中文

`CycloneGames.Logging.Unity` 示例包。包 ID：`com.cyclone-games.logging.unity.sample`。

## 内容

- `Samples/CycloneGames.Logging.Unity.Samples.asmdef` - 示例程序集（`autoReferenced: false`）。
- `Samples/SampleScene.unity` - 示例场景。
- `Samples/LoggingSample.cs` - 使用 project-owned bootstrap 的示例生产者。
- `Samples/LoggingPerformanceTest.cs` - 有限 mixed-severity 负载生成器。
- `Samples/LoggingPoolMonitor.cs` - pipeline 队列与 idle pool 监控器。
- `Samples/LoggingBenchmark.cs` - 日志对比 harness。
- `Samples/Diagnostics/LoggingSamplesLog.cs` - 示例日志通道工厂。
- `Samples/README.SCH.md` - 设置与使用说明。

## 依赖

- `com.cyclone-games.logging.unity`
- `com.cyclone-games.logging`
- `com.cyclone-games.logging.pipeline`

## 使用

显式引用 `CycloneGames.Logging.Unity.Samples`，并在 Play 模式下打开 `Samples/SampleScene.unity`。设置步骤见 [Samples/README.SCH.md](Samples/README.SCH.md)，核心 API 见 [Logging.Unity README](../CycloneGames.Logging.Unity/README.SCH.md)。
