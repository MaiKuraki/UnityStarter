# CycloneGames.Choreography.AnimationRuntime

[English](README.md) | 简体中文

## 功能与边界

本包把已解析的 Choreography animation sample 映射到一张固定拓扑的 `AnimationRuntimeGraph`。Adapter 收集
同一 scheduler tick 的所有 sample，并在 `OnTickEnd` 只 Commit 一次。

Choreography 继续负责调度、clip event 与资源 lease。Adapter 只通过
`IUnityChoreographyResourceResolver` 解析已经可用的 clip。

## 安装

在 Unity `2022.3.0f1` 或更新版本中安装 `com.cyclone-games.choreography.animation-runtime`。当前工程
使用 Unity `2022.3.62f3`。

| 项目 | 值 |
| --- | --- |
| UPM 包 | `com.cyclone-games.choreography.animation-runtime` |
| Runtime 程序集 | `CycloneGames.Choreography.AnimationRuntime` |
| 直接依赖 | `com.cyclone-games.choreography`、`com.cyclone-games.animation-runtime` |
| Runtime 命名空间 | `CycloneGames.Choreography.AnimationRuntime` |

AssetManagement 不是本包依赖。需要把 Choreography preload 交给 AssetManagement 时，再安装
`com.cyclone-games.choreography.asset-management`。

## 快速开始

创建 provider，注册到宿主持有的 Choreography registry，再从 Runtime update loop 驱动 scheduler：

```csharp
using CycloneGames.Choreography;
using CycloneGames.Choreography.AnimationRuntime;
using CycloneGames.Choreography.Core;
using CycloneGames.AnimationRuntime;

var registry = new ChoreographyProviderRegistry();
var animation = new AnimationRuntimeChoreographyProvider(
    animator,
    resourceResolver,
    new[] { AnimationLayerDescriptor.Default },
    channelToLayer: new[] { 0 });

registry.RegisterAnimation(animation);
registry.RegisterResources(resourceProvider);
var scheduler = new ChoreographyScheduler(registry);

int instanceId = scheduler.Play(asset, new ChoreographyPlayRequest(channel: 0));
```

在 Runtime update 路径调用 `scheduler.Tick(deltaTime)`。Provider 会在每个 scheduler tick 结束时对 Runtime
graph Commit 一次。

## 核心概念

`channelToLayer` 把 Choreography playback channel 映射到 Runtime layer。构造函数会复制数组。超出范围的
channel 会被拒绝并计入诊断。

每个 Choreography clip id 第一次使用时获得稳定的 Runtime clip channel。同一 playback channel 上的不同
clip 可以在 cross-fade 中共存。

`AnimationRuntimeChoreographyProviderBehaviour` 用场景组件提供相同映射。Provider 拥有自己的 Runtime graph
和唯一的 Animator output。

## 首个工作流

1. 通过 resource provider preload 并 retain Choreography 资源。
2. 提供能返回已加载 clip 的 `IUnityChoreographyResourceResolver`。
3. 用 layer descriptor 与 playback channel map 创建 `AnimationRuntimeChoreographyProvider`。
4. 在 `ChoreographyProviderRegistry` 注册 provider 与 resource provider。
5. 通过 `ChoreographyScheduler.Play` 启动 asset。
6. 从 Runtime update loop tick scheduler。
7. Tick end 统一提交所有 begin/update/end 命令。
8. 停止 instance，再 tick 一次，然后释放资源并 dispose provider。

时间、cache 与 graph 所有权规则见 [Runtime 契约](Documentation~/RuntimeContracts.SCH.md)。

## 生命周期与线程

Provider 使用 `AnimationTimePolicy.External`，直接传递 Choreography local time。Runtime clip-event
dispatch 关闭。Unity `Animator.fireEvents` 是另一条路径；不希望 clip 产生第二套事件权威时应关闭它。

资源解析、graph 命令与 dispose 都在主线程执行。Adapter 不创建 worker thread。

## 性能与容量

稳态 tick 不使用 LINQ、反射、closure 或 string formatting。Layer 查找使用复制后的 `int[]`。新 clip 与
channel 注册时，dictionary 会分配。

Provider 只在 end/stop commit 后清理非活跃 native cache，保留活跃 playback 节点。

## 诊断与限制

`GetStats()` 报告 active/peak playback、Playable 数、已注册 clip channel、commit、evaluation 与 native
write 计数、缺失或不支持资源、无效 channel、容量拒绝、stale lifecycle 与 cache cleanup。

`CopyPlaybackSnapshots` 返回不可变 runtime snapshot，不暴露可变 graph。

Adapter 不加载、不 retain、不释放资源，也不派发 clip event。

## 验证

| 程序集 | 覆盖范围 |
| --- | --- |
| `CycloneGames.Choreography.AnimationRuntime.Tests.Editor` | 资源类型过滤与缺失 clip |
| `CycloneGames.Choreography.AnimationRuntime.Tests.PlayMode` | Tick 批处理、cross-fade、容量、中断与 native cache 清理 |
| `CycloneGames.Choreography.Integration.Tests.PlayMode` | 跨包资源 lease 与 cache 顺序 |

在 Unity Test Runner 运行包级套件，并从项目级 PlayMode 程序集运行集成套件。
