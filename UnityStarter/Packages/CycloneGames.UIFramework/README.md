# CycloneGames.UIFramework

English | [简体中文](README.SCH.md)

Use `UIService` to open, close and coordinate UGUI windows. A scene supplies the layer hierarchy. Each window has a configuration asset and a prefab. Start with a direct prefab reference, then add a provider for asynchronous loading or a binder for presentation logic.

## Features

- Cancellable window lifecycle across five explicit states (`Created`, `Opening`, `Open`, `Closing`, `Closed`), with rollback on open failure and aggregated error reporting on close.
- Deterministic draw order from `UIRoot` child order and ascending window `Priority` with stable tie order, without relying on numeric sorting-layer slots.
- Pluggable asset loading through `IUIWindowAssetProvider` and `IUIAssetLease<T>` handles for indirect sources; direct `PrefabReference` prefabs need no provider.
- Bounded asset preloading via `PreloadWindowAsync` with independent warming leases, FIFO resident eviction, and a separate hard cap on in-flight provider acquisitions.
- Extensible binding through `IUIWindowBinder` and `IUIWindowBinding` for per-window presenters, DI injection, or custom lifecycle work, plus `UIPresenterBinder` for MVP wiring.
- Navigation and transitions with an opener-linked graph, explicit back-target resolution, single-window `IUIWindowTransitionDriver`, and two-window `IUITransitionCoordinator`.
- Local visibility control through `SetVisible` and `IsVisibilityRequested` without changing session state or releasing leases.
- Optional RenderTexture 3D stages in `CycloneGames.UIFramework.Stage3D` with per-`stageId` budgets and a UGUI pointer bridge.

## Installation and dependencies

Install `com.cyclone-games.ui-framework` with UniTask, CycloneGames.IO, CycloneGames.Logging and UGUI.

For an embedded installation, keep the package directory in the project under `Packages/`. For an external installation, configure the package source in the host manifest. Check package.json for dependency versions.

### Core assemblies

- `CycloneGames.UIFramework.Runtime` (`autoReferenced: true`): window lifecycle, `UIService`, `UIRoot`, `UILayer`, asset abstractions, bindings, MVP presenters, navigation, and transition coordinators.
- `CycloneGames.UIFramework.Editor` (`includePlatforms: ["Editor"]`, `autoReferenced: true`): Window Creator, custom inspectors, prefab templates, and read-only diagnostic tools.
- `CycloneGames.UIFramework.Stage3D` (`autoReferenced: false`): `UIEmbedded3DPanel`, `UI3DStageConfig`, `UI3DStageHost`, `UI3DStagePool`, and `UIEmbedded3DInputBridge`. It uses UniTask for main-thread checks, UGUI for display and input, and `CycloneGames.Logging.Core` for diagnostics. It is independent of `CycloneGames.UIFramework.Runtime`.

A window class that uses both `UIWindow` and `UIEmbedded3DPanel` must list both `CycloneGames.UIFramework.Runtime` and `CycloneGames.UIFramework.Stage3D` in its asmdef `references`. Because `Stage3D` has `autoReferenced: false`, predefined `Assembly-CSharp` does not reference it implicitly.

Logs are written through `CycloneGames.Logging.Core` under three categories: `CycloneGames.UIFramework` (runtime), `CycloneGames.UIFramework.Editor` (Editor tools), and `CycloneGames.UIFramework.Stage3D` (stage assembly). Without an installed log writer, `NullLogWriter` discards records.

## Quick start

1. Add `UIRoot` and `CanvasScaler` to an Overlay Canvas. Assign its `Root Canvas`. Use `Create UILayer` on the `UIRoot` component, assign a `UILayerConfiguration` with a unique `LayerID`, and verify the layer list follows the hierarchy. For interactive windows, add an `EventSystem` with the input module used by the project.
2. Create a `Window Configuration` asset from `Assets > Create > CycloneGames > UIFramework > Window Configuration`. Set `WindowId` (for example `MainMenu`), leave `Source = PrefabReference`, set `Layer` to the `UILayerConfiguration` bound to one of your `UILayer` components, and set `WindowPrefab` to a prefab whose root has a `UIWindow` subclass.
3. Create a bootstrap component on a scene GameObject. Assign `uiRoot` and `firstWindow` in the Inspector:

