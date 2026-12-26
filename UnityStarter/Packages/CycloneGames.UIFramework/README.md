# CycloneGames.UIFramework

English | [简体中文](README.SCH.md)

CycloneGames.UIFramework manages UGUI window lifecycle for Unity projects. One main-thread-confined `UIService` owns every window session: it validates configuration, loads prefabs through an injected asset provider, runs cancellable open and close transitions, applies optional binders such as MVP presenters and DI scopes, tracks navigation history, and releases all session-owned resources on close, rollback, or shutdown.

The framework targets projects that need explicit composition and predictable lifetimes. It does not discover windows by reflection, keep global singletons, or depend on a particular asset backend, DI container, or animation library.

## Features

- **Single window authority**: `UIService` creates, opens, transitions, closes, and disposes every managed window on the Unity main thread. Sessions use `UniTask` and support cancellation at every await point.
- **Provider-based loading**: open windows by direct `UIWindowConfiguration` or by stable window ID through any `IUIWindowAssetProvider`. Leases are owned by the session and disposed exactly once.
- **Transactional extension points**: `IUIWindowBinder` and `IAsyncUIWindowBinding` attach presenters, DI scopes, analytics, or other integrations per window. Failure rolls back the complete open transaction.
- **Causal navigation**: `UINavigationService` keeps an active-window graph with opener links, child close policies, and coordinated two-window transitions.
- **Pluggable presentation**: per-screen `UIPresentationProfile` assets select a registered presentation backend for embedded 3D stages, full-screen composition, camera-stack routing, or project-specific renderers. The default path stays on Screen Space - Overlay.
- **Optional integrations**: AssetManagement, VContainer, DOTween, LitMotion, PrimeTween, and URP 14+ integrations compile only when their packages are installed.

## Requirements and installation

The package ID is `com.cyclone-games.ui-framework` and the minimum Unity version is `2022.3`.

Package dependencies declared in `package.json`:

- `com.cysharp.unitask` `2.5.11`
- `com.cyclone-games.io` `1.0.0`
- `com.cyclone-games.logging` `1.0.0`
- `com.unity.ugui` `1.0.0`

Add the package to `Packages/manifest.json` as a registry, Git, local, or embedded package, then reference its assemblies from the asmdefs that use them.

### Assemblies

| Assembly | Role | Activation |
| --- | --- | --- |
| `CycloneGames.UIFramework.Runtime` | Core window runtime, navigation, MVP, and presentation core | Always referenced |
| `CycloneGames.UIFramework.Editor` | Authoring tools, inspectors, templates, and diagnostics | Editor only |
| `CycloneGames.UIFramework.Presentation.Contracts` | AOT-safe presentation contracts, keys, values, and failures | Referenced explicitly |
| `CycloneGames.UIFramework.Presentation` | Presentation factory, registry, RenderTexture stage backend, and embedded 3D components | Referenced explicitly |
| `CycloneGames.UIFramework.Presentation.UniversalRenderPipeline` | Optional URP composition host and camera-stack routing backend | `autoReferenced: false`; gated by `CYCLONEGAMES_URP_14_OR_NEWER` from URP `14.0.0` |
| `CycloneGames.UIFramework.Runtime.Integrations.AssetManagement` | Adapter from `CycloneGames.AssetManagement` handles to window leases | `autoReferenced: false`; gated by `CYCLONEGAMES_HAS_ASSETMANAGEMENT` for `com.cyclone-games.asset-management` `[1.0.0,2.0.0)` |
| `CycloneGames.UIFramework.Runtime.Integrations.VContainer` | Injects dependencies into each window through a VContainer scope | Enabled when `jp.hadashikick.vcontainer` is installed |
| `CycloneGames.UIFramework.Runtime.Integrations.DOTween` | DOTween transition driver | Enabled when `com.demigiant.dotween` is installed |
| `CycloneGames.UIFramework.Runtime.Integrations.LitMotion` | LitMotion transition driver | Enabled when `com.annulusgames.lit-motion` is installed |
| `CycloneGames.UIFramework.Runtime.Integrations.PrimeTween` | PrimeTween transition driver | Enabled when `com.kyrylokuzyk.primetween` is installed |

