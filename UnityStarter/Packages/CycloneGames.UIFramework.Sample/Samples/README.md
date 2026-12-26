# UIFramework Samples

English | [简体中文](README.SCH.md)

The sample package contains four reference setups that build on each other:

1. A classic Overlay window opened directly from a configuration asset.
2. The same window composed with an MVP presenter and a delegated asset provider.
3. A third-party 3D stage backend that uses only the public presentation contracts.
4. Optional URP full-screen composition and camera-stack routing profiles.

Each sample owns its scenes, prefabs, configuration assets, and scripts. The framework runtime, default `UIRoot` Overlay hierarchy, and ordinary window behavior are unchanged.

## Before you start

- Use Unity 2022.3 or newer. URP samples also require URP 14 or newer.
- Reference `CycloneGames.UIFramework.Samples` explicitly from the assembly that loads the sample scripts. The assembly has `autoReferenced: false`.
- The base sample assembly references `CycloneGames.UIFramework.Runtime`, `CycloneGames.UIFramework.Presentation`, `CycloneGames.UIFramework.Presentation.Contracts`, `CycloneGames.Logging.Core`, `UniTask`, and `UnityEngine.UI`.
- Reference `CycloneGames.UIFramework.Samples.URPComposition` explicitly only in URP 14+ projects. It is gated by `CYCLONEGAMES_URP_14_OR_NEWER` and does not reference the base sample assembly.
- Do not reference the package Editor template `Editor/Templates/UI/UIFramework_TEMPLATED.prefab` directly. The sample scene uses its own copy, `ClassicWindow/Prefabs/SampleUIFramework.prefab`.

## Classic window sample

1. Open `Samples/ClassicWindow/Scenes/ClassicWindowSample.unity`.
2. Select `Boot` and confirm `UI Root` references the scene `UIRoot` component and `First Window Configuration` references `SampleClassicWindowConfig`.
3. Select the scene camera `MainCamera` and confirm its URP camera stack is empty. The `UIFramework` prefab instance has no `UICamera` and renders in Screen Space - Overlay.
4. Enter Play Mode.

`ClassicWindowSampleBootstrap` creates `UIServiceOptions`, constructs `UIService` with the explicit root and no asset provider, awaits `OpenAsync(firstWindowConfiguration, token)`, waits for `GetCancellationTokenOnDestroy()`, and awaits `ShutdownAsync(UIShutdownMode.Immediate, CancellationToken.None)`.

### MVP variant

1. Remove `ClassicWindowSampleBootstrap` from `Boot` and add `ClassicWindowMvpSampleBootstrap`.
2. Assign the same `UIRoot` and `SampleClassicWindowConfig`.
3. Enter Play Mode.

`ClassicWindowMvpSampleBootstrap` creates a `UIPresenterBinder`, registers `SampleClassicPresenter` for `SampleClassicWindow`, and passes the binder to `UIService`. `SampleClassicWindow.UICmd_PrimaryAction` can be bound to a Button `OnClick` event; the view forwards commands through `ISampleClassicViewListener` to the presenter.

### Provider-backed loading

To open a window by ID, supply an `IUIWindowAssetProvider`. `DelegatedUIWindowAssetProvider` builds one from two host delegates and lets the host own loading and caching:

```csharp
var provider = new DelegatedUIWindowAssetProvider(
    loadConfiguration: (location, context, token) => LoadConfigurationAsync(location, context, token),
    loadPrefab: (location, context, token) => LoadPrefabAsync(location, context, token));

var ui = new UIService(uiRoot, provider, options, binders);
await ui.OpenAsync("SampleClassicWindow", cancellationToken: token);
```

Both delegates run on the Unity main thread, observe the supplied token, and return a non-null Unity object. The provider wraps each result in a session-owned lease that clears its reference on dispose without destroying the shared asset. Configure navigation through `UIServiceOptions.NavigationService` and add binders before opening windows; the composition root owns `ShutdownAsync`.

## Stage preview 3D demo

The stage preview sample proves that a complete presentation extension works without changing `CycloneGames.UIFramework.Presentation*` assemblies:

```mermaid
flowchart LR
    Controller["StagePreviewSampleController"] --> Registry["UIPresentationBackendRegistry.Register"]
    Controller --> Factory["UIPresentationSurfaceFactory"]
    Profile["StagePreviewProfile asset"] --> Factory
    Factory --> Backend["StagePreviewBackend"]
    Backend --> Surface["StagePreviewSurface<br/>camera + RenderTexture + RawImage + anchor"]
    Surface --> Resource["StagePreviewResourceProvider<br/>binding id + resource key"]
    Controller --> Content["StagePreviewContentProvider<br/>UniTask content session"]
    Content --> Surface
```

