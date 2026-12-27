# 窗口生命周期与显隐

[English](WindowLifecycle.md) | 简体中文 | [UIFramework](../README.SCH.md)

## 所有权

- 场景与项目创作侧持有 `UIRoot`、`UILayer`、`UIWindowConfiguration` 和 `UILayerConfiguration` 资产。
- 组合根创建并持有 `UIService`、它的 `IUIWindowAssetProvider` 和 `IUIWindowBinder` 实例。请在开窗前注册好 Binder；存在活跃会话时 `UIService` 拒绝替换 Binder 集合。`IUIWindowBinder` 对象本身仍归调用方释放。
- 每个窗口会话持有自己实例化的窗口 GameObject、获取到的 `IUIAssetLease<T>` 句柄和创建的 `IUIWindowBinding` 实例。清理时先按创建逆序释放 Binding，再销毁窗口并各释放一次租约。
- `UIPresenterBinder` 在 `PresenterBinding.Dispose()` 执行时通过注册的释放回调回收 Presenter。继承 `UIPresenter<TView>` 的自定义 Presenter 在 `base.Dispose()` 中会清空 `View` 引用。

## 窗口状态与回调

`UIWindowState` 是由 `UIService` 管理的会话状态，`UIWindow` 负责校验自身的局部状态转换。

```mermaid
stateDiagram-v2
    [*] --> Created
    Created --> Opening: RunOpenAsync
    Opening --> Open: 调用 OnOpened 前
    Opening --> Closing: 回滚
    Open --> Closing: 请求关闭
    Closing --> Closed: 调用 OnClosed 前
    Closed --> [*]
```

一次打开请求按以下顺序执行：

1. 预留 `WindowId` 并检查 `MaxActiveWindows`。同一 ID 的并发 `OpenAsync` 只有在配置资产与所有 `UIOpenOptions` 字段一致时才合并到同一个会话。
2. 通过 Provider 获取配置与 Prefab 租约，或直接读取 `WindowPrefab` 引用。
3. 把 Prefab 实例化到目标 `UILayer` 下。`Awake` 在 `Instantiate` 内同步执行，早于 `Configuration` 和 `WindowId` 注入；随后 `InitializeRuntime` 注入运行时状态，Binder 按数组顺序执行 `Bind`。需要读取 `Configuration` 或 `WindowId` 的视图初始化请放在 `OnOpening` 或之后的时机。
4. 派发 `OnStartOpen` Binding 回调，调用 `UIWindow.OnOpening`，若配置了 `IUIWindowTransitionDriver` 则执行打开过渡。
5. 把 `State` 切换为 `Open`，调用 `UIWindow.OnOpened`，再派发 `OnFinishedOpen` Binding 回调。

关闭顺序为：先派发 `OnStartClose` Binding 回调，再执行 `RunCloseAsync`（`OnClosing`、关闭过渡、`OnClosed`），最后派发 `OnFinishedClose` Binding 回调。如果关闭过渡或回调抛异常，或结束后仍未到达 `Closed`，`UIService` 会调用 `ForceClosed` 并继续完成清理，确保资源被释放。

## 本地显隐

`IsVisibilityRequested` 与 `SetVisible(bool)` 独立于会话 `State` 管理本地视图显隐：

- `IsVisibilityRequested` 初值为 `true`，只在 `SetVisible` 中写入。`ForceClosed` 和 `OnDestroy` 不会重置它，直接调用 `gameObject.SetActive(...)` 也不会改变它。该属性不序列化，读取时不分配内存。
- `SetVisible(bool)` 是非虚方法，依次更新 `IsVisibilityRequested`、写入 `CanvasGroup`（`alpha`、`interactable`、`blocksRaycasts`）、在 `CullWhenHidden` 开启时执行对应的 `SetActive` 切换，最后调用 `protected virtual void OnVisibilityChanged(bool visible)`。如果窗口没有 `CanvasGroup`，显隐回退为 `gameObject.SetActive(visible)`。
- 子类扩展显隐行为时重写 `OnVisibilityChanged`，不要重写 `SetVisible`，也不要在钩子里调用 `base.OnVisibilityChanged` 或再次调用 `SetVisible`；重入 `SetVisible` 会抛 `InvalidOperationException`。钩子执行时基类 `CanvasGroup` 状态已经写好。
- 在打开过渡进行中调用 `SetVisible(false)` 只会取消这次过渡的局部令牌。只要驱动遵守 `ct` 契约停止自身动画句柄，会话仍会正常提交 `Open` 并执行 `OnOpened` 和 `OnFinishedOpen`。隐藏的视图状态会在 `OnOpened` 之后再次写入，之后调用 `SetVisible(true)` 会直接恢复显示，不重播被打断的打开补间。会话关闭、停机与外部销毁的优先级高于本地显隐。