Optional integrations use asmdef `versionDefines` and `defineConstraints`; do not define their symbols manually in Player Settings. Assemblies with `autoReferenced: false` must be referenced explicitly by the host composition asmdef, and that asmdef must repeat the same `versionDefines` rule because version-defined symbols do not cross assembly boundaries.

Localization binding is provided by the separate optional `CycloneGames.UIFramework.Localization` package. This package compiles without it.

Runtime, Editor, and sample diagnostics share the `CycloneGames.UIFramework` log category through `CycloneGames.Logging.Core`. Without a configured log writer, `NullLogWriter` discards records; the host owns writer installation and lifecycle.

TextMeshPro handling is optional. See [TextMeshPro support](Documentation~/TextMeshPro.md) for its capability symbol and the text backend registry.

## Quick start

A minimal scene needs a `UIRoot` with at least one `UILayer`, a `UIWindowConfiguration`, and a composition root that creates `UIService`.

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

Direct configuration open works without an asset provider when the window uses a direct prefab reference. Provider-backed open by window ID needs an `IUIWindowAssetProvider`. The optional `DelegatedUIWindowAssetProvider` in the sample package shows how to build one from two host delegates.

## Core concepts

### Ownership and lifetimes

| Object | Created by | Owner | Released by |
| --- | --- | --- | --- |
| `UIRoot`, layers, configuration assets | Scene or application authoring | Scene or application | Scene or application policy |
| `UIService` | Composition root or optional `UIManager` | Composition root | `ShutdownAsync` or `Dispose` |
| `IUIWindowAssetProvider` | Composition root | Composition root | Application policy |
| `IUIWindowBinder` | Composition root | Composition root | Application policy; change only while no session is active |
| `IUIWindowBinding` | Binder during open | Window session | Reverse creation order during cleanup |
| Window GameObject and asset leases | `UIService` | Window session | Close, rollback, or shutdown |
| Presenter | `UIPresenterBinder` policy | Registered release callback | Binding disposal |

`UIManager` is an optional `MonoBehaviour` host that builds a `UIService` from serialized capacities and a `UIRoot`. Projects with their own composition root can construct `UIService` directly.

### Window lifecycle

```mermaid
stateDiagram-v2
    [*] --> Created
    Created --> Opening
    Opening --> Open
    Opening --> Closing: rollback or close request
    Open --> Closing
    Closing --> Closed
    Closed --> [*]
```

`UIWindowState` is the authoritative state of a managed window. `UIWindow` validates local transitions, while `UIService` owns the workflow, cancellation, rollback, and cleanup.

The open pipeline runs in this order:

1. Reserve the window ID and validate capacity.
2. Acquire configuration and prefab leases.
3. Instantiate the window prefab and create bindings.
4. Notify `OnStartOpen`, call `UIWindow.OnOpening`, and play the open transition when configured.
5. Commit `Open`, call `UIWindow.OnOpened`, and notify `OnFinishedOpen`.

Failure at any step rolls back the complete session: bindings are disposed in reverse order, the window object and leases are released, and the failure is reported. Close follows the symmetric order. If a close hook or transition throws, the service forces the state to `Closed`, publishes `OnFinishedClose`, continues cleanup, and reports the aggregated failure.

`IsSceneBound` captures the active scene handle when the request is accepted. A committed window closes when the active scene changes to a different handle.

### Opening, closing, and shutdown

