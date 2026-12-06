# 资源所有权

`AssetManagementResourceProvider` 是 Choreography handle 与一个 `IAssetPackage` 之间的 bridge。它不拥有
package，也不实现 AssetManagement cache policy。

## Reference 映射

| Choreography 字段 | AssetManagement 用法 |
| --- | --- |
| `Address` | `LoadAssetAsync` location |
| `Tag` | bucket |
| 构造函数 `owner` | load owner |
| `Provider`、`Group` | Choreography 路由元数据 |

## Lease 模型

每个不同的成功 reference 创建一个 `ResourceEntry` 和一个 backend
`IAssetHandle<UnityEngine.Object>`。Entry 实现 `IChoreographyResourceHandle`。

同一 reference 重复 load 时增加 `RefCount` 并返回同一 handle。释放一个 lease 会递减计数，计数归零时
dispose backend handle。

Provider 不是线程安全的，所有方法都应在 Unity 主线程调用。

## Pending 与失败请求

`PendingRequestCount` 在 backend handle 完成或最后一个 lease 释放前保持计数。Completion observation
幂等。

达到 retained-entry ceiling 或 backend 返回 null handle 时，返回 `FailedResourceHandle`。该 handle 的
`IsDone` 为 true，`Succeeded` 为 false，带错误字符串，不释放任何 backend 资源。

## 关闭

AnimationRuntime 的唯一安全关闭顺序：

1. 停止 Choreography instance。
2. Tick 一次，使 pending animation end command 完成 Commit。
3. 清除非活跃 AnimationRuntime native cache。
4. 释放 Choreography resource handle。
5. Dispose runtime graph 与 scheduler。

`ReleaseAll` 强制释放全部 retained entry 并重置 active lease。只能在宿主已经停止所有 consumer 后使用。

## 容量

默认 retained ceiling 为 `4_096`，绝对上限为 `65_536`。容量按不同 retained reference 计数，不按请求数
或 backend cache byte 计数。
