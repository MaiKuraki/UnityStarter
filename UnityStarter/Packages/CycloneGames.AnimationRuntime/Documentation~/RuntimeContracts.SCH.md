# AnimationRuntime 运行时契约

[English](RuntimeContracts.md) | [包入口](../README.SCH.md)

本文记录嵌入、扩展或修改 runtime 时必须保持的契约。

## 时间模型

`AnimationTick` 是唯一 commit 时钟：

| 字段 | 契约 |
| --- | --- |
| `ClipTime` | `TickDriven` playback 折叠为 clip-local 时间的绝对时钟 |
| `TransitionTime` | fade、layer ramp 与 exit window 使用的时钟 |
| `StepIndex` | 单调 step 身份；已经提交的值可安全重复提交 |
| `Source` | tick 的诊断来源 |
| `IsBackward` | 宿主时钟向后移动 |
| `SuppressEvents` | 推进姿势与权重，但不派发 marker |

非有限时钟被钳制为 0。有限时钟乘以有限 speed 仍可能溢出；`AnimationClockMath` 会拒绝该 step，graph 保持最后
一个有限姿势。

`AnimationTimePolicy` 是 graph 默认值。`AnimationClipRequest.TimeMode` 可以覆盖单个 playback：

| 模式 | 有效时钟 |
| --- | --- |
| `Inherit` | 使用 graph 策略 |
| `External` | 读取每次请求的 `LocalTime` |
| `TickDriven` | 折叠 `ClipTime`、speed、loop mode 与区间起点 |

External 与 tick-driven playback 可以共享一张 graph。Tick-driven 切回 external 时，下一次 update 会 seek 到请求
时间。

## Playback 身份

`AnimationPlaybackKey` 由 `InstanceId`、`PlaybackChannel`、`Layer` 与 `ClipChannel` 组成。每个 key 只能有一个
当前请求。再次启动相同 key 会原位替换已有 playback。

槽位复用会递增 32 位 generation。`AnimationPlaybackHandle` 携带 generation，因此槽位复用后
`IsPlaybackAlive(handle)` 返回 false。

正常失败通过 `AnimationPlaybackResult` 或 `AnimationOperationStatus` 返回。状态区分无效 clip、range 不匹配、
容量拒绝、external source、stale handle 与 graph 不匹配。

## Commit 顺序

Playback 变更 API 只更新待处理 runtime 状态。`Commit(tick)` 依次执行：

1. 拒绝已提交的重复 `StepIndex`。
2. 解析活动 playback 的时钟与有效时间模式。
3. 应用权重、fade、range 与 root-motion policy。
4. 写入变化的 clip 时间与 mixer 输入。
5. Native 状态变脏时求值 owned graph。
6. 派发 clip 事件、exit-time transition 与 fade completion。
7. 发布新的 step 身份。

Commit 失败时不会发布 step index，因此同一步号可以重试。

## Clip 事件

Marker 从 `AnimationClip.events` 复制、稳定排序并保留为 runtime 数据。

- 首次 commit 扫描 `[0, current]`。
- 后续扫描 `(previous, current]`。
- Loop wrap 扫描 `(previous, 1]` 与 `[0, current]`。
- 非完整 range 把 marker 时间重映射为 range-relative progress。
- Backward seek 抑制 marker。
- 派发顺序为 clip 事件、exit time、fade completion。

事件扫描受 `AnimationRuntimeLimits.MaxSweepLegs` 限制。单次 commit 的待派发 marker 有上限，并保留到
`SteadyClipEventQueueCapacity`。`EnsureClipEventCapacity()` 是冷路径预留 API；`TrimEventBuffers()` 是正常缩容
的唯一入口。

## 层与 Mask

Graph 最多支持 8 层。第 0 层是 base pose，不能使用 soft mask。Descriptor 可以携带：

- `AvatarMask`；
- additive mode 与层权重；
- playback 容量；
- foot IK 与 Playable IK 标记；
- root-motion policy；
- `WeightedBoneMask`。

`WeightedBoneMask` 保存相对 Animator 根节点的 Transform 路径。AvatarMask 上的一/零权重使用 native mask 路径。
零与分数权重使用 Burst job：先捕获 lower pose，再合成层结果。完整层已经包含权重 1 骨骼的结果，因此这些骨骼
会被省略。

Exact soft mask 为每个启用层分配一条 compact persistent native binding 数组。没有 exact soft mask 的 graph
不创建 mask job 或 native 软 mask buffer。

## 确定性与重放

`ResetToTick(tick)` 清理 transition anchor、exit cursor、event window 与排队事件，不重建 Playable 拓扑。Replay
commit 可使用 `SuppressEvents` 推进姿势而不重复玩法 marker。

`ComputePoseHash()` 用 FNV-1a 哈希活动层与 playback 状态。动画状态不写入 gameplay snapshot；宿主记录输入，
再从干净 tick 重放。

## Unity 相位与 Root Motion

`AnimationRuntimeBehaviour` 在选定的 `AnimationCommitPhase` 工作：

| 相位 | 要求 |
| --- | --- |
| `Update` | `Animator.updateMode` 为 `Normal` |
| `LateUpdate` | `Animator.updateMode` 为 `Normal` |
| `FixedUpdate` | `Animator.updateMode` 为 fixed-step 模式 |

Runtime 不写 `Transform`。`RootMotionOwnership.Backend` 下，`OnAnimatorMove` 通过 `RootMotionApplied` 只转发一次
合并 delta；`External` 下由移动组件消费 `Animator.deltaPosition`；`Disabled` 下忽略 root motion。

层与请求 policy 可以 suppress 或 provide horizontal、vertical 与 rotation 轴。同一轴冲突时 suppress 优先。
一个 Animator 只能有一个 root-motion consumer。

`FixedUpdate` commit 要求移动代码在同一物理步内消费 delta。相机构型与物理配置仍由宿主负责。

## Native 所有权

Owned `AnimationRuntimeGraph` 创建并销毁 graph、output、mixer 与缓存 clip Playable。调用方拥有全部
`AnimationClip` 资源。

`AnimationRuntimeTree` 不销毁调用方的根 graph 或 output。调用 `Dispose()` 时，它只销毁 runtime 拥有的子树节点。

释放顺序：

1. 停止 playback。
2. 调用 `ClearCachedPlayables()`。
3. 释放 clip 资源或 lease。
4. Dispose owned graph 或 runtime tree。

## 容量与分配边界

| 边界 | 行为 |
| --- | --- |
| Graph 构造 | 分配固定层、mixer、slot 与 transition 存储 |
| 首次使用非完整 range | 分配固定槽位数的 range 表 |
| 首次使用非 external root-motion policy | 分配固定槽位数的 policy 表 |
| Exact soft mask 初始化 | 为每个启用层分配 compact native binding record |
| 事件预热 | 分配排序后的 marker 数组与保留派发容量 |
| 稳态 commit | 队列容量足够且回调不分配时，应无托管分配 |

Evidence suite 检查 64-byte playback 布局、188-byte 固定 hot/cold 槽位占用与 warm commit 分配。帧时间或平台性能
结论需要单独测量。