- `OpenAsync(string windowId, ...)` requires an `IUIWindowAssetProvider`. Concurrent opens for the same ID join the same completion only when the configuration reference and every `UIOpenOptions` value match.
- `OpenAsync(UIWindowConfiguration configuration, ...)` opens a supplied configuration directly; configurations with non-direct prefab sources still require a provider.
- Reaching `MaxActiveWindows` fails before creating another session. `MaxInstantiatesPerFrame` spreads instantiations across frames.
- `CloseAsync` is idempotent while a close is in progress and returns `false` for an unknown or empty ID. Caller cancellation stops waiting; the authoritative close continues.
- When navigation is enabled, `ChildClosePolicy` handles descendants: `Reparent` reconnects children to the removed window's active opener, `Cascade` closes the whole subtree, and `Detach` keeps children active as roots.
- `ShutdownAsync(Immediate)` cancels open operations, destroys managed windows, disposes bindings and leases, clears navigation, and drains in-flight provider acquisitions. `ShutdownAsync(Animated)` closes sessions in reverse order through their transition drivers before disposal.
- `Dispose()` is the synchronous emergency path for the owning main thread. A composition root should await `ShutdownAsync` with a token that remains valid during teardown.

### Layers and draw order

`UIRoot` validates that the root `Canvas` exists, every `UILayer` entry is assigned, each layer references a unique `UILayerConfiguration` with a non-empty `LayerID`, and all layer IDs are unique. A `UIWindowConfiguration.Layer` references the same asset as its target layer.

Draw order comes only from the prefab hierarchy, `UIRoot.layerList`, and window `Priority`:

- Layer order is the child order of `UIRoot`. Keep `UIRoot.layerList` in the same order as the hierarchy.
- Layer canvases keep `overrideSorting = false`, `sortingOrder = 0`, and `additionalShaderChannels = None`.
- Each layer has one enabled `GraphicRaycaster` and one `UILayer` component.
- `Priority` orders sibling windows inside one layer; equal priorities keep insertion order.

The default templates use semantic layer IDs such as `General`, `Dialogue`, `Menu`, `Notification`, `FullScreenMovieOverlay`, and `System`. Add project layers through the `Create UILayer` context menu or by inserting a child canvas at the intended position and updating `layerList`.

### Window configuration fields

| Field | Purpose |
| --- | --- |
| `WindowId` | Stable, non-empty identifier; unique among active sessions |
| `Source` | `PrefabReference`, `PathLocation`, or `AssetReference` |
| `WindowPrefab` | Prefab used by the direct reference source |
| `PrefabLocation` | Provider location for `PathLocation` |
| `PrefabAssetReference` | Provider-neutral runtime location plus Editor tracking metadata |
| `Layer` | Target layer configuration |
| `Priority` | Sibling order inside the layer |
| `IsSceneBound` | Close when the owning active scene changes |
| `CanvasIsolationPolicy` | Inherit the layer canvas or create an isolated child canvas |
| `CullWhenHidden` | Deactivate the GameObject while hidden to stop rendering and events |

The prefab root must contain a component derived from `UIWindow`. `UIAssetReference.Location` is the runtime contract; `EditorGuid` is authoring metadata and must not be used as a player address.

`CullWhenHidden` trades show/hide cost against retained rendering cost. The default `false` keeps the window active and only disables the `CanvasGroup`, so showing it again avoids layout rebuilds. Setting it to `true` also deactivates the GameObject, which stops batching and event processing for long-hidden heavy windows, at the cost of a rebuild when shown again.

### Asset loading and leases

`IUIWindowAssetProvider` returns configuration and prefab leases. Each `IAssetLease<T>` is released exactly once by the session after binding cleanup and window destruction. Providers may share cached assets underneath; callers only release their own lease.

`UIAssetLoadContext` carries optional `Bucket`, `Tag`, and `Owner` metadata. For each non-null field, the effective value resolves in this order:

1. `UIOpenOptions.AssetLoadContext` for the current open.
2. `UIAssetContextProvider` on the `UIRoot`.
3. `UIServiceOptions.DefaultAssetLoadContext`.

An empty string is an explicit value; use `null` to inherit the next fallback.