```csharp
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.Logging;
using CycloneGames.UIFramework.Runtime;
using UnityEngine;

public sealed class GameUiBootstrap : MonoBehaviour
{
    private static readonly LogChannel Log = LogChannel.Create("Game.UI");

    [SerializeField] private UIRoot uiRoot;
    [SerializeField] private UIWindowConfiguration firstWindow;

    private void Start()
    {
        RunAsync(this.GetCancellationTokenOnDestroy()).Forget();
    }

    private async UniTask RunAsync(CancellationToken lifetimeToken)
    {
        var ui = new UIService(uiRoot, options: new UIServiceOptions
        {
            InitialWindowCapacity = 8,
            MaxActiveWindows = 32,
            MaxInstantiatesPerFrame = 2,
        });

        try
        {
            await ui.OpenAsync(firstWindow, cancellationToken: lifetimeToken);
            await UniTask.WaitUntilCanceled(lifetimeToken);
        }
        catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            Log.Error(exception, "UI session failed.");
        }
        finally
        {
            try
            {
                await ui.ShutdownAsync(UIShutdownMode.Immediate, CancellationToken.None);
            }
            catch (Exception exception)
            {
                Log.Error(exception, "UI shutdown failed.");
            }
            finally
            {
                if (!ui.IsDisposed)
                {
                    ui.Dispose();
                }
            }
        }
    }
}
```

4. Enter Play Mode. Because `WindowPrefab` is a direct reference, `UIService` opens the window without an `IUIWindowAssetProvider`. When the bootstrap GameObject is destroyed, `lifetimeToken` cancels the wait and the `finally` block shuts down and disposes the service.

`UIManager` is an optional `MonoBehaviour` host that constructs `UIService` from serialized capacity fields and a `UIRoot`. Projects with an existing composition root can construct `UIService` directly.

## Core concepts: lifecycle, visibility, and ownership

### Ownership

- The scene and project authoring layer own `UIRoot`, `UILayer`, `UIWindowConfiguration`, and `UILayerConfiguration` assets.
- The composition root creates and owns `UIService`, its `IUIWindowAssetProvider`, and its `IUIWindowBinder` instances. Register binders before opening windows; `UIService` rejects binder set changes while sessions are active. `IUIWindowBinder` instances themselves remain owned by the caller.
- Each window session owns its instantiated window GameObject, its acquired `IUIAssetLease<T>` handles, and its created `IUIWindowBinding` instances. Cleanup disposes bindings in reverse creation order, then destroys the window and disposes each lease once.
- `UIPresenterBinder` releases presenters through their registered release callback when `PresenterBinding.Dispose()` runs. Custom presenters inheriting `UIPresenter<TView>` clear `View` inside `base.Dispose()`.

### Window states and callbacks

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

During `Immediate` shutdown the service disposes sessions and cancels outstanding requests. `Animated` skips pending opens and closes committed sessions in reverse order. `MaxAnimatedShutdownSeconds` gives all close animations and callbacks a shared deadline (default 30 seconds, positive only). On expiry the service disposes the remaining windows and reports a `TimeoutException` inside `AggregateException`.

## Guides

- [Window states, visibility and navigation](Documentation~/WindowLifecycle.md)
- [Layers, asset providers and preloading](Documentation~/AssetLoading.md)
- [Binders, presenters and dependency injection](Documentation~/Presentation.md)
- [3D previews, budgets and pointer input](Documentation~/Stage3D.md)
- [Pointer input and gestures](Documentation~/StageInput.md)
- [Optional integrations](Documentation~/Integrations.md)
- [Window Creator, local files and troubleshooting](Documentation~/EditorTools.md)
- [TextMeshPro and custom text backends](Documentation~/TextMeshPro.md)

## Performance, threading, and platform notes

`UIServiceOptions` capacity controls:

- `InitialWindowCapacity` (default `16`): preallocated session collection capacity. Larger values avoid early dictionary/list growth allocations at the cost of retained memory.
- `MaxActiveWindows` (default `64`): hard cap across reserved, opening, open, and closing sessions. Exceeding it fails the request before session creation.
- `MaxInstantiatesPerFrame` (default `2`): maximum window instantiations per frame; excess instantiations wait for later frames.
- `MaxProviderDrainSeconds` defaults to 5. After disposal, all pending window and preload acquisitions share this time budget. Zero waits indefinitely. The service releases late leases on the main thread.
- `MaxPreloadedWindows` (default `8`, range `0..64`): resident and in-flight preload bounds (`0` disables preloading).

