# 网络生命周期契约

`ActorAnimationNetworkLifecycleAdapter` 是宿主侧协调器。它不拥有 `AnimationNetworkEndpoint`、transport
peer 或 AnimationRuntime graph 状态。

## BeginPlay 顺序

1. Adapter 已销毁或已关闭时返回对应终态。
2. 已成功启动时返回 `AlreadyPlaying`。
3. 解析可选组件引用。
4. 校验 Actor、Runtime lifecycle、presentation 与非零 stream epoch。
5. 解析 live World 并检查 owner thread。
6. 调用 `ActorAnimationLifecycleAdapter.BeginPlay`。
7. 把 presentation 重置到当前配置的 stream epoch。
8. 标记 adapter 正在运行。

任一校验失败只返回状态，不改动 presentation。

## Epoch 替换

替换 epoch 需要 adapter 已启动，新值非零且不同于当前值。替换顺序如下：

1. 从 endpoint 忘记旧 peer。
2. 把 presentation 重置到新 epoch。
3. 在 adapter 上发布新 epoch。

Adapter 不转移 playback handle、graph-local 状态或骨骼变换。新 presentation epoch 从自己的空状态开始。

## 关闭顺序

`EndPlay`、`Dispose` 与组件销毁共用一条幂等路径：

1. 停止 presentation controller。
2. 从 endpoint 忘记 peer。
3. 交给 `ActorAnimationLifecycleAdapter` 关闭。
4. 发布终态。
5. 三步清理都尝试后，重新抛出第一个异常。

该顺序保证旧 presentation owner 不会在 Runtime 与资源关闭之后继续运行。

## 所有权

Actor 拥有调用顺序。Endpoint 拥有协议注册与 peer readiness。GameplayFramework AnimationRuntime 拥有
Runtime 与资源关闭。Network presentation adapter 拥有 graph-local 表现状态。
