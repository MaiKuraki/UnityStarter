# Window lifecycle and visibility

English | [简体中文](WindowLifecycle.SCH.md) | [UIFramework](../README.md)

## Ownership

- The scene and project authoring layer own `UIRoot`, `UILayer`, `UIWindowConfiguration`, and `UILayerConfiguration` assets.
- The composition root creates and owns `UIService`, its `IUIWindowAssetProvider`, and its `IUIWindowBinder` instances. Register binders before opening windows; `UIService` rejects binder set changes while sessions are active. `IUIWindowBinder` instances themselves remain owned by the caller.
- Each window session owns its instantiated window GameObject, its acquired `IUIAssetLease<T>` handles, and its created `IUIWindowBinding` instances. Cleanup disposes bindings in reverse creation order, then destroys the window and disposes each lease once.
- `UIPresenterBinder` releases presenters through their registered release callback when `PresenterBinding.Dispose()` runs. Custom presenters inheriting `UIPresenter<TView>` clear `View` inside `base.Dispose()`.

## Window states and callbacks

`UIWindowState` is the session state owned by `UIService`; `UIWindow` enforces local state transitions.

```mermaid
stateDiagram-v2
    [*] --> Created
    Created --> Opening: RunOpenAsync
    Opening --> Open: before OnOpened
    Opening --> Closing: rollback
    Open --> Closing: close request
    Closing --> Closed: before OnClosed
    Closed --> [*]
```

An open request runs in this order:

1. Reserve `WindowId` and check `MaxActiveWindows`. Concurrent `OpenAsync` calls with the same ID join one session only when the configuration and all `UIOpenOptions` values match.
2. Acquire configuration and prefab leases through the provider, or read the direct `WindowPrefab` reference.
3. Instantiate the prefab under the target `UILayer`. `Awake` runs synchronously inside `Instantiate` before `Configuration` and `WindowId` are injected; `InitializeRuntime` then injects runtime state, and binders run `Bind` in array order. Put view initialization that needs `Configuration` or `WindowId` in `OnOpening` or later.
4. Dispatch `OnStartOpen` binding callbacks, invoke `UIWindow.OnOpening`, and run the open transition through `IUIWindowTransitionDriver` if one is configured.
5. Transition `State` to `Open`, invoke `UIWindow.OnOpened`, and dispatch `OnFinishedOpen` binding callbacks.

Closing runs `OnStartClose` binding callbacks, then `RunCloseAsync` (`OnClosing`, close transition, `OnClosed`), then `OnFinishedClose` binding callbacks. If a close transition or callback fails or leaves the window short of `Closed`, `UIService` calls `ForceClosed` and continues cleanup so resources are still released.

## Local visibility

`IsVisibilityRequested` and `SetVisible(bool)` manage local view visibility independently of session `State`:

- `IsVisibilityRequested` defaults to `true` and is written only by `SetVisible`. `ForceClosed` and `OnDestroy` do not reset it, and direct `gameObject.SetActive(...)` calls do not update it. It is not serialized and allocates no memory when read.
- `SetVisible(bool)` is non-virtual. It updates `IsVisibilityRequested`, writes `CanvasGroup` (`alpha`, `interactable`, `blocksRaycasts`), applies `CullWhenHidden` `SetActive` toggling when `CullWhenHidden` is enabled, and calls `protected virtual void OnVisibilityChanged(bool visible)`. If no `CanvasGroup` is present, visibility falls back to `gameObject.SetActive(visible)`.
- Subclasses override `OnVisibilityChanged` instead of `SetVisible` and do not call `base.OnVisibilityChanged` or call `SetVisible` from inside the hook; re-entering `SetVisible` throws `InvalidOperationException`. The hook runs after the base `CanvasGroup` write.
- Calling `SetVisible(false)` during an open transition cancels only that transition's local token. A driver that honors its `ct` stops its animation handle, while the session still commits `Open` and runs `OnOpened` and `OnFinishedOpen`. The hidden view is applied again after `OnOpened`, and a later `SetVisible(true)` shows the view without replaying the interrupted open tween. Session close, shutdown, and external destruction take precedence over local visibility.

Override `OnVisibilityChanged` to combine local visibility with window-specific input rules:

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

## Closing, child policy, and shutdown

