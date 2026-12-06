# CycloneGames.Logging.Pipeline

[English](README.md) | 简体中文

`CycloneGames.Logging.Pipeline` 是 `CycloneGames.Logging` 的 Unity-free 后端。它提供有界排队、过滤、sink dispatch、运行统计、内置 sink、断言与确定性关闭。

## 特性

- 显式持有的 `LogPipeline`。
- 支持的 Player 使用 threaded processing，WebGL 类 host 使用调用方驱动的 single-thread processing。
- 限制消息数、保留字符数、字段长度与 filter 预算。
- 支持 `DropNewest`、`DropOldest` 与有界 `Block` 接纳策略。
- Category filter 使用 copy-on-write snapshot。
- Sink 故障隔离、quarantine 与可重试 Dispose。
- Console sink 与 UTF-8 file sink。
- Pipeline、memory pool 与 sink 统计。
- Sink 支持时提供 buffered 与 durable flush。

## 安装与依赖

| 项目 | 值 |
| --- | --- |
| Package | `com.cyclone-games.logging.pipeline` `1.0.0` |
| Unity | `2022.3` |
| Runtime 依赖 | `com.cyclone-games.logging` `1.0.0` |
| Assembly | `CycloneGames.Logging.Pipeline` |
| 引擎依赖 | 无 |

业务 assembly 应引用 `CycloneGames.Logging.Core`。纯 C# host 与应用 composition root 直接引用本包。

## 快速开始

Runtime 上下文：

```csharp
using CycloneGames.Logging;
using CycloneGames.Logging.Pipeline;

var options = new LogPipelineOptions
{
    MaxQueuedMessages = 4096,
    MaxQueuedCharacters = 2 * 1024 * 1024,
    OverflowPolicy = LogQueueOverflowPolicy.DropNewest,
    CriticalSeverity = LogSeverity.Error
};

LogPipeline pipeline = LogPipelineFactory.CreateThreaded(options);
var consoleSink = new ConsoleLogSink();
LogSinkRegistrationResult registered = pipeline.RegisterSink(
    consoleSink,
    LogSinkRegistrationMode.UniqueExactType);

if (!registered.IsRegistered)
{
    if (registered.CallerRetainsOwnership)
    {
        consoleSink.Dispose();
    }

    pipeline.Shutdown();
    throw new InvalidOperationException("Console sink registration failed.");
}

if (!LogRuntime.TryInstallWriter(pipeline))
{
    pipeline.Shutdown();
    throw new InvalidOperationException("Another writer is installed.");
}
```

检查 shutdown 结果。所有权未完成清理时，保留实例并重试。

## 核心概念

| 概念 | Owner | 契约 |
| --- | --- | --- |
| `ILogWriter` | 生产者引用 | 业务生产者不负责 Dispose |
| `LogPipeline` | Composition root | 持有处理状态与成功注册的 sink |
| `ILogSink.Emit` | 注册后由 Pipeline 持有 | 收到借用的 `LogEvent`，不得保留 |

通过 `LogPipelineFactory` 创建 pipeline，显式选择处理模型。WebGL Player 不支持 `CreateThreaded`。`CreateSingleThreaded` 只有在 owner 调用 `Pump` 或关闭 pipeline 时才投递记录。

## 第一个工作流

通过已安装 writer 写入，移除同一实例并关闭：

```csharp
LogChannel log = LogChannel.Create("CycloneGames.Host");
log.Info("Host started.");

LogRuntime.TryResetWriter(pipeline);
LogPipelineShutdownResult shutdown =
    pipeline.Shutdown(LogFlushMode.Buffered, timeoutMs: 2000);
```

`shutdown.IsComplete` 为 false 时保留 pipeline，释放阻塞的 sink 或依赖后重试。

## 生命周期与限制

- 先停止生产者，再 shutdown。
- 停止新的安装请求后，从 `LogRuntime.Writer` 移除同一 pipeline。
- Sink 的所有权由注册结果决定。
- 只有 `RemoveSink` 返回 `true` 时，所有权才转回调用方。
- `Dispose` 会执行默认 shutdown，但不能把未完成结果变成成功。
- 有限 queue 即使有 critical reserve 也可能 drop。
- Thread-safe sink 访问 Unity API 前仍需自己的显式 handoff。

## 验证

- `CycloneGames.Logging.Pipeline.Tests.Editor`
- `CycloneGames.Logging.Pipeline.Tests.Performance`

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.Logging.Pipeline.Tests.Editor;CycloneGames.Logging.Pipeline.Tests.Performance' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/logging-pipeline-editmode'
```

## 深层参考

- [完整中文 Pipeline 参考](Documentation~/PipelineReference.SCH.md)
- [Pipeline reference](Documentation~/PipelineReference.md)
