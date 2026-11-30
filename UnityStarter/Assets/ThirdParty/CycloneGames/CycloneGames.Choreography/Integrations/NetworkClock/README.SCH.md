# CycloneGames.Choreography.NetworkClock

[English](README.md) | 简体中文

| | |
| --- | --- |
| 程序集 | `CycloneGames.Choreography.NetworkClock`、`CycloneGames.Choreography.NetworkClock.Networking` |
| 依赖 | `CycloneGames.Choreography.Core`；适配层额外引用 `CycloneGames.Networking.Core` |
| 引擎引用 | 无 |
| 适配层门控 | `CYCLONEGAMES_HAS_NETWORKING`，由 `com.cyclone-games.networking` `[1.0.0,2.0.0)` 的 `versionDefines` 产生 |

## 1. 范围

用权威时钟驱动 `ChoreographyScheduler` 播放。核心程序集只引用 `CycloneGames.Choreography.Core`：宿主通过
`IChoreographyNetworkTimeProvider` 提供时钟采样，时钟源把采样换算成 `ExternalSectionClockDriver` 消费的
段内时间。适配层是独立程序集，核心层可以在没有适配层的情况下使用。

`CycloneGames.Choreography.NetworkClock` 无条件编译。适配层由 `CYCLONEGAMES_HAS_NETWORKING` 门控，仅当
`com.cyclone-games.networking` 以包形式安装且版本落在 `[1.0.0,2.0.0)` 时编译。

时钟估计、RTT 补偿与平滑由提供方负责。本包只做时间映射，不发送消息、不复制播放头、不停止播放。

## 2. 契约

```csharp
public interface IChoreographyNetworkTimeProvider
{
    bool TryGetTime(out ChoreographyNetworkTime time);
}
```

`ChoreographyNetworkTime` 是值类型，携带 `ServerSeconds`、`TickIndex` 与 `TickRate`。构造时把非有限秒数与
非正速率归一化。`TickIndex = -1` 与 `TickRate = 0` 表示提供方没有 tick 域。返回 `false` 表示权威时钟当前
不可用。

## 3. 时间映射

`ChoreographyNetworkClockSource` 以本次播放起始时的权威时钟值构造。每次求值：

```text
elapsed     = max(0, ServerSeconds - StartServerSeconds)
timeline    = elapsed * ClockState.Speed
sectionTime = clamp(timeline - ClockState.SectionStart, 0, ClockState.SectionDuration)
```

驱动据此解析 `ChoreographyTimelineStep.FromAbsolute(ClockState.SectionStart + sectionTime, ...)`。
`SourceTime` 携带原始权威秒数；`TickIndex` 与 `TickRate` 会传入 `ChoreographyPlaybackSample`，供按 tick
域对齐的 provider 使用。

时钟源不保存播放头历史，单调基准取 `ClockState.SectionLocalTime`。每次求值为 O(1) 且无分配。

## 4. 配置

`ChoreographyNetworkClockOptions` 以值嵌入。

| 选项 | 默认值 | 含义 |
| --- | --- | --- |
| `RewindPolicy` | `Clamp` | `Clamp` 在权威时钟落后时保持播放头；`Rewind` 允许在当前段内回退，并会重放时间线事件。 |
| `RewindToleranceSeconds` | `0` | 不超过该值的回退视为时钟抖动，无论 `RewindPolicy` 为何都钳制；`0` 表示不做幅度分级。 |
| `MaximumAdvanceSecondsPerSample` | `0` | 每次求值允许的最大前进秒数；`0` 表示不限制。 |

`ChoreographyPlayer` 把回退的 absolute step 当作完整重绕：游标重置、活动 clip 停止、时间线事件重新派发。
`Clamp` 防止时钟重同步重放玩法标记。超过容差的 `Rewind` 只能作用于当前段，因为
`ExternalSectionClockDriver` 以 `SectionStart + LocalTime` 解析目标时间，而 `LocalTime` 被限制在
`[0, SectionDuration]`。跨段 seek 需要宿主停止该实例，并以新锚点重新发起播放。

前进上限在每次求值都生效，因此大幅向前重同步会逐帧吸收，而不是一步跳到位；它也决定 `Clamp` 冻结后的
追赶速度——若不启用，权威时钟追上时播放头会直接跳到目标位置，并在同一帧派发所有跨过的事件。

无效的 `RewindPolicy` 值在构造时抛出 `ArgumentOutOfRangeException`。

`Rebase(double startServerSeconds)` 在时钟重同步或权威方迁移后重新锚定播放，仅允许所有者线程调用；
回退策略决定播放头是否等待新锚点追上。

## 5. 组合

```csharp
using CycloneGames.Choreography.Core;
using CycloneGames.Choreography.NetworkClock;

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

一个时钟源与一个驱动属于一个播放实例。`ChoreographyPlayRequest.ClockDriver` 在 `Play` 时绑定二者，
各实例持有独立的锚点与策略。

## 6. 创作要求

`ExternalSectionClockDriver` 仅对 `ChoreographySectionClock.Source` 为 `External`、`Audio`、`Animation` 或
`Timeline` 的段查询时钟源；其它段继续使用内部或固定帧驱动。完全由权威时钟驱动的时间线应把每段都设为
`External`。

`ChoreographySectionClock.ExternalEndPolicy` 决定时钟不可用时的行为：`ContinueInternal` 回退到外部 step，
`Hold` 冻结当前段，`CompleteSection` / `CompleteTimeline` 结束播放。

## 7. 运行时行为

- `TryGetSample` 从不设置 `Completed`。播放生命周期由宿主通过 `ChoreographyScheduler.Stop` 管理，或由
  时间线到达 `TotalDuration` 结束。
- 稳态工作全部是所有者线程上的值类型运算。没有锁、委托、订阅、静态可变字段或池化缓冲区。
- `ChoreographyNetworkClockSource` 不支持并发调用 `Rebase` 与 `TryGetSample`；两者应在驱动调度器的
  同一线程调用。

## 8. Networking 适配层

`CycloneGames.Choreography.NetworkClock.Networking` 引用 `CycloneGames.Networking.Core`，由
`CYCLONEGAMES_HAS_NETWORKING` 门控，暴露 `ChoreographyNetworkTimeProvider`，把 `LocalTimeSeconds` 已对齐
权威时间线的 `INetworkTimeSource` 适配过来：

```csharp
using CycloneGames.Choreography.NetworkClock.Networking;

var provider = new ChoreographyNetworkTimeProvider(networkTimeSource);
```

`NetworkTickId` 与 `NetworkTickRate` 分别作为 `TickIndex` 与 `TickRate` 透传。适配层不做时钟同步；未对齐的
`INetworkTimeSource` 会产生未对齐的播放。`versionDefines` 只对已安装的包发出宏，因此以 asset 源码形式
检出的模板项目会跳过该程序集，核心程序集仍然可用。
