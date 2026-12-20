# CycloneGames.GameplayFramework.AnimationRuntime

[English](README.md) | 简体中文

## 功能与边界

本包把一个 GameplayFramework `Actor` 连接到一个 `AnimationRuntimeBehaviour`。Actor 子类通过显式调用控制
AnimationRuntime 的启动与关闭，GameplayFramework 和 AnimationRuntime 基础包之间不需要互相引用。

Adapter 不拥有 graph 拓扑。它负责初始化并关闭已有 Runtime 组件、检查 World owner thread，并可持有一个
可选的 `IDisposable` 资源 scope。

## 安装

在 Unity `2022.3.0f1` 或更新版本中安装 `com.cyclone-games.gameplay-framework-animation-runtime`。当前工程
使用 Unity `2022.3.62f3`。

| 项目 | 值 |
| --- | --- |
| UPM 包 | `com.cyclone-games.gameplay-framework-animation-runtime` |
| Runtime 程序集 | `CycloneGames.GameplayFramework.AnimationRuntime` |
| 直接依赖 | `com.cyclone-games.animation-runtime`、`com.cyclone-games.gameplay-framework`、`com.cyclone-games.logging` |
| Runtime 命名空间 | `CycloneGames.GameplayFramework.AnimationRuntime` |

asmdef 引用 `CycloneGames.AnimationRuntime`、`CycloneGames.AnimationRuntime.Core`、
`CycloneGames.GameplayFramework.Core`、`CycloneGames.GameplayFramework.Runtime` 和
`CycloneGames.Logging.Core`。

## 快速开始

在 Actor 的 GameObject 上添加 `ActorAnimationLifecycleAdapter` 和 `AnimationRuntimeBehaviour`。关闭
`AnimationRuntimeBehaviour` 的 `InitializeOnAwake`，然后转发生命周期回调。

以下代码运行在 Runtime 上下文：

```csharp
using CycloneGames.AnimationRuntime;
using CycloneGames.GameplayFramework.AnimationRuntime;
using CycloneGames.GameplayFramework.Runtime;
using UnityEngine;

public sealed class AnimatedPawn : Pawn
{
    [SerializeField] private ActorAnimationLifecycleAdapter animationAdapter;

    protected override void BeginPlay()
    {
        AnimationRuntimeBehaviour runtime =
            animationAdapter.GetComponent<AnimationRuntimeBehaviour>();
        animationAdapter.Bind(this, runtime);

        ActorAnimationLifecycleStatus status = animationAdapter.BeginPlay();
        if (status != ActorAnimationLifecycleStatus.Success)
        {
            Debug.LogError($"Animation startup failed: {status}");
        }
    }

    protected override void EndPlay(EndPlayReason reason)
    {
        animationAdapter.EndPlay(reason);
    }

    protected override void OnWorldUnbound(EndPlayReason reason)
    {
        animationAdapter.EndPlay(reason);
    }
}
```

## 核心概念

`ActorAnimationLifecycleAdapter.Bind` 只绑定一次 Actor 与 Runtime，也可以把一个 `IDisposable` 资源 scope
（例如 clip lease）转交给 adapter 持有。

Actor 没有 live `World`、运行在错误 owner thread 或 Runtime 初始化失败时，`BeginPlay` 返回失败状态。
`EndPlay` 幂等，并且组件销毁后仍可安全调用。

生命周期状态由 `ActorAnimationLifecycleStatus` 表示。Possession 与 Controller 更换不影响这个 adapter。

## 首个工作流

1. 在 Actor 上配置 `AnimationRuntimeBehaviour`。
2. 关闭 Runtime 组件的 `InitializeOnAwake`。
3. 在同一 GameObject 上添加 `ActorAnimationLifecycleAdapter`。
4. 在 Actor 进入 live World 前完成绑定。
5. 从 Actor 的 `BeginPlay` 调用 adapter 的 `BeginPlay`。
6. 从 `EndPlay` 与 `OnWorldUnbound` 调用 adapter 的 `EndPlay`。

如果 Runtime 依赖外部持有的 clip 资源，把该资源 scope 传给 `Bind`。Adapter 会在
`AnimationRuntimeBehaviour.Shutdown` 之后释放它。

## 生命周期与线程

`BeginPlay` 与 `EndPlay` 必须运行在 GameplayFramework World owner thread。Unity 组件销毁是兜底清理路径，
执行相同的关闭顺序。

成功启动后再次调用 `BeginPlay` 返回 `AlreadyPlaying`。正常关闭后返回 `Ended`，组件销毁后返回
`Disposed`。

完整的调用顺序与失败映射见 [生命周期与所有权](Documentation~/LifecycleAndOwnership.SCH.md)。

## 性能与容量

Adapter 没有逐帧 tick、轮询、集合扫描或 Unity event subscription。这些是源码中的结构约束，不代表帧开销
已经测为零。帧成本仍属于已有 Runtime 组件。

## 诊断与限制

组件销毁时的清理异常会写入 GameplayFramework AnimationRuntime 日志通道。`EndPlay` 是清理操作，不返回状态；
需要读取终态时检查 `Status`。

本包不拥有 Animator、graph 拓扑、clip 数据或 gameplay possession 状态。

## 验证

| 程序集 | 覆盖范围 |
| --- | --- |
| `CycloneGames.GameplayFramework.AnimationRuntime.Tests.Editor` | 缺失 World、重复关闭与资源 scope 释放 |
| `CycloneGames.GameplayFramework.AnimationRuntime.Tests.PlayMode` | World 生命周期、Runtime 初始化与释放顺序 |

在 Unity Test Runner 中分别运行 EditMode 与 PlayMode 程序集。
