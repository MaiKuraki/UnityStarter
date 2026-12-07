# CycloneGames.GameplayAbilities.AnimationRuntime

[English](README.md) | 简体中文

## 功能与边界

本包把一个 GameplayAbilities prediction window 连接到一个 AnimationRuntime 表现意图。它提供
`AbilityTask_PlayAnimation`、presenter seam 与 headless presenter，GameplayAbilities 和 AnimationRuntime
基础程序集之间不需要互相引用。

Task 拥有意图生命周期。指定 Runtime graph 或 behaviour 拥有 graph evaluation、native Playable 与 clip
资源。

## 安装

在 Unity `2022.3.0f1` 或更新版本中安装 `com.cyclone-games.gameplay-abilities-animation-runtime`。
当前工程使用 Unity `2022.3.62f3`。

| 项目 | 值 |
| --- | --- |
| UPM 包 | `com.cyclone-games.gameplay-abilities-animation-runtime` |
| Runtime 程序集 | `CycloneGames.GameplayAbilities.AnimationRuntime` |
| 直接依赖 | `com.cyclone-games.animation-runtime`、`com.cyclone-games.gameplay-abilities`、`com.cyclone-games.gameplay-tags` |
| Runtime 命名空间 | `CycloneGames.GameplayAbilities.AnimationRuntime` |

Runtime 程序集引用 `CycloneGames.AnimationRuntime`、`CycloneGames.AnimationRuntime.Core`、
`CycloneGames.GameplayAbilities.Core` 与 `CycloneGames.GameplayAbilities.Runtime`。

## 快速开始

先创建 presenter，再从 ability activation 启动 task。以下代码运行在 Runtime 上下文：

```csharp
using CycloneGames.AnimationRuntime;
using CycloneGames.GameplayAbilities.AnimationRuntime;

IAbilityAnimationPresenter presenter =
    new AnimationRuntimeAbilityPresenter(animationRuntimeBehaviour);

AnimationClipRequest request = new AnimationClipRequest(
    101,
    playbackChannel: 0,
    layer: 0,
    attackClip,
    localTime: 0d,
    weight: 1f);

AbilityTask_PlayAnimation task = AbilityTask_PlayAnimation.CreateTask(
    this,
    presenter,
    in request,
    new AnimationFade(0.08f, 0f, 0d));
```

这里的 `this` 是正在激活的 `GameplayAbility`。`CreateTask` 中启动 task，并写入一次 `BeginPlayback`。
Graph 仍由宿主 Runtime 在 Commit 阶段求值。

无 Animator 的 Dedicated Server 或测试可使用 `NullAbilityAnimationPresenter.Instance`。它遵循同一 task
生命周期，返回有效 playback handle，但不创建 graph。

## 核心概念

Task 捕获所属 ability 当前的 `PredictionKey`。Prediction commit 只清除 task key，不会重播动画。
Rollback 与 cancel 最多释放同一 playback intent 一次。

`IAbilityAnimationPresenter` 是 task 与表现层之间的冷路径 seam。内置
`AnimationRuntimeAbilityPresenter` 可指向 `AnimationRuntimeBehaviour` 或已有 `AnimationRuntimeGraph`。

`AbilityTask_PlayAnimation` 沿用 GameplayAbilities runtime 与 samples 中既有的 `AbilityTask_*` 族命名。

## 首个工作流

1. 给 presenter 指定已初始化的 Runtime graph 或 behaviour。
2. 用当前 clip、layer 与 channel 构造 `AnimationClipRequest`。
3. 在 ability 中调用 `AbilityTask_PlayAnimation.CreateTask`。
4. 让 Runtime graph 在初始命令之后执行 Commit。
5. 调用 `CancelTask`，或由 prediction rollback 关闭窗口。
6. 非 cancel 场景需要淡出时调用 `StopPlayback`。

完整状态转换见 [Prediction 与所有权契约](Documentation~/PredictionContracts.SCH.md)。

## 生命周期与线程

Task 创建、激活、commit、rollback 与 cancel 均遵循 GameplayAbilities owner flow。本包不增加逐帧 tick
或后台 worker。目标 Runtime graph 继续负责自己的主线程与 native playback 约束。

## 性能与容量

Adapter 不执行逐帧集合操作、LINQ 或字符串格式化。激活与取消属于冷路径。命令写入后，graph 工作由宿主
Runtime 组件执行。

## 诊断与限制

`BeginResult`、`EndStatus` 与 `HasPlayback` 暴露 task-local 结果。Presenter 异常不会被吞掉，task cleanup
会先执行，再让异常离开 task callback。

本包不拥有 prediction window、graph 拓扑、clip、Animator 或 ability activation policy。

## 验证

| 程序集 | 覆盖范围 |
| --- | --- |
| `CycloneGames.GameplayAbilities.AnimationRuntime.Tests.Editor` | Prediction commit、rollback、null presenter 与 presenter failure |
| `CycloneGames.GameplayAbilities.AnimationRuntime.Tests.PlayMode` | Runtime graph playback、commit 与 cancellation fade |

在 Unity Test Runner 中运行两个程序集。
