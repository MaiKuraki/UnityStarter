# Window binding and MVP

English | [简体中文](Presentation.SCH.md) | [UIFramework](../README.md)

## Binding pipeline and extension points

Choose the narrowest extension point for the behavior:

- `UIWindow` protected hooks (`OnOpening`, `OnOpened`, `OnClosing`, `OnClosed`) for logic local to one view class.
- `IUIWindowBinding` (`IDisposable` plus `void OnWindowStateChanged(WindowStateCallbackType state)`) for window-scoped resources released on close or rollback. `WindowStateCallbackType` has four values: `OnStartOpen`, `OnFinishedOpen`, `OnStartClose`, `OnFinishedClose`.
- `IAsyncUIWindowBinding` (`UniTask OnWindowStateChangedAsync(WindowStateCallbackType state, CancellationToken cancellationToken)`) for bindings that need awaited work at state callbacks. When a binding implements `IAsyncUIWindowBinding`, `UIService` awaits `OnWindowStateChangedAsync` instead of calling `OnWindowStateChanged`; implement state handling in the async method.
- `IUIWindowBinder.Bind(UIWindowBindingContext context)` to create bindings per window. Binders run in array order, and a binder may return `null` to attach no binding for a particular window (for example when a mapping is absent).
- `IUIWindowTransitionDriver` for single-window open/close animation; `IUITransitionCoordinator` for two-window navigation transitions.

`UIWindowBindingContext` exposes `Window`, `UIService`, `OpenerId` (empty string when none), `OpenContext`, `TryGetOpenContext<T>(out T context)`, and the session `LifetimeToken`. `LifetimeToken` remains valid through close callbacks and is canceled in cleanup right before bindings are disposed. If a binder throws during `Bind`, already-created bindings are disposed in reverse order and the open rolls back.

## MVP presenters

`UIPresenter<TView>` is a base presenter class (`where TView : class`) whose `OnViewBound()` hook runs during `SetView`. `UIPresenterBinder` maps `WindowId` strings to presenter factories and wraps each presenter in a `PresenterBinding` that forwards window state callbacks to `IUIPresenter.OnViewOpening`/`OnViewOpened`/`OnViewClosing`/`OnViewClosed`.

Define the view contract in `ILoginView.cs`:

```csharp
// ILoginView.cs
using CycloneGames.UIFramework.Runtime;

public interface ILoginView
{
    void SetListener(ILoginViewListener listener);
    void ShowValidationError(string message);
}
```

Define the listener interface in `ILoginViewListener.cs`:

```csharp
// ILoginViewListener.cs
using CycloneGames.UIFramework.Runtime;

public interface ILoginViewListener : IUIViewListener
{
    void OnSubmit();
}
```

Implement the view in `LoginWindow.cs`:

```csharp
// LoginWindow.cs
using CycloneGames.UIFramework.Runtime;

public sealed class LoginWindow : UIWindow, ILoginView
{
    private ILoginViewListener _listener;

    public string ValidationMessage { get; private set; }

    public void SetListener(ILoginViewListener listener)
    {
        _listener = listener;
    }

    public void ShowValidationError(string message)
    {
        ValidationMessage = message ?? string.Empty;
    }

    public void UICmd_Submit()
    {
        _listener?.OnSubmit();
    }

    protected override void OnDestroy()
    {
        _listener = null;
        base.OnDestroy();
    }
}
```

Implement the presenter in `LoginPresenter.cs`:

```csharp
// LoginPresenter.cs
using CycloneGames.UIFramework.Runtime;

public sealed class LoginPresenter : UIPresenter<ILoginView>, ILoginViewListener
{
    protected override void OnViewBound()
    {
        View.SetListener(this);
    }

    public void OnSubmit()
    {
        View?.ShowValidationError("Check your input.");
    }

    public override void Dispose()
    {
        View?.SetListener(null);
        base.Dispose();
    }
}
```

Create the binder at the composition root and pass it to `UIService` (here `uiRoot`, `provider`, and `options` are caller-supplied):

```csharp
using CycloneGames.UIFramework.Runtime;

public static class LoginUiComposition
{
    public static UIService CreateService(
        UIRoot uiRoot,
        IUIWindowAssetProvider provider,
        UIServiceOptions options)
    {
        var presenterBinder = new UIPresenterBinder(initialCapacity: 8);
        presenterBinder.Register<LoginPresenter>("Login");
        IUIWindowBinder[] binders = { presenterBinder };
        return new UIService(uiRoot, assetProvider: provider, options: options, binders: binders);
    }
}
```

If a presenter needs request data before `OnViewOpening`, use `presenterBinder.RegisterContextual<TPresenter>(windowId, factory)` and read `context.TryGetOpenContext<T>(out var request)` inside the factory. `OpenContext` is a caller-owned in-memory object, so validate its type at the presenter boundary. Wire a prefab Button `OnClick` event to `LoginWindow.UICmd_Submit` to forward view commands.

## Dependency injection

Any container can be integrated by implementing `IUIWindowBinder` and `IUIWindowBinding`. When the VContainer integration is enabled, `VContainerWindowBinder` bridges `IObjectResolver`:

- `new VContainerWindowBinder(IObjectResolver resolver)` calls `resolver.Inject(context.Window)` on every window opened through that `UIService` and returns a no-op binding. Pass the `IObjectResolver` of the scope whose registrations should satisfy injection; the binder itself does not create a per-window `LifetimeScope`.
- If you need a child scope per window, create and dispose that scope inside your own `IUIWindowBinder`/`IUIWindowBinding` implementation so scope disposal follows binding cleanup.
- Window GameObject lifetime and destruction are owned by `UIService` regardless of how injection is performed.

```csharp
using CycloneGames.UIFramework.Runtime;
using CycloneGames.UIFramework.Runtime.Integrations;
using VContainer;

public static class VContainerUiComposition
{
    public static UIService CreateService(
        UIRoot uiRoot,
        IUIWindowAssetProvider provider,
        IObjectResolver scopeResolver)
    {
        IUIWindowBinder[] binders = { new VContainerWindowBinder(scopeResolver) };
        return new UIService(uiRoot, assetProvider: provider, binders: binders);
    }
}
```