1. Open `Samples/StagePreview/Scenes/StagePreviewSample.unity`.
2. Select `Boot` and confirm `Host Root` references the scene canvas `RectTransform`, `Profile` references `StagePreviewProfile.asset`, `Resources` references `StagePreviewResources.asset`, and `Content` references `StagePreviewContent.asset`.
3. Enter Play Mode. The controller registers `StagePreviewBackend`, resolves the profile through the neutral factory, activates the surface, and mounts the visual acquired from the content provider.
4. Drive the demo through the controller public methods (`RotateVisual`, `SetSpinSpeed`, `SetPaused`, `SetHostVisible`, `RequestRedraw`, `DispatchPointerClick`, `AdvancePreview`, `Shutdown`) or from your own UI events.

How the sample maps to framework extension points:

| Extension point | Sample implementation | Why no core change is needed |
| --- | --- | --- |
| Open keys | `StagePreviewKeys` (`cyclone-games.ui.sample.*`) | Keys are opaque canonical values; the core compares key sets |
| Inheritable profile | `StagePreviewProfile` (`displayTitle`) | `UIPresentationProfile` is inheritable and `Validate()` is virtual |
| Backend configuration | `StagePreviewConfig` (`spinSpeedDegreesPerSecond`, `backgroundColor`, `fieldOfView`) | Derives from `UIPresentationCompositionConfig` and validates its own fields and parameter keys |
| Third-party backend | `StagePreviewBackend`, `StagePreviewSurface` | Implements `IUIPresentationBackend` and optional surface interfaces and registers explicitly |
| Custom capability | `stage-preview` and `spin-control` keys, `IStagePreviewControlSurface` | Optional interfaces are negotiated by capability key; callers check `Capabilities` before casting |
| Resource provider | `StagePreviewResourceProvider` | Resolves the binding id and resource key to a serialized material lease and supports optional prefetch |
| Content provider | `StagePreviewContentProvider`, `StagePreviewContentSession` | Acquires a serialized visual prefab with cancellation and owns mount, pause, and release |
| Editor extension | `StagePreviewConfigEditor`, `StagePreviewProfileEditor` | Derived inspectors reuse base sections through protected hooks and `InspectorUiUtility` |

The sample camera and `RenderTexture` exist only for the demo. The surface creates and releases them on activation, release, and disposal.

## URP composition demo

The URP sample takes a different route: it reuses the neutral `UIPresentationCompositionBackend` with `URPCompositionHost` and an opt-in profile.

1. Confirm the project has URP 14 or newer so `CycloneGames.UIFramework.Samples.URPComposition` compiles.
2. Open `Samples/UniversalRenderPipelineComposition/Scenes/URPCompositionSample.unity`.
3. Select `Boot` and confirm `Profile` references `URPCompositionSampleProfile.asset`, `Resources` references `URPCompositionSampleResources.asset`, and `Visual Prefab` references `StagePreviewVisual.prefab`.
4. Enter Play Mode. `URPCompositionSampleController` creates `URPCompositionHost`, registers `UIPresentationCompositionBackend`, negotiates required and opt-in capabilities, activates the surface, and rotates the instantiated visual.

`URPCompositionSampleProfile.asset` requires `fullscreen-composition`, `visual-rotation`, `host-visibility-suppression`, and `pause-control`, and opts in to `shared-post-processing` and `scoped-styling`. `URPCompositionSampleConfig.asset` selects `HDR Linear` output with bloom and color adjustments, and `URPCompositionSampleResources.asset` supplies the stylize material. Missing resources or failed capability negotiation reject activation without creating half-initialized cameras, targets, or canvases.

## URP camera-stack routing demo

`URPCameraStackRoutingSampleProfile.asset` demonstrates per-screen opt-in for the optional URP camera-stack routing integration. The profile requires `viewport-isolation`, `host-visibility-suppression`, and `pause-control`, opts in to `camera-stack-routing`, selects the `cyclone-games.ui.presentation.backend.urp-camera-stack-routing` backend, and binds `URPCameraStackRoutingSampleConfig.asset` (`canvasPlaneDistance = 1`, `cullingMask = -1`, `renderPostProcessing = true`, `clearDepth = true`).

The composition root creates `URPCameraStackRouter` with an explicit base camera, registers `URPCameraStackRoutingBackend`, and resolves the profile through `UIPresentationSurfaceFactory`. Activation adds an owned Overlay camera to the base camera stack and creates a root `ScreenSpaceCamera` canvas; release removes both without changing the base camera, the Overlay UI root, or default window paths. The URP-gated EditMode tests in `Tests/Editor/URPComposition/URPCameraStackRoutingSampleTests.cs` cover opt-in validation, route activation, and invalid base camera failure closure.

## Editor sample

`Samples/Editor/` contains an Editor-only extension assembly. `StagePreviewConfigEditor` derives from `UIPresentationCompositionConfigEditor` and `StagePreviewProfileEditor` derives from `UIPresentationProfileEditor`. Both reuse the base inspector sections through `protected override` hooks and add sample fields with `InspectorUiUtility`.