The optional `AssetManagementUIWindowAssetProvider` accepts an application-owned `IAssetPackage` and `IAssetPathBuilder`. Projects with another asset system implement `IUIWindowAssetProvider` directly or build on `DelegatedUIWindowAssetProvider`.

### Extension points

Choose the smallest extension point that owns the work:

- Override protected `UIWindow` hooks for local view behavior.
- Implement `IUIWindowBinding` for window-scoped resources that need disposal.
- Implement `IAsyncUIWindowBinding` for ordered, cancellable work at pre-commit and post-commit lifecycle boundaries.
- Implement `IUIWindowTransitionDriver` for one-window animation and `IUITransitionCoordinator` for two-window navigation.

`UIWindowBindingContext` exposes `OpenerId`, `OpenContext`, and the session `LifetimeToken`. The token stays valid through close callbacks and is canceled immediately before binding disposal. Each successful binding runs `SetUIService`, `SetView`, `OnViewBound`, `OnViewOpening`, `OnViewOpened`, `OnViewClosing`, `OnViewClosed`, and then its release callback. A failed open runs release callbacks during rollback.

### MVP presenters

`UIPresenterBinder` keeps explicit presenter registrations on one instance. Register before opening windows.

```csharp
public interface ILoginView
{
    void SetListener(ILoginViewListener listener);
    void ShowValidationError(string message);
}

public interface ILoginViewListener : IUIViewListener
{
    void OnSubmit();
}

public sealed class LoginWindow : UIWindow, ILoginView
{
    private ILoginViewListener _listener;

    public void SetListener(ILoginViewListener listener) => _listener = listener;
    public void ShowValidationError(string message) { }
    public void UICmd_Submit() => _listener?.OnSubmit();
}

public sealed class LoginPresenter :
    UIPresenter<ILoginView>,
    ILoginViewListener
{
    protected override void OnViewBound() => View.SetListener(this);

    public void OnSubmit()
    {
        // Validate input and call application services.
    }

    public override void Dispose()
    {
        View?.SetListener(null);
        base.Dispose();
    }
}
```

```csharp
var presenterBinder = new UIPresenterBinder(initialCapacity: 8);
presenterBinder.Register<LoginPresenter>("Login");

IUIWindowBinder[] binders = { presenterBinder };
var ui = new UIService(uiRoot, assetProvider: provider, options: options, binders: binders);
```

Use `RegisterContextual` when the presenter needs caller data during `OnViewOpening`:

```csharp
presenterBinder.RegisterContextual<LoginPresenter>(
    "Login",
    context =>
    {
        if (!context.TryGetOpenContext<LoginOpenRequest>(out var request))
        {
            throw new InvalidOperationException("LoginOpenRequest is required.");
        }

        return loginPresenterFactory.Create(request, context.LifetimeToken);
    });
```

`OpenContext` is caller-owned in-memory data. Validate its type and contents at the feature boundary.

### Dependency injection

A project-specific `IUIWindowBinder` can inject windows through any container. The optional VContainer adapter uses one explicit scope per window:

```csharp
using CycloneGames.UIFramework.Runtime;
using CycloneGames.UIFramework.Runtime.Integrations;
using VContainer;

IUIWindowBinder[] binders =
{
    new VContainerWindowBinder(resolver),
};

var ui = new UIService(uiRoot, provider, options, binders);
```

Binders run in the order supplied. The first failing binder aborts the open transaction and disposes already-created bindings in reverse order.

### Navigation

Enable navigation by assigning a `UINavigationService` in `UIServiceOptions`. The graph stores active windows only. An opener must already be active, cannot equal the child ID, and defines the back path. Context is an in-memory object released when its node leaves the graph.

```csharp
var navigation = new UINavigationService(initialCapacity: 16);
var options = new UIServiceOptions { NavigationService = navigation };
var ui = new UIService(uiRoot, provider, options);

await ui.OpenAsync("MainMenu", cancellationToken: token);
await ui.OpenAsync(
    "Settings",
    new UIOpenOptions(openerId: "MainMenu", context: settingsContext),
    token);
```

