# CycloneGames.Choreography

[English](README.md) | 简体中文

| | |
| --- | --- |
| 包 | `com.cyclone-games.choreography` |
| Unity | 2022.3 或更高 |
| 依赖 | `com.cyclone-games.logging` |
| 引擎无关核心 | `CycloneGames.Choreography.Core` |
| Unity Runtime | `CycloneGames.Choreography.Interaction` |

## 特性与边界

CycloneGames.Choreography 用 section、track、clip、event 与 duration-spanning event state 描述并播放表现时间线。

它提供：

- 引擎无关的时间线模型与确定性 player；
- 通过 `ChoreographyScheduler` 支持多实例竞争播放；
- override、queue、additive、priority 与 blend strategy；
- animation、audio、VFX 与 resource loading provider adapter；
- 有上限的 preload、scheduling 与 retained-pool 容量；
- fixed-frame 与 external clock driver；
- ScriptableObject authoring 与 MonoBehaviour scene binding。

它不负责选择玩法动画 clip、选择 asset backend、拥有 scene object 或决定角色何时播放 ability。宿主提供 provider
与玩法策略。

## 安装与依赖

安装 `com.cyclone-games.choreography`。Package Manager 会解析 `com.cyclone-games.logging`。

Core assembly 不引用 Unity engine。Interaction assembly 包含 `ChoreographyAsset`、
`ChoreographyPlayerComponent` 与 `ChoreographySchedulerComponent`。Audio、Timeline、UnityAnimation 与 NetworkClock
等可选集成位于独立 assembly。

## 快速开始

最小 Core 工作流构建不可变 asset，并驱动一个不参与竞争的 player：

```csharp
using CycloneGames.Choreography.Core;

public void PlayFireball(IChoreographyProviderSet providers)
{
    IChoreographyAsset asset = new ChoreographyBuilder("Fireball")
        .Section("Windup", 0.3d, section => section
            .Interruptible(false)
            .Clock(ChoreographySectionClockSource.FixedFrame, frameRate: 30d)
            .Track("Body", ChoreographyTrackKind.Animation, track => track
                .Clip(
                    "WindupAnim",
                    ChoreographyResources.Animation("Animations/Fireball/Windup"),
                    0d,
                    0.3d))
            .Event("CastStarted", 0d)
            .EventState("ChargeWindow", "Charge", 0d, 0.3d))
        .Build();

    var sink = new DirectProviderSink(providers);
    var player = new ChoreographyPlayer();
    player.Load(
        asset,
        new ChoreographyPlaybackContext(instanceId: 1, channel: 0, speed: 1d),
        sink);
    player.Play();
}
```

在宿主 Runtime 或 test loop 中调用 `player.Tick(deltaTime)`。丢弃 player 前调用 `player.Stop()`。

## 核心概念

### Asset 模型

`IChoreographyAsset` 包含有序 section。每个 section 有 duration、track、point event 与 event state。Track 内的 clip
标识一个 resource，以及 section-local start 与 duration。

`ChoreographyAsset` 是 Unity ScriptableObject authoring 容器。Runtime 首次访问时构建并缓存不可变 core model。
`ChoreographyBuilder` 用代码创建相同模型。

### Player 与 Scheduler

`ChoreographyPlayer` 驱动一个实例。它拥有 flatten 后的 timeline cursor、active clip 与 event window。

`ChoreographyScheduler` 管理多个 player。它分配 instance ID、按 channel 应用 playback strategy，并转发 provider
sample。表现 clip 在同一 channel 竞争时使用 scheduler。

### Provider

`IChoreographyProviderSet` 暴露：

| Provider | 职责 |
| --- | --- |
| `IAnimationProvider` | Start、update 与 stop animation clip |
| `IAudioProvider` | Start、update 与 stop audio clip |
| `IVfxProvider` | Start、update 与 stop visual effect |
| `IResourceProvider` | Preload 与 release asset reference |

`ChoreographyProviderRegistry` 可组装 Unity component 使用的 provider。

### 时间

每个 section 可以使用 internal 或 fixed-frame clock。宿主可以提供 `IChoreographyClockDriver`，接入 animation、
audio、Timeline、network 或其它权威时间。

Player 接收显式 `ChoreographyTimelineStep`，不直接读取 Unity time。

### 容量

`ChoreographySchedulerOptions.Default` 允许：

| 上限 | 默认值 |
| --- | ---: |
| Active instance | 4,096 |
| Queued instance | 16,384 |
| Retained player | 256 |

