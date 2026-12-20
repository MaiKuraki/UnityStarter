# CycloneGames.Logging.Unity 示例

[English](README.md) | 简体中文

`CycloneGames.Logging.Unity` 示例：生产者、有限负载生成器、队列与池监控器、对比 harness 以及自定义 sink。脚本编译到 `CycloneGames.Logging.Unity.Samples`（`autoReferenced: false`）。

## 内容

| 文件 | 用途 | 所有权或副作用 |
| --- | --- | --- |
| `Diagnostics/LoggingSamplesLog.cs` | 示例 category 与 `LogChannel` 构造 | 集中构造示例 channel |
| `LoggingSample.cs` | 使用 project-owned bootstrap 的生产者 | 输出三条记录；不持有 backend |
| `LoggingPerformanceTest.cs` | 使用缓存 state builder 的有限 mixed-severity 负载 | 临时修改 minimum severity，可能注册 file sink；destroy 时恢复并移除 |
| `LoggingPoolMonitor.cs` | pipeline 队列与进程级 idle pool 统计 | attach 两秒后执行一次有界 burst |
| `LoggingBenchmark.cs` | 对比 disabled、no-sink、pipeline、burst、file 与 Unity Console 路径 | 每个用例持有独立单线程 pipeline，强制 GC、执行 I/O 并写入报告 |
| `SampleScene.unity` | 示例宿主场景 | `Benchmark` 激活；`LoggingSample` 与 `PerformanceTest` 未激活 |

场景中不包含 `LoggingPoolMonitor`；需要时将其添加到临时 GameObject。

## 设置

1. 打开 `UnityStarter/Packages/CycloneGames.Logging.Unity.Sample/Samples/SampleScene.unity`。
2. 创建或确认 `Assets/Resources/CycloneGames.Logging.Unity/LoggingSettings.asset`。
3. `Benchmark`、`LoggingSample`、`PerformanceTest` 只保留一个激活。
4. 进入 Play Mode。

`Benchmark` 会强制完整垃圾回收并执行文件与 Console I/O。

## 生产者示例

禁用 `Benchmark`，启用 `LoggingSample` GameObject 并进入 Play Mode：

```csharp
private static readonly LogChannel Log = LoggingSamplesLog.Channel;

private void Start()
{
    Log.Info("Logging sample started.");
    Log.Warning("This is a warning example.");
    Log.Error("This is an error example.");
}
```

当 `LoggingSettings` 允许对应 severity 与 `CycloneGames.Logging.Sample` category，且存在启用的 sink 时输出记录。启用 `UnityConsoleLogSink` 时 Unity Console 输出包含源码位置。该组件不初始化、替换、flush 或关闭进程 writer。

## 延迟消息格式化

插值字符串会在 backend 拒绝记录之前创建：

```csharp
Log.Debug($"Entity {entityId} updated.");
```

在高频路径使用 state 与静态或缓存委托：

```csharp
Log.Debug(
    entityId,
    static (value, builder) => builder.Append("Entity ").Append(value).Append(" updated."));
```

pipeline 在 severity、category、active sink、生命周期与队列预留检查通过后才调用 builder。

## 负载生成器

禁用其他场景并启用 `PerformanceTest`。`LoggingPerformanceTest`：

1. 要求当前 `LogRuntime.Writer` 为 `LogPipeline`；
2. 在非 WebGL Player 构建中创建 `Application.temporaryCachePath/CycloneGames.Logging/LoadExample.log`；
3. 使用 `RegisterSink(UniqueExactType)` 注册该 sink，若注册后所有权仍属于 sample 则立即 dispose；
4. 保存原 `MinimumSeverity`，随后选择 `Trace`；
5. 提交 10,000 条记录，每帧最多 6 条，覆盖全部启用 severity；
6. 在运行完成、组件禁用或对象销毁时恢复原 minimum severity；
7. 在 `RemoveSink(...)=true` 将所有权转移回来后 dispose 临时 file sink；quiescence 超时则在后续完成帧重试清理。

显示的时长度量按帧分发的提交时间，不包含 sink 完成投递或持久化时间。解读结果时检查 `LogPipeline.GetStatistics()`、`FileLogSink.Statistics`、`UnityConsoleLogSink.GetStatistics()` 与 `temporaryCachePath` 文件。

WebGL 跳过 file sink。禁用或销毁组件会尝试幂等清理。

## 队列与池监控器

将 `LoggingPoolMonitor` 添加到临时 GameObject。两秒后提交 `BurstLogCount` 条 `Info` 记录，之后每隔 `MonitorIntervalSeconds` 报告一次。上下文菜单还提供 `Run Bounded Burst Example` 与 `Show Logging Statistics`。