重写 `OnVisibilityChanged` 可以把本地显隐和窗口自身的输入规则组合在一起：

```csharp
using CycloneGames.UIFramework.Runtime;
using UnityEngine;

public sealed class InputAwareWindow : UIWindow
{
    private bool _inputLocked;

    protected override void OnVisibilityChanged(bool visible)
    {
        ApplyInputPolicy();
    }

    public void SetInputLocked(bool inputLocked)
    {
        _inputLocked = inputLocked;
        ApplyInputPolicy();
    }

    private void ApplyInputPolicy()
    {
        CanvasGroup group = CanvasGroup;
        if (group == null)
        {
            return;
        }

        bool allowInput = IsVisibilityRequested && !_inputLocked;
        group.interactable = allowInput;
        group.blocksRaycasts = allowInput;
    }
}
```

## 关闭、子窗口策略与停机

- `CloseAsync(string windowId, ChildClosePolicy childPolicy = ChildClosePolicy.Reparent, CancellationToken cancellationToken = default)` 在关闭进行中幂等；`windowId` 为 null、空字符串或未知 ID 时返回 `false`。
- `ChildClosePolicy` 处理导航图中已打开的后代窗口：`Reparent` 把子窗口接回被移除窗口的活跃 Opener，`Cascade` 关闭整个子树，`Detach` 让子窗口脱离父节点保持打开。未启用导航服务时，不会按策略遍历子窗口。
- 一次关闭影响多个会话时（例如 `Cascade`），所有受影响节点在调用开始时一次性离开导航图。关闭按逆深度优先顺序（后代先于祖先）启动，启动下一个窗口前不会等待上一个窗口的过渡结束。同步 Binding 的 `OnStartClose` 回调遵循该启动顺序；完成顺序（`OnClosed`、`OnFinishedClose`、清理）取决于各窗口自身的过渡与异步 Binding 耗时。
- `CloseAsync` 在所有受影响会话完成清理后才完成。只有一个失败时原样抛出该异常，多个失败时按关闭启动顺序聚合成 `AggregateException` 抛出。取消调用方 Token 只停止该调用者的等待；已经开始的会话清理会继续执行到完成。
- `IsSceneBound` 在打开请求被接受时记录当前活跃场景句柄；窗口进入 `Open` 后若活跃场景切换则自动关闭。单次请求可用 `UIOpenOptions.SceneBoundOverride` 覆盖配置中的开关。
`Immediate` 停机时直接清理会话并取消未完成请求。`Animated` 跳过尚未打开的窗口，按相反顺序关闭已打开的会话。所有关闭动画和回调共用 `MaxAnimatedShutdownSeconds` 预算，默认 30 秒，必须为正值。超时后服务清理剩余窗口，并通过 `AggregateException` 返回 `TimeoutException`。
- `Dispose()` 是主线程上的同步兜底方法。停机时优先用一个在停机期间仍有效的 Token 等待 `ShutdownAsync` 完成。

`MaxProviderDrainSeconds` 默认为 5 秒。释放会话后，窗口加载与预热中尚未返回的资源请求共用这段等待时间。设为 0 会无限等待。迟到的租约仍由服务在主线程释放。

## 导航与过渡

