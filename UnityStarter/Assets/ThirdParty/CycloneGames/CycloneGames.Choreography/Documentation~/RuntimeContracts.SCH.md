# Choreography 运行时契约

[English](RuntimeContracts.md) | [包入口](../README.SCH.md)

本文记录 package 入口背后的 lifecycle、scheduling、preload、clock 与所有权契约。

## Playback 生命周期

`ChoreographyPlayer.Load()` flatten asset 并重置全部 cursor，不启动播放。

```text
Idle -> Playing -> Paused -> Playing
                  |
                  +-> Completed
                  +-> Stopped
```

播放中重复调用 `Play()` 是幂等操作。`Pause()` 与 `Resume()` 只改变 player status。`Stop()` 把活动 clip 与 event
state 以 interrupted 结束。到达 timeline end 时以 completed 结束，playback context 开启 loop 时除外。

Backward absolute step 执行完整 rewind：中断活动 state、重置 cursor，并从新位置重新派发跨过的 event。

## Tick 顺序

每次 playing tick 按以下顺序执行：

1. 计算 target time。
2. 处理 backward rewind。
3. 更新 current section。
4. 派发跨过的 point event。
5. Begin 与 update event state。
6. Begin 与 update clip。
7. 在 timeline end 完成或 loop。

前向播放时 clip event 使用半开区间并保持单调。One-shot clip 可以在同一 tick 发出 begin 与 complete。一个较大
delta 跨过 clip 全段时，仍会发出 start 与 completion。

`ChoreographyTimelineStep` 携带 clock kind、tick index、source time 与 absolute/delta mode。Provider 在
`ChoreographyPlaybackSample` 中收到这些字段。

## Scheduling

`ChoreographyScheduler` 管理多个 player，并按 channel 解决竞争。Strategy 决定哪些 active sample 参与输出：

| Strategy | 行为 |
| --- | --- |
| `Override` | 新 playback 替换 channel |
| `Queue` | 新 playback 等待 active playback 结束 |
| `Additive` | Active 与 queued playback 共同贡献 |
| `Priority` | 高优先级 playback 获胜 |
| `Blend` | 按 transition 权重混合 active sample |

`ChoreographySchedulerOptions` 立即拒绝超过 active 与 queued 上限的工作。Retained player pool 单独设限。
`GetMemoryStats()` 提供 rejected count 与高水位。

不同 channel 的请求互不竞争。不要把无关 actor 或表现功能放在同一 channel。

## Preload 与资源所有权

`PreloadRunner` 有三个当前构造形式：

| 形式 | 含义 |
| --- | --- |
| `(provider, diagnostics)` | 默认 reference、concurrency 与 asset-scan 上限 |
| `(provider, diagnostics, referenceLimit, concurrencyLimit)` | 显式限制，scan ceiling 自动派生 |
| `(provider, diagnostics, referenceLimit, concurrencyLimit, scanLimit)` | 全部显式限制 |

所有形式都要求 `IChoreographyDiagnostics`。显式不记录日志时使用 `NullChoreographyDiagnostics.Instance`。

`TryBegin()` 释放上一批、去重 reference，并在超过上限时于 backend work 前拒绝批次。`Update()` 轮询 active handle。
成功 handle 继续 retain；失败 handle 被释放并报告。

`ReleaseAll()` 释放 active 与 completed handle，可安全重复调用。Runner 不在 `Begin` 或 `TryBegin` 之前加载。

## Clock 所有权

`ChoreographyPlayer` 接收显式 `ChoreographyTimelineStep`。`SectionClockDriver` 根据当前 section 选择 internal、
fixed-frame 或 external 行为。`ExternalSectionClockDriver` 把权威时间委托给 `IChoreographyExternalClockSource`。

外部 source 负责时钟估计与平滑。Choreography 只把 sample 映射为 timeline time。

Clock callback 与 scheduler tick 必须使用同一 owner thread。Core class 不创建 worker thread，也不同步并发访问。

## Event-state Transition

Event state 发出：

- start 时或之后发出 `Begin`；
- active 时发出 `Update`；
- end、completion、stop、rewind 或 loop reset 时发出 `End`。

Stop 与 rewind 的 `Interrupted` 为 true。自然完成与 loop reset 为 false。Signal 携带 instance、section-local
time、normalized time、clock kind、tick index 与 interruption state。

## Provider 边界

Provider 方法接收 value-type sample 与 stop record。Package 不会捕获任意 provider failure 后继续播放：

- `OutOfMemoryException` 与 cancellation 对宿主保持可见。
- `ChoreographyDiagnosticsGuard` 隔离普通 diagnostics failure。
- Provider 必须容忍 preload 失败，不得让进程崩溃。

Provider 资源的实际所有权留在 provider。Choreography 拥有 timeline state，不拥有 provider 背后的 scene resource
或 backend handle。

## 容量上限

| Component | 默认值 | 绝对上限 |
| --- | ---: | ---: |
| Scheduler active | 4,096 | 65,536 |
| Scheduler queued | 16,384 | 262,144 |
| Scheduler retained player | 256 | 4,096 |
| Preload reference | 4,096 | 65,536 |
| Preload concurrent load | 256 | 4,096 |
| Preload asset-node scan | 65,536 | 1,048,576 |

这些上限阻止 retained work 无界增长，但不代表特定平台的帧时间成本。