Open and close allocate session objects, cancellation/completion sources, lease wrappers, a window instance, and binding arrays; they are lifecycle transactions rather than per-frame loops. `UIService` runs no per-frame polling loop, keeps no closed-window object pool, and provides `Copy*` APIs that fill caller-owned lists for repeated queries. Add closed-window pooling in your own layer only after profiling demonstrates instantiation churn and you define capacity, reset, scene, and teardown semantics.

Use the service and Stage3D components on the Unity main thread. Pool operations, panel commands and input callbacks check thread ownership. Do not read Unity objects from a worker thread. Providers may perform I/O elsewhere and must honor cancellation. Deadlines require a running PlayerLoop and cannot interrupt blocking synchronous code.

Core runtime and `Stage3D` use explicit registration rather than reflection discovery, runtime code generation, or JIT-only delegate generation; `StagePointerEvent` is passed by `in` reference without boxing. Validate third-party DI binder and asset-provider registrations against managed stripping on target IL2CPP Player builds (with host linker configuration as needed). Measure MSAA (`antiAliasing > 1`), HDR (`useHdrFormat`), and stage camera draw cost on target hardware Player builds with the Profiler; Editor frame rates are not a performance budget.

## Samples

The companion package `com.cyclone-games.ui-framework.sample` contains runnable scenes for both workflows:

- `ClassicWindowSample.unity` opens a direct prefab. The scene guide shows how to add a presenter or load by ID.
- `StagePreviewSample.unity`: `UI3DStageConfig`, `UIEmbedded3DPanel`, `UIEmbedded3DInputBridge`, and a sample orbit handler with `DirtyFrame` redraws.

Sample assemblies set `autoReferenced: false` and `defineConstraints: ["UNITY_EDITOR"]` and are guarded by `SamplePlayerBuildGuard` so sample code and scenes stay out of Player builds. See the [Sample package README](../CycloneGames.UIFramework.Sample/README.md) and the [Sample scenes guide](../CycloneGames.UIFramework.Sample/Samples/README.md).

## Validation

Package tests live in EditMode and PlayMode test assemblies. When the package is consumed as a Git, registry, or local `file:` UPM dependency, add `"com.cyclone-games.ui-framework"` (and `"com.cyclone-games.ui-framework.sample"` for Sample tests) to `"testables"` in the host project's `Packages/manifest.json` so Unity compiles them. Embedded packages placed directly under the project's `Packages/` folder already compile their test asmdefs.

Run tests in the open Unity Editor Test Runner. Do not start a second command-line Editor on the same project directory while an Editor has it open. When no Editor is running on the project, run batch tests without `-quit` so the Test Runner can complete normally:

```text
<UnityEditor> -batchmode -projectPath <project-root> -runTests -testPlatform EditMode -assemblyNames CycloneGames.UIFramework.Tests.Editor -testResults <results-xml> -logFile <log-file>
```

Use `-testPlatform PlayMode -assemblyNames CycloneGames.UIFramework.Tests.PlayMode` for PlayMode tests. Sample and optional integration suites have their own assemblies:

- Sample: `CycloneGames.UIFramework.Sample.Tests.Editor` (EditMode)
- AssetManagement: `CycloneGames.UIFramework.Tests.Editor.Integrations.AssetManagement` (EditMode)
- LitMotion: `CycloneGames.UIFramework.Tests.Editor.Integrations.LitMotion` (EditMode) and `CycloneGames.UIFramework.Tests.PlayMode.Integrations.LitMotion` (PlayMode)
- DOTween: `CycloneGames.UIFramework.Tests.PlayMode.Integrations.DOTween` (PlayMode, requires the DOTween package)
- PrimeTween: `CycloneGames.UIFramework.Tests.PlayMode.Integrations.PrimeTween` (PlayMode, requires the PrimeTween package)

For manual checks, run both Sample scenes in the Editor, inspect a `UI3DStageConfig` asset with its custom Inspector, and run `Tools > CycloneGames > UI Framework > Validate Prefab Template References`. Confirm managed stripping, IL2CPP behavior, GPU memory, and MSAA/HDR behavior in target-platform Player builds before release.
