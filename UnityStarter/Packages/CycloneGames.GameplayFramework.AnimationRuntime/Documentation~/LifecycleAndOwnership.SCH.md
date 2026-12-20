# 生命周期与所有权

`ActorAnimationLifecycleAdapter` 协调一个已有 `AnimationRuntimeBehaviour`。GameplayFramework Actor 决定何时
调用 adapter。

## 正常启动

1. Actor 进入 live `World`。
2. Actor 子类调用 `Bind`，或提供两个已序列化的组件引用。
3. `BeginPlay` 解析 World 并检查 owner thread。
4. Adapter 调用 `AnimationRuntimeBehaviour.Initialize`。
5. Runtime 成功初始化后，adapter 状态为 `Success`。

同一组件再次启动时返回 `AlreadyPlaying`。

## 失败映射

| 条件 | 状态 | Runtime 副作用 |
| --- | --- | --- |
| 没有 Actor 引用 | `MissingActor` | 无 |
| 没有 Runtime 引用 | `MissingRuntime` | 无 |
| Actor 不在 live World | `ActorNotInWorld` | 无 |
| World owner thread 错误 | `WrongOwnerThread` | 无 |
| Runtime 初始化失败 | `RuntimeInitializationFailed` | 未进入成功状态 |
| Adapter 已关闭 | `Ended` | 无 |
| Unity 组件已销毁 | `Disposed` | 无 |

## 关闭顺序

`EndPlay`、`Dispose` 与组件销毁进入同一条有界关闭路径：

1. 将 adapter 标记为 ended。
2. 调用 `AnimationRuntimeBehaviour.Shutdown`。
3. 释放可选的 owned resource scope。
4. 设置终态。
5. 两步清理都尝试后，重新抛出第一个清理异常。

资源 scope 在 Runtime shutdown 之后释放。这样 Runtime graph 仍可能引用 clip 时，资源所有权不会提前归零。

## 所有权

GameplayFramework Actor 拥有生命周期调用权。指定的 `AnimationRuntimeBehaviour` 拥有 Animator、graph 与
native Playable。Adapter 只拥有成功传给 `Bind` 的可选 `IDisposable` scope。

Adapter 不拥有 gameplay possession、Actor 销毁策略或 World shutdown 顺序。
