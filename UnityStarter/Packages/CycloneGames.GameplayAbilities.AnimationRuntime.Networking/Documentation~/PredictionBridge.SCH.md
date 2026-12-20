# Prediction bridge 契约

`AnimationNetworkAbilityPredictionBridge` 是协调 seam。Prediction window 由
`GASNetworkPredictionController` 拥有，presentation 由 `IAnimationNetworkPresentationControl` 拥有。

## 构造

构造函数要求：

- 一个 `IAnimationNetworkPredictionController`；
- 一个角色为 `Client` 的 `AnimationNetworkEndpoint`；
- 一个角色为 `OwnerPredicted` 的 `AnimationNetworkRoleProjection`；
- 一个 `IAnimationNetworkPresentationControl`。

内置 `GASAnimationNetworkPredictionController` 直接委托已有 `GASNetworkPredictionController`。

## Predicted intent

Intent 没有 `AnimationNetworkIntentFlags.Predicted` 时，`PublishPrediction` 返回
`NetworkSendStatus.InvalidPayload`。Endpoint 发送失败时停止本地表现。

Bridge 不会把 prediction key 或 graph-local handle 加入 `AnimationNetworkIntent`。

## 终态路径

| 事件 | Prediction 动作 | Presentation 动作 |
| --- | --- | --- |
| Send failure | `HandleSendFailure` | Stop |
| Timeout | `HandleTimeout` | Stop |
| Accepted result | `HandleResult` commit | 继续运行 |
| Rejected 或其他终态 | `HandleResult` rollback | Stop |

`HandleResult` 把原始 `GASCommandResult` 交给 GAS controller。Controller 校验 epoch、entity、grant 与
sequence 后才修改 prediction window。

## Epoch 替换

`ResetEpoch` 拒绝零值，然后依次调用：

1. `IAnimationNetworkPredictionController.ResetEpoch`；
2. `AnimationNetworkRoleProjection.ResetEpoch`；
3. `IAnimationNetworkPresentationControl.ResetEpoch`。

三个 owner 必须使用相同 stream epoch。Bridge 不包含 transport 生命周期。

## 线程

Bridge 是 direct-call 对象，没有 queue 或 lock。Transport result 进入 bridge 前必须 marshal 到 GAS 与
AnimationRuntime owner thread。
