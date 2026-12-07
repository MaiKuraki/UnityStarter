# CycloneGames.Choreography.CycloneAudio

[English](README.md) | 简体中文

## 功能与边界

本可选 provider 用 Choreography audio sample 驱动 CycloneGames.Audio event。
`CycloneAudioProvider` 把 `AudioEvent`、`BackendCue` 与 generic audio resource 映射到已有
`IAudioService`。

Package 跟踪有持续时间或循环的 voice，把权重同步为音量，并限制 active handle 数。它不加载 bank，
不拥有 audio clip byte，也不替代 CycloneGames.Audio 的路由与 cache policy。

## 安装

在 Unity `2022.3.0f1` 或更新版本中安装 `com.cyclone-games.choreography.cyclone-audio`。当前工程使用
Unity `2022.3.62f3`。

| 项目 | 值 |
| --- | --- |
| UPM 包 | `com.cyclone-games.choreography.cyclone-audio` |
| Runtime 程序集 | `CycloneGames.Choreography.CycloneAudio` |
| 直接依赖 | `com.cyclone-games.choreography`、`com.cyclone-games.audio`、`com.cyclone-games.logging` |
| Runtime 命名空间 | `CycloneGames.Choreography.CycloneAudio` |

Runtime 程序集引用 `CycloneGames.Choreography.Core`、`CycloneGames.Choreography.Interaction`、
`CycloneGames.Audio.Runtime` 与 `CycloneGames.Logging.Core`。

## 快速开始

创建一个 provider，注册为 Choreography audio provider，并在宿主关闭时停止跟踪的 voice。以下代码运行在
Runtime 上下文：

```csharp
using CycloneGames.Choreography;
using CycloneGames.Choreography.CycloneAudio;

var audio = new CycloneAudioProvider(
    audioService,
    emitter,
    bankState: new AudioManagerBankState(),
    maximumActiveHandleCount: 1_024);

var registry = new ChoreographyProviderRegistry();
registry.RegisterAudio(audio);

// 销毁 scheduler 或 audio service 前停止跟踪的 voice。
audio.StopAll();
```

场景驱动接入时，在 scheduler 层级添加 `CycloneAudioProviderBehaviour`。`Emitter` 字段指定传给
`IAudioService.PlayEvent` 的 GameObject；留空则使用组件所在 GameObject。

## 核心概念

Provider 优先使用 `ChoreographyResourceReference.Address` 作为 event name。Address 为空时使用
`ChoreographyClip.Id`。

Bank 仍由宿主 audio setup 拥有。传入 `ICycloneAudioBankState` 时，playback 前会检查
`ChoreographyResourceReference.Group`。默认 `AudioManagerBankState` 扫描
`AudioManager.GetLoadedBanks` 返回的 bank。

只有带持续时间或 loop 的 clip 会进入 voice table。无 duration 的一次性 event 仍以初始权重作为音量，
但不会通过 `EndClip` 更新或停止。

## 首个工作流

1. 加载所需的 CycloneGames.Audio bank。
2. 提供已初始化的 `IAudioService`。
3. 选择 emitter GameObject。
4. 用有界 active-handle 数创建 `CycloneAudioProvider`。
5. 在 `ChoreographyProviderRegistry` 注册 provider。
6. 启动带 audio track 的 Choreography asset。
7. 由 `BeginClip`、`UpdateClip` 与 `EndClip` 驱动 event playback。
8. 销毁 provider 宿主前调用 `StopAll`。

Voice identity、bank 校验与关闭规则见 [Runtime 契约](Documentation~/RuntimeContracts.SCH.md)。

## 生命周期与线程

所有 provider 方法都在主线程调用，因为 `IAudioService` 与 Unity emitter 都是主线程状态。组件销毁时默认
停止已跟踪 event。

场景组件先使用显式指定的 service，再回退到 `AudioManager.Instance`。没有 service 时禁用 playback，并只
记录一次 warning。

## 性能与容量

默认 active-handle ceiling 为 `1_024`，绝对上限为 `65_536`。Begin、update 与 end 使用固定 dictionary，
key 包含 instance、playback channel、clip channel 与 clip id。

新增 tracked voice 会分配 dictionary storage。Missing-event、missing-bank 与 unsupported-kind 三类
warning 各最多输出一次。

## 诊断与限制

`GetMemoryStats()` 报告 active/peak handle、pending/peak request、playback request、successful、
failed、rejected 与 released handle 计数。

Missing event、unloaded bank 与 unsupported resource kind 都会 fail closed。Playback weight 会限制到
`0` 至 `1` 的闭区间。

## 验证

`CycloneGames.Choreography.CycloneAudio.Tests.Editor` 校验显式 log-writer 构造函数。Playback 与 capacity
路径需要宿主专用 `IAudioService` fixture 后才能补行为契约测试。