构造 `UIService` 之前，把 `IUINavigationService`（通常是 `UINavigationService`）赋给 `UIServiceOptions.NavigationService` 即可启用导航。导航图只跟踪活跃会话：Opener 必须已经打开且不能等于子窗口的 `WindowId`；节点离开图时其 `context` 引用一并释放。

`NavigateAsync(leavingWindowId, enteringWindowId, coordinator, direction, enteringOptions, cancellationToken)` 执行一次协同过渡：

1. 离开窗口必须已经处于打开状态，进入窗口 ID 必须与离开窗口 ID 不同，且同一服务上不能有另一个正在执行的 `NavigateAsync`（重叠调用会抛 `InvalidOperationException`）。
2. 如果进入窗口尚未打开，`UIService` 会把它打开，并自动令 `openerId = leavingWindowId`、抑制窗口自身的打开过渡；`enteringOptions` 中的 `context`、`sceneBoundOverride`、`assetLoadContext` 和 `transitionDriver` 会传入打开流程。
3. 传入的 `IUITransitionCoordinator` 在离开与进入两个窗口实例之间执行过渡动画。
4. 关闭离开窗口（按 `ChildClosePolicy.Reparent`）是不可逆提交点。提交点之前被取消时，会关闭本次新打开的进入窗口（按 `Detach`）并尝试回滚；提交点之后取消调用方 Token 不会再回滚已进入的窗口。

内置协调器有 `CrossFadeTransitionCoordinator` 和 `SlideTransitionCoordinator`，都基于 `Time.unscaledDeltaTime` 计时，并在取消时于 `finally` 中恢复过渡开始时捕获的 `CanvasGroup` 数值和位置。`SlideTransitionCoordinator` 在 `NavigationDirection.Replace` 下使用交叉淡入淡出。

单窗口过渡通过 `UIServiceOptions.DefaultTransitionDriver` 或 `UIOpenOptions.TransitionDriver` 指定 `IUIWindowTransitionDriver`。只有外部逻辑负责完整开关动画时才传 `suppressWindowTransition: true`。DOTween、LitMotion 和 PrimeTween 驱动都在非缩放时间上执行 `CanvasGroup`（及可选变换属性）补间，因此 `Time.timeScale == 0` 暂停游戏时也能正常完成动画。

自定义 `IUIWindowTransitionDriver` 必须响应 `ct`：取消时停止并释放自己的补间或动画句柄，结束返回的 `UniTask`，不能留下在完成后继续触碰窗口的后台回调。驱动不负责在取消时恢复 `interactable` 或 `blocksRaycasts`，内置单窗口驱动在 `ct` 取消时会跳过终态视觉设置。会话层的取消与失败回滚由 `UIService` 负责：通过 `ForceClosed` 和会话清理把受管会话收敛到 `Closed` 并释放资源。

`IUINavigationService.CurrentWindow` 是注册顺序中最后一个仍存活的节点：`Register` 把它设为刚注册的 ID，`Unregister` 把它重置为剩余注册项的最后一项（全部移除后为 `null`），`Clear` 把它置为 `null`。它只是一个登记顺序上的末尾标记，不代表屏幕最上层或输入焦点：视觉层叠由 `UILayer` 和 `Priority` 决定，UGUI 焦点由 `EventSystem.currentSelectedGameObject` 决定，本地隐藏的窗口（`SetVisible(false)`）也仍在导航图中。`Reparent` 和 `Detach` 只移除目标自身的注册项，`Cascade` 移除目标子树，因此关闭后 `CurrentWindow` 是剩余注册项的末尾，不一定是被关闭窗口的 Opener。

处理返回键（Back）时，先用 `ResolveBackTarget(windowId)`、`GetOpener(windowId)` 或 `CopyChildren` 从关系图里找候选目标，再叠加项目自己的优先级、可见性和模态规则决定是否调用 `CloseAsync`。需要读取活动窗口或历史快照时，把调用方预分配的列表传给 `CopyHistory`、`CopyActiveWindows`、`CopyLayerRuntimeStats` 等 `Copy*` 方法，避免每次查询新建列表。
