# CycloneGames.Choreography.NetworkClock

[English](README.md) | 简体中文

| | |
| --- | --- |
| 程序集 | `CycloneGames.Choreography.NetworkClock`、`CycloneGames.Choreography.NetworkClock.Networking` |
| 依赖 | `CycloneGames.Choreography.Core`；适配层额外引用 `CycloneGames.Networking.Core` |
| 引擎引用 | 无 |
| 适配层 define | `CYCLONEGAMES_HAS_NETWORKING` |

## 特性与边界

本集成用权威时钟驱动 `ChoreographyScheduler`。宿主通过 `IChoreographyNetworkTimeProvider` 提供 clock sample，
`ChoreographyNetworkClockSource` 把它映射为 `ExternalSectionClockDriver` 使用的 section-local time。

时钟估计、RTT 补偿与平滑由宿主负责。本包只做时间映射，不发送消息、不复制 playhead、不停止 playback。

## 安装与依赖

NetworkClock core assembly 只引用 `CycloneGames.Choreography.Core`，不引用 engine。

`com.cyclone-games.networking` 以 `[1.0.0,2.0.0)` 安装时，Unity 通过 `versionDefines` 发出
`CYCLONEGAMES_HAS_NETWORKING` 并编译 adapter。调用方不需要手动设置该符号。

## 快速开始

```csharp
using CycloneGames.Choreography.Core;
using CycloneGames.Choreography.NetworkClock;

// Runtime composition。networkTimeProvider 由宿主拥有。
var source = new ChoreographyNetworkClockSource(
    networkTimeProvider,
    playCommand.StartServerSeconds,
    new ChoreographyNetworkClockOptions(
        ChoreographyNetworkClockRewindPolicy.Clamp,
        rewindToleranceSeconds: 0.05d,
        maximumAdvanceSecondsPerSample: 0.25d));

var driver = new ExternalSectionClockDriver(
    source,
    ChoreographyClockKind.ExternalAbsolute,
    fallbackFrameRate: 60d);

var request = new ChoreographyPlayRequest(
    channel: 0,
    priority: 0,
    speed: 1d,
    loop: false,
    clockDriver: driver);

int instanceId = scheduler.Play(asset, request);
```

应从产生或消费权威时钟的同一 owner thread 驱动 scheduler。

## 核心概念

`IChoreographyNetworkTimeProvider.TryGetTime()` 返回携带 `ServerSeconds`、`TickIndex` 与 `TickRate` 的
`ChoreographyNetworkTime`。构造时会归一化非有限秒数与非正速率。`TickIndex = -1` 与 `TickRate = 0` 表示 provider
没有 tick 域。

每次求值：

```text
elapsed     = max(0, ServerSeconds - StartServerSeconds)
timeline    = elapsed * ClockState.Speed
sectionTime = clamp(timeline - ClockState.SectionStart, 0, ClockState.SectionDuration)
```

Driver 解析 `ChoreographyTimelineStep.FromAbsolute(ClockState.SectionStart + sectionTime, ...)`。`SourceTime` 携带
原始权威秒数，`TickIndex` 与 `TickRate` 会转发到 `ChoreographyPlaybackSample`。

`ChoreographyNetworkClockOptions` 控制 rewind 与 forward advance：

| 选项 | 默认值 | 含义 |
| --- | --- | --- |
| `RewindPolicy` | `Clamp` | 权威时间落后时保持 playhead |
| `RewindToleranceSeconds` | `0` | 不高于该值的 rewind 当作 jitter |
| `MaximumAdvanceSecondsPerSample` | `0` | 限制单次求值前进量；`0` 不限制 |

接受 backward step 时，`Rewind` 会重放 timeline event。`Clamp` 防止时钟重同步重放 gameplay marker。超过容差的
rewind 只作用于当前 section；跨 section seek 需要新的 playback anchor。

## 第一个工作流

1. 读取已对齐权威时间的 `ChoreographyNetworkTime`。
2. 用 playback start time 创建 `ChoreographyNetworkClockSource`。
3. 配置 rewind 与 maximum-advance policy。
4. 用 `ExternalSectionClockDriver` 包装 source。
5. 通过 `ChoreographyPlayRequest.ClockDriver` 传入 driver。
6. 在 provider owner thread 上 tick scheduler。

`ExternalSectionClockDriver` 只对 clock source 为 `External`、`Audio`、`Animation` 或 `Timeline` 的 section 查询
source。其它 section 保持 internal 或 fixed-frame clock。

## 渐进教程

`Rebase(double startServerSeconds)` 在时钟重同步或 authority migration 后重新锚定 playback。它只能在 owner thread
调用。Rewind policy 决定 playhead 是否等待新 anchor。

`ChoreographySectionClock.ExternalEndPolicy` 控制不可用路径：

| Policy | 行为 |
| --- | --- |
| `ContinueInternal` | 回退到 outer step |
| `Hold` | 冻结当前 section |
| `CompleteSection` | 完成当前 section |
| `CompleteTimeline` | 完成 timeline |

受门控 adapter 暴露：

```csharp
using CycloneGames.Choreography.NetworkClock.Networking;

var provider = new ChoreographyNetworkTimeProvider(networkTimeSource);
```

`NetworkTickId` 与 `NetworkTickRate` 转为 `TickIndex` 与 `TickRate`。Adapter 不对齐 source；未对齐的
`INetworkTimeSource` 会产生未对齐 playback。

## 生命周期与线程

- 一个 source 与一个 driver 属于一个 playback instance。
- 两类对象均具有 owner-thread affinity。
- 不要并发调用 `Rebase` 与 `TryGetSample`。
- 在求值 authority sample 的同一线程 tick scheduler。
- 丢弃 source、driver 或 anchor 前停止 scheduler。

`TryGetSample` 不会完成 playback。Scheduler 或宿主负责结束播放。

## 性能与容量

稳态工作是 owner thread 上的 value-type 运算。映射不保留输入历史，每次求值读取一次时钟。Forward cap 与
rewind tolerance 都是标量比较。

本集成没有独立帧时间基准。应在目标 authority-clock 配置中与完整 Choreography scheduler 一起测量。

## 诊断与限制

- 无效 `RewindPolicy` 在构造时抛出 `ArgumentOutOfRangeException`。
- `ChoreographyNetworkTime` 归一化非有限权威时间。
- External sample 不可用时，`ContinueInternal` 保持播放推进。
- `Hold`、`CompleteSection` 与 `CompleteTimeline` 提供显式失败策略。

本集成不报告 RTT，也不估计 clock drift。这些诊断属于宿主 provider。

## 可选集成

Networking adapter 需要 `com.cyclone-games.networking`。Adapter 不存在时，core NetworkClock source 仍可编译，
宿主可以提供自定义 `IChoreographyNetworkTimeProvider`。

## 验证

当前 project 的测试程序集：

```text
CycloneGames.Choreography.Tests.Editor
```

NetworkClock 目录没有独立测试程序集。应编译当前启用的 adapter，并用宿主 clock composition 运行 Choreography
core suite。不得把不存在的集成测试记录为通过。
