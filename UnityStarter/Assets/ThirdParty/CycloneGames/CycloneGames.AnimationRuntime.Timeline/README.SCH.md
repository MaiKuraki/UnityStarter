# CycloneGames.AnimationRuntime.Timeline

[English](README.md) | 简体中文

| | |
| --- | --- |
| 包 | `com.cyclone-games.animation-runtime-timeline` |
| Unity | 2022.3 或更高 |
| Timeline | `com.unity.timeline 1.7.7` |
| 依赖 | `com.cyclone-games.animation-runtime` |

## 特性与边界

本包增加 `AnimationRuntimeTrack`，在已有 `PlayableDirector` graph 内驱动固定拓扑的 `AnimationRuntimeTree`。

它提供：

- 携带一个 runtime animation clip request 的 Timeline clip asset；
- Director graph 内由 track 拥有的 runtime subtree；
- Timeline 时间、clip-in、time scale 与 mix curve 集成；
- 每个兼容 track 一个 Animator output；
- scheduling、容量、冲突与 cache cleanup 诊断。

Timeline 拥有根 graph、求值时间、script output、animation output 与 Animator binding。AnimationRuntime 只拥有
自己的 subtree 与 playback 状态。

## 安装与依赖

安装 `com.cyclone-games.animation-runtime-timeline`。Package Manager 会解析 AnimationRuntime 与
`com.unity.timeline`。

适配 assembly 由 `CYCLONEGAMES_HAS_TIMELINE` 与 Timeline 版本范围 `[1.7.0,2.0.0)` 保护。正常 UPM 安装会提供
define，调用方无需手动添加。

## 快速开始

1. 创建或打开 `TimelineAsset`。
2. 添加 `AnimationRuntimeTrack`。
3. 把 track 绑定到目标 `Animator`。
4. 添加 `AnimationRuntimeClipPlayableAsset` clip。
5. 设置每个 clip 的 `AnimationClip`、layer、playback channel、weight 与 loop flag。
6. 可选指定 `AnimationLayerProfile`；未指定时使用 track 配置的默认 layer capacity。

也可以通过 Editor 或 Runtime 代码设置 binding：

```csharp
using CycloneGames.AnimationRuntime.Timeline;
using UnityEngine;
using UnityEngine.Timeline;

// Runtime binding，Timeline asset 与 track 已存在。
TimelineAsset timeline = director.playableAsset as TimelineAsset;
AnimationRuntimeTrack track =
    timeline != null ? timeline.GetOutputTrack(0) as AnimationRuntimeTrack : null;

if (track != null)
{
    director.SetGenericBinding(track, animator);
}
```

使用 Timeline 常规 API 播放 director、scrub 或设置时间。

## 核心概念

### Track 所有权

一个 `AnimationRuntimeTrack` 创建一个 runtime tree 与一个 `AnimationPlayableOutput`。Runtime tree 不创建 graph
或 output。

每个 Animator 只使用一个 runtime track。若同一 Animator 已有另一个 runtime track 或原生 Timeline
`AnimationTrack`，后加入的 runtime track fail closed，并增加 `OutputConflictCount`。

### Clip asset

`AnimationRuntimeClipPlayableAsset` 只保存 runtime 数据。`CreatePlayable` 返回 `Playable.Null`；runtime voice
由 track mixer 创建。

### Timeline 时间

Runtime playback 使用 `AnimationTimePolicy.External`。Track 根据 Timeline sequence time 计算 local runtime clip
time，并原样传给 runtime tree。

`ProcessFrame` 每次 Timeline evaluation 最多 commit 一次。Pause 不 commit。Scrub 与 backward evaluation 直接更新
时间。

Timeline notification 是事件权威。Track playback 关闭 runtime clip-event dispatch。

## 第一个工作流

1. 构建只包含一个 `AnimationRuntimeTrack` 的 Timeline。
2. 绑定到没有其它 animation output 的 Animator。
3. 添加带显式 layer 与 channel 的测试 clip。
4. 进入 Play Mode 并求值 director。
5. Playback 后读取 `track.LastStats`。
6. 停止 director，确认 runtime cache 已清理。

```csharp
AnimationRuntimeTimelineStats stats = track.LastStats;
Debug.Log(
    $"clips={stats.ScheduledClipCount}, active={stats.ActivePlaybacks}, " +
    $"conflicts={stats.OutputConflictCount}");
```

## 渐进教程

### 增加第二个 clip

在同一 track 添加另一个 `AnimationRuntimeClipPlayableAsset`。两个 clip 可能重叠时使用不同 playback channel。

### 重建 Track

Track 拓扑变化时，先释放旧 runtime subtree，再创建新 subtree。Track 在自己的生命周期内执行重建；宿主不要直接
销毁 runtime-owned node。

### 与其他 Timeline Provider 共存

Runtime 集成只增加 animation output。Root motion 仍由 Timeline 唯一的 Animator output 处理；其它 output 与
notification 继续遵守 Timeline 所有权。

## 生命周期与线程

- 在 Unity 主线程创建、绑定与求值 Timeline track。
- 由 track 创建和清理 runtime subtree。
- 不要把 `AnimationRuntimeGraph` 当作 track subtree 的第二个 owner。
- 释放 runtime clip lease 前 dispose director 或重建 track。
- 清理 runtime cache 前停止 playback。

## 性能与容量

Graph build 分配一个 descriptor 数组、一个 clip-state 数组与一个 runtime tree。稳态 evaluation 扫描固定 clip
数组，不使用 LINQ、反射、closure 或 string 构造。Clip asset 不创建 Playable node。

Begin、update 与 end 只修改 runtime 状态。每次 Timeline evaluation 执行一次 tree commit。Cache clear 只发生在
停止或销毁路径。

## 诊断与限制

`AnimationRuntimeTrack.LastStats` 报告：

- scheduled clip 数；
- active 与 peak runtime playback；
- Playable 数；
- commit、evaluation 与 native-write 计数；
- capacity rejection、invalid layer 与 missing clip；
- stale lifecycle 与 output conflict；
- native cache cleanup。

增加 track 或容量前检查 `LastStats`。这些计数器不是帧时间测量。

## 可选集成

本适配层只依赖 AnimationRuntime 与 Timeline。AssetManagement、Networking 与 Choreography 是独立选择。如果 clip
来自 asset lease，释放 lease 前先清理 track cache。

## 验证

运行：

```text
CycloneGames.AnimationRuntime.Timeline.Tests.Editor
CycloneGames.AnimationRuntime.Timeline.Tests.PlayMode
```

PlayMode suite 验证 play、pause、scrub、restart 与 stop，并断言 track 始终只有一个
`AnimationPlayableOutput`。
