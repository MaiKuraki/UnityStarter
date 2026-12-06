# Prediction 与所有权契约

`AbilityTask_PlayAnimation` 在一个 GameplayAbilities task 生命周期内拥有一个表现意图。它不拥有 Runtime
graph 或 clip 资源。

## 激活

1. `CreateTask` 校验 ability 与 presenter。
2. `GameplayAbility.CreateAbilityTask<AbilityTask_PlayAnimation>` 创建 task。
3. Task 接收 request 与可选 cancel fade。
4. `OnActivate` 调用 `BeginPlayback`。
5. 成功 handle 把 `HasPlayback` 设为 true。
6. Begin 失败时结束 task。

Task 不调用 `AnimationRuntimeGraph.Commit`。

## Prediction 转换

| 事件 | Task 结果 |
| --- | --- |
| Prediction commit | 清除捕获的 `PredictionKey`，playback 继续 |
| Prediction rollback | 进入 task cancellation，只释放一次意图 |
| 显式 cancel | 停止 playback 并进入基础 cancellation 路径 |
| `StopPlayback` | 释放意图，但不取消 task |
| Task destruction | 释放剩余意图一次 |

`HasPlayback` 在 presenter 调用前清除，因此重复 cancellation 安全。

## Presenter 失败

`EndPlayback` 抛异常时，task 已清除 playback flag 并进入 cleanup。异常随后向外传播。再次 cancel 不会
重复调用 presenter。

## 所有权

GameplayAbilities 拥有 ability、task 与 prediction window。`IAbilityAnimationPresenter` 选择表现目标。
Runtime graph 拥有 playback 状态与 native 资源。Clip 与 Animator 所有权仍在宿主 Runtime。

## 命名

`AbilityTask_*` 是 GameplayAbilities 既有公共族约定。只重命名这两个 adapter task 会让 API 与核心 task、
wait task 和 samples 分离。
