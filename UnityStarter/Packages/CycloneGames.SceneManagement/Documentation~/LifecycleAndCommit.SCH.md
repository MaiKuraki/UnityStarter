# 生命周期与提交点

[English](LifecycleAndCommit.md) | 简体中文 | [SceneManagement](../README.SCH.md)

同一时刻只允许一个切换，它分为可取消的提交前阶段与不可外部打断的提交阶段。

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> PreCommit: SwitchToAsync
    PreCommit --> Idle: 提交前取消 / 校验被拒
    PreCommit --> Commit: 校验全部通过
    Commit --> Recovering: 任一步失败
    Commit --> Idle: 成功
    Recovering --> Idle: 回落完成
```

## 提交前

1. `ISceneTransitionPresenter.ShowAsync` 让遮罩不透明并锁定输入。
2. 目标场景 ID 必须已注册生命周期，否则 `LifecycleNotRegistered`。
3. 常驻场景必须存在，否则 `PersistentSceneMissing`。
4. 目标不得已是当前激活的 StreamingScene，否则 `StreamingSceneAlreadyActive`。

此阶段取消时，当前 StreamingScene 与其租约保持不变；流程隐藏遮罩并返回 `CancelledPreCommit`。校验被拒时调用
`RecoverAsync` 并返回 `Failed`，不加载任何场景。

## 提交

提交点是全部校验通过的时刻。从此刻起外部取消不再生效，每一步都收到不可取消的 token。

1. `SetActiveScene(persistentScene)`。
2. 当前 StreamingScene `OnExitAsync`。
3. 经 provider 执行当前租约 `UnloadAsync`。
4. 当前 StreamingScene `OnFinalizeAsync`。
5. `ISceneMemoryReclaim.ExecuteAsync`。
6. 目标租约 `LoadAsync`（只允许 Additive；租约已在 provider 侧完成激活）。
7. `SetActiveScene(target)`。
8. 目标 StreamingScene `OnInitializeAsync`。
9. 至少一次完整渲染帧后 `ISceneTransitionPresenter.HideAsync`。
10. 目标 StreamingScene `OnEnterAsync`。

任一步失败时，按获取逆序释放本次切换已获取的资源，把常驻场景重新设为 Active Scene，调用 `RecoverAsync`，并返回带
首个失败码的 `Failed`；失败的切换不会调用 `OnExitAsync` 与 `OnEnterAsync`。

## 同一时刻只允许一个切换

一个切换没跑完时，再来的切换一律拒绝：切换进行中再次调用 `SwitchToAsync` 会立即返回 `ConcurrentTransition`，不排队、
不合并、不触碰进行中的切换。

这条规则说的是调用不能重叠，与场景身份无关：目标是当前已激活的 StreamingScene 时以 `StreamingSceneAlreadyActive`
单独失败；离开某个场景之后可以再次进入它。

## 状态与进度

- `IsTransitioning`、`State`、`CurrentStreamingSceneID` 与 `LastResult` 的读取不加守卫且永不抛异常；状态只由
  `SwitchToAsync` 在创建线程上改写。
- 首次切换完成前 `LastResult` 携带 `SceneTransitionStatus.None`。
- 目标生命周期在 `OnInitializeAsync` 期间经 `ISceneTransitionProgressSink` 上报 `SceneTransitionProgress`，流程把每次
  上报转发给呈现端口。

## StreamingScene 生命周期

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;

namespace Game.SceneFlow
{
    public sealed class TitleStreamingSceneLifecycle : ISceneLifecycle
    {
        private readonly ISceneLeaseProvider leaseProvider;
        private ISceneLease lightingLayerLease;

        public TitleStreamingSceneLifecycle(ISceneLeaseProvider leaseProvider)
        {
            this.leaseProvider = leaseProvider;
        }

        public async UniTask OnInitializeAsync(
            ISceneLease lease,
            ISceneTransitionProgressSink progress,
            CancellationToken cancellationToken)
        {
            lightingLayerLease = await leaseProvider.LoadAsync(
                new SceneLoadRequest("title-lighting", bucket: "StreamingScene.Title"),
                cancellationToken);

            progress.Report(new SceneTransitionProgress(lease.SceneID, SceneFlowState.Commit, 1f));
        }

        public UniTask OnEnterAsync(ISceneLease lease, CancellationToken cancellationToken) => UniTask.CompletedTask;

        public async UniTask OnExitAsync(ISceneLease lease, CancellationToken cancellationToken)
        {
            if (lightingLayerLease != null)
            {
                await lightingLayerLease.UnloadAsync(cancellationToken);
                lightingLayerLease = null;
            }
        }

        public UniTask OnFinalizeAsync(ISceneLease lease, CancellationToken cancellationToken) => UniTask.CompletedTask;
    }
}
```