报告包含当前与峰值 pipeline 队列消息数、保留字符数、pipeline 总丢弃数、当前与峰值缓存的 `LogEvent` 与 `StringBuilder` 数量，以及 pool miss。burst 受当前 pipeline 的条数/字符上限、预留 critical 容量与 overflow 策略约束。

## 对比 harness

仅启用 `Benchmark`。`LoggingBenchmark` 为每个用例创建独立的单线程 `LogPipeline`，并直接绑定 `LogChannel`。它不会替换或停止项目持有的 ambient writer。

harness 预热池后测量：

- 被过滤的 generic-state 记录；
- 无 sink 的 pipeline；
- 使用 `NullLogSink` 的 pipeline string、capturing builder 与 generic-state builder 用例；
- 无中间 pump 的 generic-state burst；
- 非 WebGL Player 构建中的文件输出；
- Unity Console 交接。

它在 `Application.temporaryCachePath/CycloneGames.Logging/` 写入 UTF-8 无 BOM 文件：

- `LoggingBenchmarkReport.txt`；
- `LoggingBenchmarkFile.log`。

每个用例结束后以五秒缓冲预算关闭 pipeline 再进入下一个用例。报告包含耗时、每条记录微秒数、每秒记录数、可用时的当前线程分配量、Gen0 次数、pool miss/discard 与 pipeline 丢弃数。各用例工作量和迭代次数不同，用例之间会强制 GC。

包回归用例使用 `CycloneGames.Logging.Pipeline.Tests.Performance`。

## 自定义 sink 示例

sink 收到借用的 `LogEvent`，仅在 `Emit` 返回前有效：

```csharp
using System.Text;
using CycloneGames.Logging;
using CycloneGames.Logging.Pipeline;

public sealed class ExampleSink : ILogSink
{
    private readonly object _syncRoot = new object();
    private readonly StringBuilder _scratch = new StringBuilder(256);

    public void Emit(LogEvent logEvent)
    {
        lock (_syncRoot)
        {
            _scratch.Clear();
            logEvent.AppendMessageTo(_scratch, escapeControlCharacters: true);
            // Consume or copy bounded data before returning.
        }
    }

    public void Dispose()
    {
    }
}
```

不得保留 `LogEvent`。跨边界交接必须复制有界数据，并自行负责条数/字符上限、overflow 策略、线程归属、flush 行为与 shutdown。

## 所有权

- `LoggingBootstrap` 持有其创建的 ambient Unity pipeline。
- `LoggingSample` 只输出记录。
- `LoggingPerformanceTest` 持有新 file sink，直到成功注册将其所有权转移给 ambient pipeline。
- 只有成功的 `RemoveSink` 才会把该 file sink 交还给调用方 dispose。
- `LoggingPerformanceTest` 恢复其修改的 minimum severity。
- `LoggingBenchmark` 持有其创建的每个显式 pipeline 与 sink，并在丢弃前调用 `Shutdown`。
- 示例不访问全局 pipeline singleton；ambient 观察使用 `LogRuntime.Writer`。

## 输出与清理

| 输出 | 持久化 | 清理 |
| --- | --- | --- |
| Unity Console 记录 | 取决于 Editor/Player | 通过 Console 清理 |
| `LoadExample.log` | `temporaryCachePath` 中的 UTF-8 文件 | `PerformanceTest` teardown 后删除 |
| `LoggingBenchmarkReport.txt` | `temporaryCachePath` 中的 UTF-8 文件 | 查看后删除 |
| `LoggingBenchmarkFile.log` | `temporaryCachePath` 中的 UTF-8 文件 | benchmark shutdown 后删除 |

不要提交临时输出。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| 没有示例记录 | 检查启用的 sink、`minimumSeverity`、`categoryFilter` 与 bootstrap 初始化状态 |
| Load 示例自行禁用 | 确认 `LogRuntime.Writer` 是 Unity bootstrap 持有的 `LogPipeline` |
| 丢弃计数上升 | 修改容量前先检查 pipeline 队列条数与字符峰值 |
| WebGL 没有生成示例文件 | 正常；WebGL Player 排除了该文件路径 |
| 分配计数不可用或为零 | 使用 Profiler 与目标平台工具 |
| 耗时不稳定 | 减少无关的 Editor/Console 工作，并在 Player 中测量 |

生命周期、构建覆盖、平台行为、持久化与验证见 [Logging.Unity README](../../CycloneGames.Logging.Unity/README.SCH.md)。
