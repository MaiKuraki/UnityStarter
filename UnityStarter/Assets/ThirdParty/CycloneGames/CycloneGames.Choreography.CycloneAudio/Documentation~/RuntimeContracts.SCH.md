# Runtime 契约

`CycloneAudioProvider` 是 Choreography sample 到 `IAudioService` 的 bridge。它拥有 tracked voice 记录，
不拥有 audio bank 或 backend audio memory。

## 构造函数策略

公共构造重载支持以下组合：

| Service | Emitter | Bank state | Log writer | Active ceiling |
| --- | --- | --- | --- | --- |
| 必需 | 必需 | 可选 | 默认 channel | `1_024` |
| 必需 | 必需 | 可选 | 默认 channel | 显式 |
| 必需 | 必需 | 可选 | 显式 | `1_024` |
| 必需 | 必需 | 可选 | 显式 | 显式 |

显式 ceiling 必须大于 0，且不超过 `65_536`。场景组件使用默认 ceiling。

## Event 解析

接受 `AudioEvent`、`BackendCue` 与 `Generic` reference。`ChoreographyResourceReference.Address` 非空时作为
event name，否则使用 `ChoreographyClip.Id`。

可选 `ICycloneAudioBankState` 检查 `ChoreographyResourceReference.Group`。Bank 未加载时，在调用
`IAudioService.PlayEvent` 前拒绝 playback。

## Voice 身份

只有 `ChoreographyClip.HasDuration` 为 true 或 clip loop 时，provider 才跟踪 voice。Voice key 包含：

- instance id；
- playback channel；
- clip channel；
- clip id。

替换已有 key 时，只有新 event 成功启动后才停止旧 tracked voice。`UpdateClip` 把 clamp 后的 sample
weight 作为音量。`EndClip` 移除并停止匹配的 tracked voice。

## 容量与诊断

Active-handle ceiling 统计 tracked voice。新 voice 达到 ceiling 时拒绝，并同时计入 failed 与 rejected
request。`StopAll` 停止全部 tracked voice 并清空 table。

`ChoreographyCycloneAudioMemoryStats` 只包含 bridge counter。Bank memory、clip byte 与 backend voice
仍由 CycloneGames.Audio 拥有。

## 组件生命周期

`CycloneAudioProviderBehaviour` 可被识别为 `IAudioProvider`。`StopTrackedEventsOnDestroy` 开启时，
组件销毁会停止 tracked event。

所有 playback 调用与销毁都要求 Unity 主线程。