Queries write into caller-owned buffers:

```csharp
var history = new List<UINavigationEntry>(16);
ui.NavigationService.CopyHistory(history);
```

`NavigateAsync` opens or resolves the entering window, lets one `IUITransitionCoordinator` animate both windows, then closes the leaving window. Only one coordinated navigation may run per `UIService`; overlapping calls fail fast. The entering window's individual open transition is suppressed. Built-in coordinators are `CrossFadeTransitionCoordinator` and `SlideTransitionCoordinator`, both driven by unscaled time; `SlideTransitionCoordinator` falls back to cross-fade for `NavigationDirection.Replace`.

### Transitions

`IUIWindowTransitionDriver` animates one window's open or close; `IUITransitionCoordinator` animates a pair during navigation. Set a default driver through `UIServiceOptions` or override per open. Use `suppressWindowTransition: true` only when another system animates the complete operation.

The DOTween, LitMotion, and PrimeTween integrations provide drivers for fade, scale, slide, and composite configurations. They animate through a `CanvasGroup`; when a window has none, `UIWindowTransitionUtility.GetOrAddCanvasGroup` adds one that lives with the window.

All built-in transitions share one cancellation contract. They throw `OperationCanceledException` for an already-canceled token, and both completion and cancellation restore the leaving and entering windows' `interactable` and `blocksRaycasts` flags to their pre-transition snapshot so input is not left blocked.

### Canvas and input guidance

- Configure `CanvasScaler` on the root canvas for the product's reference resolution and match policy.
- Keep most windows on `InheritLayerCanvas`. Use `IsolatedCanvas` only when profiling shows a benefit, because each isolated canvas adds a canvas and raycaster.
- Add `CanvasGroup` to windows that use visibility control or built-in transitions.
- Do not encode layer order into object names or numeric slots; layer order is the hierarchy order.

## Presentation module

Windows or screens that need an embedded 3D surface, a full-screen composite pass, or a custom render backend bind an optional `UIPresentationProfile`. The profile selects a backend key, declares required and opt-in capability keys, and references a backend configuration asset. `UIPresentationSurfaceFactory` validates the request and profile, resolves the explicitly registered backend, negotiates capabilities, validates the configuration, creates the surface, and activates it. Any failure closes without leaving a half-initialized camera, render target, pool slot, or lease.

```mermaid
flowchart LR
    Root["Composition root"] --> Registry["UIPresentationBackendRegistry"]
    Root --> Factory["UIPresentationSurfaceFactory"]
    Profile["UIPresentationProfile"] --> Factory
    Registry --> Backend["IUIPresentationBackend"]
    Factory --> Surface["IUIPresentationSurface + capability interfaces"]
    Providers["Resource / content / style providers"] --> Factory
    Surface --> Viewport["Window slot or viewport"]
```

Modules under `Runtime/Presentation/`:

- `Contracts`: open key types, parameter values, typed results and failures, minimal `IUIPresentationSurface`, optional capability interfaces, provider leases, and pointer events. This assembly has no URP, asset backend, input, or Editor dependency.
- `Core`: backend registry, surface factory, profile validation, and shared value types.
- `Backends/RenderTextureStage`: default RenderTexture stage backend, `UI3DStageHost`, and bounded `UI3DStagePool`.
- `Backends/Composition`: shared composition backend and configuration base for full-screen composition integrations.
- `Components/Embedded3D`: `UIEmbedded3DPanel` and its UGUI pointer bridge.
- `Integrations/UniversalRenderPipeline`: optional `URPCompositionHost` and camera-stack routing backend/router/config, using URP 14+ public APIs only.

A profile is opt-in per screen. Ordinary windows leave the profile empty and keep the default Overlay hierarchy and RenderTexture stage path. Shared contracts expose capability keys only; backend-specific settings stay in that backend's configuration asset.

