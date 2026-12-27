# 窗口绑定与 MVP

[English](Presentation.md) | 简体中文 | [UIFramework](../README.SCH.md)

## 绑定管线与扩展点

按职责选择最小的扩展点：

- 只影响单个视图类的逻辑，重写 `UIWindow` 的保护钩子（`OnOpening`、`OnOpened`、`OnClosing`、`OnClosed`）。
- 需要在关闭或回滚时释放的窗口级资源，实现 `IUIWindowBinding`（继承 `IDisposable`，定义 `void OnWindowStateChanged(WindowStateCallbackType state)`）。`WindowStateCallbackType` 有四个值：`OnStartOpen`、`OnFinishedOpen`、`OnStartClose`、`OnFinishedClose`。
- 需要在状态回调处执行可等待异步逻辑的 Binding，实现 `IAsyncUIWindowBinding`（`UniTask OnWindowStateChangedAsync(WindowStateCallbackType state, CancellationToken cancellationToken)`）。只要一个 Binding 实现了 `IAsyncUIWindowBinding`，`UIService` 就改为 `await OnWindowStateChangedAsync` 而不再调用同步的 `OnWindowStateChanged`，因此状态处理逻辑要写在异步方法里。
- 需要按窗口创建 Binding 时实现 `IUIWindowBinder.Bind(UIWindowBindingContext context)`。Binder 按数组顺序执行，某个 Binder 可以返回 `null` 表示不为该窗口挂载 Binding（例如未命中映射时）。
- 单窗口开关动画实现 `IUIWindowTransitionDriver`；双窗口导航过渡实现 `IUITransitionCoordinator`。

`UIWindowBindingContext` 提供 `Window`、`UIService`、`OpenerId`（无父窗口时为空字符串）、`OpenContext`、`TryGetOpenContext<T>(out T context)` 和会话 `LifetimeToken`。`LifetimeToken` 在关闭回调期间保持有效，在清理阶段释放 Binding 之前才被取消。任一 Binder 在 `Bind` 中抛异常时，已创建的 Binding 会按逆序释放并回滚本次打开。

## MVP Presenter

`UIPresenter<TView>` 是 Presenter 基类（约束 `where TView : class`），`OnViewBound()` 钩子在 `SetView` 时调用。`UIPresenterBinder` 按 `WindowId` 字符串映射 Presenter 工厂，并用 `PresenterBinding` 把窗口状态回调转发给 `IUIPresenter.OnViewOpening`、`OnViewOpened`、`OnViewClosing`、`OnViewClosed`。

在 `ILoginView.cs` 中定义视图契约：

```csharp
// ILoginView.cs
using CycloneGames.UIFramework.Runtime;

public interface ILoginView
{
    void SetListener(ILoginViewListener listener);
    void ShowValidationError(string message);
}
```

在 `ILoginViewListener.cs` 中定义视图监听器接口：

```csharp
// ILoginViewListener.cs
using CycloneGames.UIFramework.Runtime;

public interface ILoginViewListener : IUIViewListener
{
    void OnSubmit();
}
```

在 `LoginWindow.cs` 中实现视图：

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

在 `LoginPresenter.cs` 中实现 Presenter：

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

在组合根创建 Binder 并传给 `UIService`（下面 `uiRoot`、`provider`、`options` 由调用方提供）：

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

Presenter 若需要在 `OnViewOpening` 之前拿到调用方数据，用 `presenterBinder.RegisterContextual<TPresenter>(windowId, factory)` 注册，在工厂委托里通过 `context.TryGetOpenContext<T>(out var request)` 取出请求对象。`OpenContext` 是调用方持有的内存对象，请在 Presenter 边界校验类型。把 Prefab 按钮的 `OnClick` 绑到 `LoginWindow.UICmd_Submit` 即可把视图命令交给 Presenter。

## 依赖注入

实现 `IUIWindowBinder` 与 `IUIWindowBinding` 即可接入任意容器。启用 VContainer 集成时，`VContainerWindowBinder` 负责桥接 `IObjectResolver`：

- `new VContainerWindowBinder(IObjectResolver resolver)` 会对经该 `UIService` 打开的每个窗口调用 `resolver.Inject(context.Window)`，并返回一个无状态的空 Binding。请把希望参与注入解析的作用域（Scope）对应的 `IObjectResolver` 传给它；该 Binder 本身不会为每个窗口创建 `LifetimeScope`。
- 如果确实需要每个窗口一个子 Scope，请在自己的 `IUIWindowBinder`/`IUIWindowBinding` 实现里创建并释放该 Scope，让 Scope 生命周期跟随 Binding 释放。
- 无论使用哪种注入方式，窗口 GameObject 的生命周期与销毁都归 `UIService` 管理。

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
