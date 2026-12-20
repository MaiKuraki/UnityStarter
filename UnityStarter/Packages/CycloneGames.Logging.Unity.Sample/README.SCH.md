# CycloneGames.Logging.Unity.Sample

[English](README.md) | 简体中文

`CycloneGames.Logging.Unity` 的示例包。包 ID 为
`com.cyclone-games.logging.unity.sample`，版本与核心包一致。

## 内容

- `Samples/CycloneGames.Logging.Unity.Samples.asmdef`：示例程序集（`autoReferenced: false`）。
- `Samples/SampleScene.unity`：承载示例组件的可运行场景。
- `Samples/LoggingSample.cs`：使用 project-owned bootstrap 的最小生产者。
- `Samples/LoggingPerformanceTest.cs`：有限 mixed-severity 负载生成器。
- `Samples/LoggingPoolMonitor.cs`：pipeline queue 与进程级 idle pool 监控器。
- `Samples/LoggingBenchmark.cs`：日志路径的本地对比 harness。
- `Samples/Diagnostics/LoggingSamplesLog.cs`：示例日志通道工厂。
- `Samples/README.SCH.md`：设置步骤、工作流、所有权与验证。

## 依赖

- `com.cyclone-games.logging.unity`
- `com.cyclone-games.logging`
- `com.cyclone-games.logging.pipeline`

本包不声明可选集成依赖。

## 使用

示例程序集保留名称 `CycloneGames.Logging.Unity.Samples`，且不自动引用。消费程序集需要显式引用它，并在 Play Mode
中打开 `Samples/SampleScene.unity`。设置步骤见 [Samples/README.SCH.md](Samples/README.SCH.md)，核心 API
说明见 [Logging.Unity 文档](../CycloneGames.Logging.Unity/README.SCH.md)。