`PreloadRunner` 默认允许 4,096 个 reference、256 个 concurrent load，以及 65,536 个 asset node 的 scan ceiling。

## 第一个工作流

Unity scene 工作流使用 authored asset 与 provider component：

1. 从 `Assets > Create > CycloneGames > Choreography > Choreography Asset` 创建 `ChoreographyAsset`。
2. 在 Inspector 添加 section、track 与 clip。
3. 在 scene root 添加 `ChoreographySchedulerComponent`。
4. 添加实现 Core provider interface 的 provider component。
5. 本地配置可保留 `AutoDiscoverProviders`；生产组合根应调用
   `Initialize(IChoreographyProviderSet)`。
6. 调用 `Play(asset, request)`，处理 `EventRaised` 或 `InstanceEnded`。

一个不参与竞争的 scene playback 使用 `ChoreographyPlayerComponent`。

## 渐进教程

### 增加 Gameplay Event

用 `SectionBuilder.Event()` 添加 point event。订阅 `DirectProviderSink.EventRaised` 或
`ChoreographySchedulerComponent.EventRaised`，把 event ID 路由到玩法代码。

### 增加 Duration Window

玩法需要 begin、update 与 end 通知时使用 `SectionBuilder.EventState()`。Backward seek、stop 与 loop reset 会把
活动 state 以 interrupted 结束。

### 在同一 Channel 竞争

使用 `ChoreographyScheduler` 代替 standalone player。不同 channel 的请求互不竞争；所选 strategy 决定新请求是
override、queue、blend 还是 additive。

### Preload Resource

用 `IResourceProvider` 与 `IChoreographyDiagnostics` 创建 `PreloadRunner`。对 reference 列表或 asset 调用
`TryBegin()`，轮询 `Update()` 直到 `IsDone`，宿主不再需要 retained handle 时调用 `ReleaseAll()`。

深层 scheduler、preload 与 clock 契约见
[RuntimeContracts.SCH.md](Documentation~/RuntimeContracts.SCH.md)。

## 生命周期与线程

- `ChoreographyPlayer.Load()` 前构建或加载 asset。
- 在同一 owner thread 调用 `Load`、`Play`、`Tick`、`Pause`、`Resume` 与 `Stop`。
- Stopped player 把活动 clip 报告为 interrupted。
- Completed player 把活动 clip 报告为 completed。
- `PreloadRunner.ReleaseAll()` 幂等，并释放成功 retain 的 handle。
- Unity component 的主线程回调负责 provider discovery 与 lifecycle。

Core player 不依赖 Unity，可在 headless test 或 simulation 中运行。

## 深层运行时契约

- [Playback、scheduling、preload 与 clock 契约](Documentation~/RuntimeContracts.SCH.md)
- [Network clock 集成](Integrations/NetworkClock/README.SCH.md)

## 性能与容量

`ChoreographyPlayer.Load()` 把 clip、event 与 event state flatten 到连续数组并执行一次排序。每次 tick 遍历
active clip、新启动 clip 与跨过的 event。Player buffer 在 warm-up 后的 reload 中复用。

Scheduler 与 preload 上限阻止 active、queued、retained 或 backend work 无界增长。`GetMemoryStats()` 报告峰值与
rejected count。这些是结构与分配契约，不是已测帧时间保证。

## 诊断与限制

`IChoreographyDiagnostics` 接收 error 与 warning，不把 Core 绑定到 Unity logging。`ChoreographyLogWriterAdapter`
把接口桥接到 `CycloneGames.Logging`。

用 `ChoreographyScheduler` 与 `PreloadRunner` 的 memory snapshot 检查 rejected work 与 retained growth。

## 可选集成

| 集成 | 用途 |
| --- | --- |
| `Integrations/Audio` | Unity AudioSource playback |
| `Integrations/Timeline` | Timeline notification 与 track |
| `Integrations/UnityAnimation` | Unity Playables animation provider |
| `Integrations/NetworkClock` | 权威时钟对齐 |
| `Integrations/Logging` | `CycloneGames.Logging` bridge |

Core model 不引用 engine，因此不使用 Unity 集成时仍可使用 package root。

## 验证

运行：

```text
CycloneGames.Choreography.Tests.Editor
```

Suite 覆盖 builder 不可变性、事件顺序、event-state transition、clock driver、scheduler strategy、bounded preload、
retained-handle release 与 memory-limit 行为。
