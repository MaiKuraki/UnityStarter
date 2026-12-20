# Prediction 与 event 契约

`AbilityTask_PlayChoreography` 在一个 ability task 生命周期内拥有一个 scheduler instance。Scheduler 与
asset 仍由宿主或调用方拥有。

## 激活

1. `PlayChoreography` 创建 task，保存 scheduler、asset、request 与可选 event resolver。
2. `Activate` 进入 task activation 路径。
3. Task 校验 scheduler、asset 与所属 AbilitySystemComponent。
4. Task 订阅 scheduler event 与 instance-end notification。
5. `ChoreographyScheduler.Play` 返回捕获的 instance id。
6. 无法取得 instance 时，task 结束。

## Prediction 转换

| 事件 | Task 结果 |
| --- | --- |
| Prediction commit | 保留已有 scheduler instance |
| Prediction rollback | 停止捕获的 instance 并执行 interruption cleanup |
| 显式 cancel | 只停止一次并调用 `OnInterrupted` |
| Instance 自然结束 | 调用 `OnCompleted` 并结束 task |
| Task destruction | 取消订阅 scheduler event 并清理 callback |

Scheduler-local instance id 不会复制到 AbilitySystemComponent 状态或 network payload。

## Event 转发

Task 活跃期间，捕获 instance 的 event 会触发 `OnChoreographyEvent`。可选 resolver 随后把 `EventId`
映射为 `GameplayTag`。

Tag 不是 `None` 时，创建 `GameplayEventData`：

- `EventTag` 来自 resolver；
- `Instigator` 与 `Target` 为所属 AbilitySystemComponent；
- `EventMagnitude` 来自 timeline event；
- `OptionalObject` 来自 timeline string payload。

Callback 与转发异常会记录日志，不阻止 task cleanup。

## 命名

`AbilityTask_*` 前缀与仓库 GameplayAbilities task 族一致。Core task、wait task 与 samples 都使用这套
公共 API 名称。