`UIPresentationCompositionConfig.ResourceBindingId` is a provider-neutral selector passed as `UIPresentationResourceRequest.BindingId`. It is not a Unity asset reference or GUID. An empty value selects the provider's default binding. Custom resource providers define the mapping for non-empty ids and are injected by the composition root.

The sample package contains three progressive examples: an Overlay classic window, a third-party stage preview backend with its own capability keys and providers, and an optional URP composition and camera-stack routing demo. See [CycloneGames.UIFramework.Sample](../CycloneGames.UIFramework.Sample/README.md).

## Editor tools

### Templates and window authoring

Templates live under `Editor/Templates/UI/` and are Editor-only. Do not reference package templates from project assets. Copy a template into `Assets/` or let the UIWindow Creator unpack it into a project-owned prefab.

Open `Tools > CycloneGames > UI Framework > UIWindow Creator` to generate a window script, prefab, configuration, and optional MVP files. Before writing, the creator validates output folders, the selected template, layer configuration, stable window ID, source mode, and that every generated script folder resolves to a Player-capable assembly referencing `CycloneGames.UIFramework.Runtime`. Writes use temporary files and create-new moves; prefab and configuration assets are committed with `AssetDatabase.MoveAsset`. Pending bindings use a bounded journal stored in `UserSettings/` so they survive domain reloads.

The template reference guard detects direct references to package templates during asset import, through `Tools/CycloneGames/UI Framework/Validate Prefab Template References`, in the command-line validation entry point, and before Player builds.

Manual assets are available under `Assets > Create > CycloneGames > UIFramework > Window Configuration`, `Layer Configuration`, and `UI Asset Context Asset`. Right-click a `UIRoot` header and choose `Create UILayer` to add a layer canvas with `RectTransform`, `Canvas`, `GraphicRaycaster`, and `UILayer`.

### Presentation inspectors

`InspectorUiUtility` provides the shared IMGUI primitives for UIFramework and Presentation inspectors, including semantic foldout badges, nested foldouts, compact string-array editing, status rows, and notices. Presentation editors rely on these primitives and on protected extension hooks so project or sample inspectors can add fields without duplicating base sections.

### Diagnostics

`UIService.GetPerformanceStats()` returns counts for active sessions, lifecycle phases, scene-bound windows, binders, isolated canvases, layers, and the configured maximum. `CopyActiveWindows` and `CopyLayerRuntimeStats` write into caller-owned buffers.

`Tools > CycloneGames > UI Framework > Runtime Monitor` displays bounded snapshots from a selected `UIManager`. The performance auditor scans the project for review candidates such as layout authorities, raycasters, materials, textures, masks, and canvas boundaries; it never modifies assets.

## Performance and memory

### Capacity options

| Option | Default | Meaning |
| --- | ---: | --- |
| `InitialWindowCapacity` | 16 | Initial capacity of session collections |
| `MaxActiveWindows` | 64 | Hard limit across reserved, opening, open, and closing sessions |
| `MaxInstantiatesPerFrame` | 2 | Instantiation budget; excess work waits for later frames |

Size these values from measured concurrent UI demand. A larger initial capacity uses more retained memory to avoid early growth allocations; the maximum is a stability boundary, not a target occupancy.

Open and close are lifecycle operations rather than zero-allocation loops. A session may allocate its state object, cancellation and completion sources, leases, a window instance, and a binding array. Provider-backed opens allocate a short-lived completion source per acquisition so shutdown can prove no provider call remains in flight.

The service has no per-frame polling loop. Runtime work happens during explicit operations, active transitions, provider waits, and scene-change cleanup. For recurring queries, reuse and pre-size `List<T>` buffers with `CopyActiveWindows`, `CopyLayerRuntimeStats`, and the navigation `Copy*` methods.

The service keeps no closed-window pool or cache. Add pooling only when profiling identifies instantiation churn as a real cost and the product defines capacity, reset, exhaustion, stale-reference, scene, and shutdown policies.

## Threading and AOT

