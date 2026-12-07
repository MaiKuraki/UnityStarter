# CycloneGames.GameplayFramework.AnimationRuntime.Networking

[English](README.md) | 简体中文

## 功能与边界

本包在 GameplayFramework AnimationRuntime 的生命周期之上增加网络 stream epoch 替换与表现层关闭。
`ActorAnimationNetworkLifecycleAdapter` 协调以下对象：

- Actor World 生命周期；
- 已有 `ActorAnimationLifecycleAdapter`；
- `AnimationNetworkEndpoint`；
- `IAnimationNetworkPresentationControl`。

回调顺序由产品 Actor 子类控制。Adapter 不创建 transport，不轮询连接，也不会在 host migration 时复制
Playable 或骨骼状态。

## 安装

在 Unity `2022.3.0f1` 或更新版本中安装
`com.cyclone-games.gameplay-framework-animation-runtime-networking`。当前工程使用 Unity `2022.3.62f3`。

| 项目 | 值 |
| --- | --- |
| UPM 包 | `com.cyclone-games.gameplay-framework-animation-runtime-networking` |
| Runtime 程序集 | `CycloneGames.GameplayFramework.AnimationRuntime.Networking` |
| 直接依赖 | `com.cyclone-games.animation-runtime-networking`、`com.cyclone-games.gameplay-framework-animation-runtime` |
| Runtime 命名空间 | `CycloneGames.GameplayFramework.AnimationRuntime.Networking` |

先安装 GameplayFramework AnimationRuntime，本包需要其中的 `ActorAnimationLifecycleAdapter`。

## 快速开始

在组合根配置 adapter，然后转发生命周期回调。以下代码运行在 Runtime 上下文：

```csharp
using CycloneGames.AnimationRuntime.Networking;
using CycloneGames.GameplayFramework.AnimationRuntime;
using CycloneGames.GameplayFramework.AnimationRuntime.Networking;
using CycloneGames.Networking;

public void ConfigureNetworkAnimation(
    ActorAnimationNetworkLifecycleAdapter adapter,
    CycloneGames.GameplayFramework.Runtime.Actor actor,
    ActorAnimationLifecycleAdapter runtimeLifecycle,
    IAnimationNetworkPresentationControl presentation,
    AnimationNetworkEndpoint endpoint,
    INetConnection peer)
{
    adapter.Bind(
        actor,
        runtimeLifecycle,
        presentation,
        endpoint,
        peer,
        streamEpoch: 1u);
}
```

从 Actor 的 `BeginPlay` 调用 `adapter.BeginPlay()`。权威 stream 变化时调用
`adapter.ApplyAuthorityEpoch(newEpoch)`。从 `EndPlay` 与 `OnWorldUnbound` 调用
`adapter.EndPlay(reason)`。

## 核心概念

Stream epoch 标识一个连接生命周期内的表现权威。`0` 是无效值，与当前值相同的 epoch 会返回
`AlreadyAtEpoch`。

`BeginPlay` 先初始化 Runtime，再把 presentation 重置到当前 epoch。新 epoch 会先调用
`AnimationNetworkEndpoint.ForgetPeer` 移除旧 peer，再重置 presentation。

`EndPlay` 依次停止 presentation、忘记 peer、关闭 AnimationRuntime。每步最多执行一次，全部清理尝试后
重新抛出第一个异常。

## 首个工作流

1. 配置 `ActorAnimationLifecycleAdapter` 及其 Runtime。
2. 创建或取得客户端或权威端 `AnimationNetworkEndpoint`。
3. 创建与角色相符的 `IAnimationNetworkPresentationControl`。
4. 用非零初始 epoch 调用 `Bind`。
5. 从 Actor 生命周期调用 `BeginPlay`。
6. Host migration 选择新 stream 时调用 `ApplyAuthorityEpoch`。
7. 把 `EndPlay` 转发给 adapter，使表现与 Runtime 一起关闭。

`Bind` 中的 endpoint 与 peer 可省略。传入时，host migration 会从 endpoint 的 peer readiness 状态中
移除旧 peer。

## 生命周期与线程

启动与 epoch 替换前，adapter 均检查 Actor World owner thread。组件没有 Update、observer 或后台回调。

完整顺序与失败行为见 [网络生命周期契约](Documentation~/NetworkLifecycle.SCH.md)。

## 性能与容量

Adapter 只执行显式生命周期逻辑，没有逐帧 polling 或 reflection scan。网络 transport 吞吐与
AnimationRuntime 表现开销仍属于对应包。

## 诊断与限制

`Status` 表示最近一次或最终生命周期结果。Adapter 不执行 handshake 或消息校验，这些职责在
`AnimationNetworkEndpoint`。

Runtime shutdown 交给 `ActorAnimationLifecycleAdapter`。网络 adapter 不拥有 Animator、资源 scope 或
transport。

## 验证

| 程序集 | 覆盖范围 |
| --- | --- |
| `CycloneGames.GameplayFramework.AnimationRuntime.Networking.Tests.Editor` | World 外失败与重复关闭 |
| `CycloneGames.GameplayFramework.AnimationRuntime.Networking.Tests.PlayMode` | World 生命周期、epoch 替换与表现层关闭 |

在 Unity Test Runner 中分别运行 EditMode 与 PlayMode 程序集。