- `CloseAsync(string windowId, ChildClosePolicy childPolicy = ChildClosePolicy.Reparent, CancellationToken cancellationToken = default)` is idempotent while a close is in progress and returns `false` for null, empty, or unknown IDs.
- `ChildClosePolicy` applies to open descendants registered in navigation: `Reparent` reattaches them to the removed window's active opener, `Cascade` closes the subtree, and `Detach` leaves them open as root nodes. Without a navigation service, children are not traversed by policy.
- When a close affects multiple sessions (for example `Cascade`), all affected nodes leave the navigation graph once at call start. Closes start in reverse depth-first order (descendants before ancestors) without awaiting one window's transition before starting the next. `OnStartClose` callbacks for synchronous bindings follow that start order; completion (`OnClosed`, `OnFinishedClose`, cleanup) follows each window's own transition and async binding durations.
- `CloseAsync` completes after every affected session finishes cleanup. A single close failure is rethrown as-is and multiple failures are thrown as an `AggregateException` ordered by close start order. Canceling the caller token stops only that caller's wait; started session cleanup continues to completion.
- `IsSceneBound` records the active scene handle when the open request is accepted and closes the window when the active scene changes after the window reaches `Open`. `UIOpenOptions.SceneBoundOverride` overrides the configuration flag per request.
During `Immediate` shutdown the service disposes sessions and cancels outstanding requests. `Animated` skips pending opens and closes committed sessions in reverse order. `MaxAnimatedShutdownSeconds` gives all close animations and callbacks a shared deadline (default 30 seconds, positive only). On expiry the service disposes the remaining windows and reports a `TimeoutException` inside `AggregateException`.
- `Dispose()` is the synchronous main-thread fallback. Prefer awaiting `ShutdownAsync` with a token that stays valid during teardown.

`MaxProviderDrainSeconds` defaults to 5. After disposal, all pending window and preload acquisitions share this time budget. Zero waits indefinitely. The service releases late leases on the main thread.

## Navigation and transitions

Assign an `IUINavigationService` (typically `UINavigationService`) to `UIServiceOptions.NavigationService` before constructing `UIService`. The graph tracks active sessions only: an opener must already be active and cannot equal the child `WindowId`, and node context references are released when their node leaves the graph.

`NavigateAsync(leavingWindowId, enteringWindowId, coordinator, direction, enteringOptions, cancellationToken)` runs one coordinated transition:

1. The leaving window must already be active, the entering ID must differ from the leaving ID, and no other `NavigateAsync` may be running on the service (overlapping calls throw `InvalidOperationException`).
2. If the entering window is not active, `UIService` opens it with `openerId = leavingWindowId` and its open transition suppressed. `context`, `sceneBoundOverride`, `assetLoadContext`, and `transitionDriver` from `enteringOptions` are passed into that open call.
3. The supplied `IUITransitionCoordinator` runs between the leaving and entering window instances.
4. Closing the leaving window (`ChildClosePolicy.Reparent`) is the commit point. Caller cancellation before this point closes a newly opened entering window (`Detach`) and attempts to roll back; cancellation after this point cannot roll back the entering window.

Built-in coordinators are `CrossFadeTransitionCoordinator` and `SlideTransitionCoordinator`. Both run on `Time.unscaledDeltaTime` and restore the `CanvasGroup` values and positions captured at transition start in their `finally` path when canceled. `SlideTransitionCoordinator` uses its cross-fade transition for `NavigationDirection.Replace`.

Single-window transitions use `IUIWindowTransitionDriver` from `UIServiceOptions.DefaultTransitionDriver` or `UIOpenOptions.TransitionDriver`. Pass `suppressWindowTransition: true` only when external code animates the full open or close. The DOTween, LitMotion, and PrimeTween drivers animate `CanvasGroup` (and optional transform properties) on unscaled time, so they also complete while `Time.timeScale == 0`.

Custom `IUIWindowTransitionDriver` implementations must observe `ct`: on cancellation, stop and dispose tween or animation handles and finish the returned `UniTask` without leaving callbacks that touch the window. Drivers are not responsible for restoring `interactable` or `blocksRaycasts` on cancellation, and built-in single-window drivers skip terminal visual state when `ct` is canceled. `UIService` handles session-level cancellation and failure rollback by converging managed sessions to `Closed` through `ForceClosed` and session cleanup.

`IUINavigationService.CurrentWindow` is the last surviving node in registration order: `Register` sets it to the registered ID, `Unregister` resets it to the last remaining registration entry (or `null`), and `Clear` sets it to `null`. It is a bookkeeping tail, not a screen-order or input-focus cursor. Visual stacking comes from `UILayer` and `Priority`, UGUI focus comes from `EventSystem.currentSelectedGameObject`, and a locally hidden window (`SetVisible(false)`) stays registered. `ChildClosePolicy.Reparent` and `Detach` remove only their target registration entry while `Cascade` removes the target subtree, so after a close `CurrentWindow` is the tail of whatever registrations remain rather than necessarily the removed node's opener.

For Back-button behavior, resolve the target from the relationship graph (`ResolveBackTarget(windowId)`, `GetOpener(windowId)`, or `CopyChildren`) and apply your own priority, visibility, and modal rules before calling `CloseAsync`. To inspect active sessions without allocating a new list per call, use `CopyHistory`, `CopyActiveWindows`, `CopyLayerRuntimeStats`, and related `Copy*` methods with caller-owned lists.
