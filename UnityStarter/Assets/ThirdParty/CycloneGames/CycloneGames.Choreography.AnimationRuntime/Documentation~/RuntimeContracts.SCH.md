# Runtime 契约

`AnimationRuntimeChoreographyProvider` 拥有一张固定拓扑的 `AnimationRuntimeGraph`。Scheduler、asset 与
resource provider 由宿主拥有。

## 时间与 Commit

- Choreography `LocalTime` 写入 `AnimationClipRequest.LocalTime`。
- Graph 固定使用 `AnimationTimePolicy.External`。
- Begin、update 与 end 只修改 Runtime 命令状态。
- 一次 `OnTickEnd` 只执行一次 graph commit。
- 重复 step index 会被忽略。
- `TickIndex` 未指定时，adapter 生成单调本地 step。
- Timeline time 回退时，Runtime tick 标记为 backward。
- Clip event dispatch 关闭，Runtime tick 会抑制事件。

`dispatchClipEvents: false` 不会控制 `Animator.fireEvents`。要求 Choreography 成为唯一 clip event 权威时，
宿主必须关闭该 Animator 选项。

## Channel 映射

`channelToLayer` 在构造时复制。负 channel、越界 channel 与 map 外 channel 都会拒绝。没有显式 map 时，
channel index 直接映射到 Runtime layer，直到 layer count。

Clip channel 按 Choreography clip id 注册。Runtime clip channel 是 byte，dictionary 最多支持 256 项。

## Native cache

End 命令成功后设置 pending cache-clear。下一次 tick end 先提交 end 命令，再清理非活跃 Playable。
`StopAll` 立即停止 playback 并清理 cache。`Dispose` 释放 Runtime graph。

## 资源所有权

Choreography preload 拥有 `IChoreographyResourceHandle`。Resource resolver 拥有 backend lease。Adapter
只读取已解析 clip，不加载、不 retain、不释放。

关闭顺序：

1. 停止 Choreography instance。
2. Tick 一次，使 pending end 命令完成 Commit。
3. Dispose 或 stop provider，清除非活跃 native cache。
4. 释放 Choreography resource handle。
5. Dispose scheduler 与 backend resource provider。

如果 native cache 清理前释放 backend 资源，Playable 可能在 backend 所有权归零后继续引用 clip。

## 线程

Schedule 命令、tick-end commit、snapshot 读取与 dispose 都在 Unity 主线程执行。Adapter 不创建 worker
thread。
