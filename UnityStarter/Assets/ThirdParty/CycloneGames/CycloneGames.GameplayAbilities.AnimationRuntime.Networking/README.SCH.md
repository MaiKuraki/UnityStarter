# CycloneGames.GameplayAbilities.AnimationRuntime.Networking

[English](README.md) | 简体中文

## 功能与边界

本包把 GameplayAbilities prediction result 连接到 AnimationRuntime 网络意图与表现。
`AnimationNetworkAbilityPredictionBridge` 通过客户端 `AnimationNetworkEndpoint` 发送 predicted intent，并
协调 send failure、timeout、terminal result 与 stream epoch 替换。

Bridge 不拥有 transport、GAS prediction journal、graph 或 clip 资源。

## 安装

在 Unity `2022.3.0f1` 或更新版本中安装
`com.cyclone-games.gameplay-abilities-animation-runtime-networking`。当前工程使用 Unity `2022.3.62f3`。

| 项目 | 值 |
| --- | --- |
| UPM 包 | `com.cyclone-games.gameplay-abilities-animation-runtime-networking` |
| Runtime 程序集 | `CycloneGames.GameplayAbilities.AnimationRuntime.Networking` |
| 直接依赖 | `com.cyclone-games.animation-runtime-networking`、`com.cyclone-games.gameplay-abilities-networking` |
| Runtime 命名空间 | `CycloneGames.GameplayAbilities.AnimationRuntime.Networking` |

程序集还会引用两个直接依赖所需的 AnimationRuntime、GameplayAbilities 与 Networking core/runtime 程序集。

## 快速开始

先准备 GAS prediction controller、client endpoint、owner-predicted projection 与 presentation
controller，再创建 bridge。以下代码运行在 Runtime 上下文：

```csharp
using CycloneGames.AnimationRuntime.Networking;
using CycloneGames.GameplayAbilities.AnimationRuntime.Networking;
using CycloneGames.GameplayAbilities.Networking;
using CycloneGames.Networking;

var prediction = new GASAnimationNetworkPredictionController(gasPredictionController);
var bridge = new AnimationNetworkAbilityPredictionBridge(
    prediction,
    clientEndpoint,
    ownerPredictedProjection,
    presentation);

NetworkSendResult sendResult = bridge.PublishPrediction(in intent);
```

Endpoint 必须是 `Client` 角色，projection 必须是 `OwnerPredicted`。角色不符时，bridge 构造函数抛出异常。

## 核心概念

`PublishPrediction` 只接受带 `AnimationNetworkIntentFlags.Predicted` 的 intent。Endpoint 发送失败时停止本地
表现，并返回 endpoint 的发送结果。

`HandleSendFailure`、`HandleTimeout` 与 `HandleResult` 把 prediction 所有权交给
`IAnimationNetworkPredictionController`。Send failure、timeout 与除 `GASCommandStatus.Accepted` 之外的权威
结果都会停止表现。

`ResetEpoch` 要求非零 epoch，并把 GAS prediction、role projection 与 presentation 更新到同一 stream
epoch。

## 首个工作流

1. 为本地 entity 与当前 stream 构建 GAS prediction controller。
2. 创建 client `AnimationNetworkEndpoint` 与 `OwnerPredicted`
   `AnimationNetworkRoleProjection`。
3. 提供负责 graph-local playback 的 presentation controller。
4. 构造 `AnimationNetworkAbilityPredictionBridge`。
5. 发送带 `Predicted` flag 的 intent。
6. Transport failure 或 timeout 转发到对应 bridge 方法。
7. 把 GAS terminal result 交给 `HandleResult`。
8. Host migration 或 stream restart 时替换 epoch。

完整所有权矩阵见 [Prediction bridge 契约](Documentation~/PredictionBridge.SCH.md)。

## 生命周期与线程

Bridge 没有逐帧 tick、timer 或 transport callback registration。调用方必须在 GAS 与 AnimationRuntime
owner flow 中调用。Transport 回调进入 bridge 前必须 marshal 到该线程。

## 性能与容量

Bridge 保存四个对象引用并执行直接方法调用，不增加逐帧分配或集合。协议 framing、prediction storage 与
graph playback 成本属于对应包。

## 诊断与限制

Bridge 返回 endpoint 的 `NetworkSendResult` 与 prediction handler 的结果。它不创建独立日志，也不检查
wire payload。

Prediction handle、entity identity 与 graph-local playback key 不会加入 animation wire payload。

## 验证

`CycloneGames.GameplayAbilities.AnimationRuntime.Networking.Tests.Editor` 覆盖 send failure、timeout、
rejected result 以及三个 owner 的 epoch 替换。