`UIService` captures its Unity owner thread and rejects calls from other threads. Binders, presenters, lifecycle callbacks, transitions, hierarchy changes, and lease consumption also run on that thread. Asset providers may perform backend I/O or decompression on their own thread as long as completed Unity objects return to the main thread before validation and instantiation. Do not lock around Unity object access.

The core uses explicit registration and avoids reflection discovery, runtime code generation, and JIT-only delegates, so it works with IL2CPP and AOT builds. Third-party containers or asset backends may still require their own generated registrations or `link.xml`; validate stripping in a representative Player build.

## Troubleshooting

| Symptom | Likely cause | Resolution |
| --- | --- | --- |
| `WindowId` validation fails | Empty `WindowId` | Assign a stable ID in the configuration asset |
| `Opening by id requires an IUIWindowAssetProvider` | No provider supplied | Pass a provider to `UIService` or open with a direct configuration |
| Window reports an incomplete configuration | Missing source reference, location, or layer | Fill the source-specific field and `Layer`; ensure its `LayerID` resolves |
| Layer is not registered | No `UILayer` binds the configuration | Bind each layer configuration asset to exactly one `UILayer` on `UIRoot` |
| Prefab is rejected | Prefab root has no `UIWindow` component | Add the derived window component to the root |
| Open fails at capacity | `MaxActiveWindows` reached | Close idle sessions or raise the measured limit |
| Binder registration is rejected | At least one session is active | Close all windows before changing binders |
| Navigation registration fails | Opener is inactive, missing, self-referencing, or duplicate | Use an active opener and a unique child ID |
| Coordinated navigation fails fast | Another `NavigateAsync` is running | Serialize navigation calls in application flow |
| Calls throw on a worker thread | Off-main-thread access | Marshal the call to the Unity main thread |
| Assets stay loaded after close | Provider sharing or cache policy | Review provider sharing; confirm lease disposal |
| Input stays blocked after a transition | Custom transition did not restore state | Restore `CanvasGroup` flags in `finally` |

## Testing

Package tests are split into Editor and PlayMode assemblies. Run them from the Unity Test Runner, or from the command line with a Unity 2022.3 installation:

```text
<UnityEditor> -batchmode -nographics -projectPath <project-root> -runTests -testPlatform EditMode -testFilter CycloneGames.UIFramework.Tests.Editor -testResults <result-path> -quit
```

The sample package supplies scenes, scripts, and EditMode tests that exercise window composition, asset delegation, the stage preview backend, and the optional URP integrations.

## API overview

| Type or member | Purpose |
| --- | --- |
| `UIService` | Main-thread window session owner |
| `UIServiceOptions` | Capacity, instantiation budget, default load context and transition, navigation service |
| `UIOpenOptions` | Opener, context, scene-bound override, per-open load context and transition, transition suppression |
| `UIShutdownMode` | `Immediate` or `Animated` teardown |
| `UIWindow`, `UIWindowState`, `UIWindowConfiguration` | Window behavior, state, and authoring data |
| `UIRoot`, `UILayer`, `UILayerConfiguration` | Hierarchy, draw order, and layer routing |
| `IUIWindowAssetProvider`, `IAssetLease<T>`, `UIAssetReference`, `UIAssetLoadContext` | Provider-neutral loading and leases |
| `IUIWindowBinder`, `IUIWindowBinding`, `IAsyncUIWindowBinding`, `UIWindowBindingContext` | Transactional window extensions |
| `UIPresenterBinder`, `UIPresenter<TView>` | Explicit MVP presenter binding |
| `UINavigationService`, `IUINavigationService`, `UINavigationEntry` | Active-window graph and back navigation |
| `IUIWindowTransitionDriver`, `IUITransitionCoordinator` | Window and navigation transitions |
| `UIPresentationProfile`, `UIPresentationBackendRegistry`, `UIPresentationSurfaceFactory` | Presentation configuration, registration, and activation |
| `IUIPresentationBackend`, `IUIPresentationSurface` | Presentation backend and surface contracts |
