# UIFramework Samples

English | [简体中文](README.SCH.md)

The sample package provides two scenes that progress from opening a direct-referenced window, to MVP presenter wiring and delegate-based loading by ID, to a RenderTexture 3D preview:

1. `ClassicWindowSample.unity` with `ClassicWindowSampleBootstrap`: open an Overlay window from a `UIWindowConfiguration` with a direct prefab reference.
2. The same scene switched to `ClassicWindowMvpSampleBootstrap`: attach a `UIPresenterBinder` and `SampleClassicPresenter`; or call `UIService.OpenAsync(windowId)` backed by `DelegatedUIWindowAssetProvider`.
3. `StagePreviewSample.unity`: build a RenderTexture 3D stage from `UI3DStageConfig`, `UIEmbedded3DPanel`, `UIEmbedded3DInputBridge`, and the sample `UIStage3DOrbitController` handler.

All asset paths below are relative to the Sample package root (`Packages/com.cyclone-games.ui-framework.sample/`).

## Prerequisites

- Install the packages listed in [Dependencies](../README.md#dependencies). Both scenes use UGUI and can run without a URP-specific camera component.
- Sample scripts compile in `CycloneGames.UIFramework.Samples` (`autoReferenced: false`, `defineConstraints: ["UNITY_EDITOR"]`). They run in Editor Edit Mode and Play Mode and are excluded from Player compilation, so production Player asmdefs cannot reference them.
- Stage Preview uses an `EventSystem` with `StandaloneInputModule`. Enable the Input Manager or Both in the host project, or supply the project’s own UGUI input module. Classic opens a passive view and has no `EventSystem`.
- Project scenes and prefabs must not reference package templates such as `Editor/Templates/UI/UIFramework_TEMPLATED.prefab` in the main package. Classic samples use their own prefabs under `Samples/ClassicWindow/Prefabs/`.

## Classic window sample

1. Open `Samples/ClassicWindow/Scenes/ClassicWindowSample.unity` in the Editor.
2. Select `Boot` and inspect `ClassicWindowSampleBootstrap`. `uiRoot` (`UI Root`) points to the `UIRoot` component on the `UIRoot` object inside the `UIFramework` prefab instance, and `firstWindowConfiguration` (`First Window Configuration`) points to `Samples/ClassicWindow/Config/SampleClassicWindowConfig.asset`.
3. Enter Play Mode. `SampleClassicWindow` opens on the `General` layer. With a log writer installed, `UIFrameworkSamplesLog` receives `[UIFrameworkSamples] Opened window 'SampleClassicWindow'.`.

What to look for in the scene and assets:

- The `UIFramework` prefab instance has no `UICamera` and holds six layer children under `UIRoot` (`Layer_General`, `Layer_Dialogue`, `Layer_Menu`, `Layer_Notification`, `Layer_FullScreenMovieOverlay`, `Layer_System`). The root `Canvas` uses `ScreenSpaceOverlay` (`overrideSorting = false`, `sortingOrder = 0`) and a `CanvasScaler` with reference resolution `1920 x 1080` and match `0.5`.
- `SampleClassicWindowConfig.asset` sets `windowId = SampleClassicWindow`, `source = PrefabReference` pointing at `Prefabs/SampleClassicWindow.prefab`, and `layer` referencing the main package preset `UILayer_General` (`Runtime/ScriptableObject/UI/Layer/`). A direct prefab source needs no asset provider.
- `ClassicWindowSampleBootstrap` configures `UIServiceOptions` (`InitialWindowCapacity = 4`, `MaxActiveWindows = 8`, `MaxInstantiatesPerFrame = 1`), constructs `UIService` with `uiRoot` and `options` (no provider), awaits `OpenAsync(firstWindowConfiguration, cancellationToken: lifetimeToken)`, then waits on `UniTask.WaitUntilCanceled(lifetimeToken)`. In `finally` it awaits `ShutdownAsync(UIShutdownMode.Immediate, CancellationToken.None)` and calls `Dispose()` if the service is not yet disposed.

### MVP variant

1. On `Boot`, remove `ClassicWindowSampleBootstrap` and add `ClassicWindowMvpSampleBootstrap`.
2. Assign the same `UIRoot` to `UI Root` and `SampleClassicWindowConfig` to `First Window Configuration`.
3. Enter Play Mode. `ClassicWindowMvpSampleBootstrap` creates a `UIPresenterBinder` (`initialCapacity: 1`), registers `SampleClassicPresenter` under `firstWindowConfiguration.WindowId`, and passes it in `binders` to `UIService`.

In this sample, `SampleClassicWindow` implements `ISampleClassicView` and exposes `UICmd_PrimaryAction()`, which you can wire to a Button `OnClick`. `SampleClassicWindow.SetStatus(string)` writes the message to `UIFrameworkSamplesLog` rather than updating a scene label, so presenter status changes appear in the log. `SampleClassicPresenter` calls `SetStatus("MVP presenter is ready.")` in `OnViewOpened`, calls `SetStatus("Primary action handled by the presenter.")` in `OnPrimaryAction()`, and clears its listener in `Dispose()` (`View?.SetListener(null)` before `base.Dispose()`). `SampleClassicWindow.OnDestroy` also clears its listener reference.

### Provider-backed loading by window ID

Opening by `windowId` string requires an `IUIWindowAssetProvider`. `DelegatedUIWindowAssetProvider` (namespace `CycloneGames.UIFramework.Samples.ClassicWindow`) adapts two host delegates of type `LoadAssetAsync<TAsset>`. Each delegate has the signature `(string location, UIAssetLoadContext context, CancellationToken cancellationToken)` and returns `UniTask<TAsset>` where `TAsset : UnityEngine.Object`.

Duplicate `SampleClassicWindowConfig.asset` into a project-owned folder. Keep the ID `SampleClassicWindow`, set `Source` to `PathLocation` and `PrefabLocation` to `UI/SampleClassicWindow`. Disable the original bootstrap. Assign the duplicate configuration, `UIRoot` and the root GameObject of `SampleClassicWindow.prefab` to the component below. The original direct reference bypasses the prefab delegate.

Use an asmdef with `UNITY_EDITOR` in `defineConstraints` and explicit references to `CycloneGames.UIFramework.Samples`, `CycloneGames.UIFramework.Runtime` and `UniTask`. Attach `DelegatedProviderDemo` to `Boot`. The window stays open until the owner is destroyed.

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.UIFramework.Runtime;
using CycloneGames.UIFramework.Samples.ClassicWindow;
using UnityEngine;

public sealed class DelegatedProviderDemo : MonoBehaviour
{
    [SerializeField] private UIRoot uiRoot;
    [SerializeField] private UIWindowConfiguration configurationAsset;
    [SerializeField] private GameObject prefabAsset;

    private void Start()
    {
        OpenByIdAsync(this.GetCancellationTokenOnDestroy()).Forget();
    }

    private async UniTask OpenByIdAsync(CancellationToken lifetimeToken)
    {
        var provider = new DelegatedUIWindowAssetProvider(
            LoadConfigurationAsync,
            LoadPrefabAsync);

        var ui = new UIService(uiRoot, assetProvider: provider);
        try
        {
            await ui.OpenAsync("SampleClassicWindow", cancellationToken: lifetimeToken);
            await UniTask.WaitUntilCanceled(lifetimeToken);
        }
        catch (System.OperationCanceledException) when (lifetimeToken.IsCancellationRequested)
        {
        }
        finally
        {
            try
            {
                await ui.ShutdownAsync(UIShutdownMode.Immediate, CancellationToken.None);
            }
            finally
            {
                ui.Dispose();
            }
        }
    }

    private UniTask<UIWindowConfiguration> LoadConfigurationAsync(
        string location,
        UIAssetLoadContext context,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return UniTask.FromResult(configurationAsset);
    }

    private UniTask<GameObject> LoadPrefabAsync(
        string location,
        UIAssetLoadContext context,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (location != "UI/SampleClassicWindow")
        {
            throw new System.ArgumentException("Unknown prefab location.", nameof(location));
        }
        return UniTask.FromResult(prefabAsset);
    }
}
```

`DelegatedUIWindowAssetProvider` behavior to note when adapting it:

- Configuration acquisition requires a non-whitespace `windowId`; prefab acquisition requires `reference.IsValid` (a non-empty `Location` via `UIAssetReference`). Both reject strings longer than 1024 characters or containing `'\0'` (`ArgumentException`).
- Both methods verify the Unity main thread (`PlayerLoopHelper.IsMainThread`) and throw `OperationCanceledException` when called with an already-canceled token.
- After awaiting a delegate, `AwaitLeaseAsync` switches back to the main thread (`UniTask.SwitchToMainThread()`), re-checks the cancellation token, throws `InvalidOperationException` if the delegate returned `null`, and returns a lease. A canceled wait after delivery therefore never leaks an asset reference silently into a session.
- `IUIAssetLease<T>.Asset` throws `ObjectDisposedException` after the lease is disposed. Lease `Dispose()` only clears the session-side reference (idempotent on the main thread); the host asset system retains ownership of loaded assets and their unloading.

## Stage preview 3D sample

`StagePreview` wires `UI3DStageConfig`, `UIEmbedded3DPanel`, and `UIEmbedded3DInputBridge` on a single UGUI canvas. The panel holds its pooled `RenderTexture` and budget lease from `Activate()` to `Release()`.

```mermaid
flowchart LR
    Boot["Boot<br/>StagePreviewSampleController + UI3DStageHost"] --> Panel["StagePreviewPanel<br/>UIEmbedded3DPanel"]
    Host["UI3DStageHost.Pool"] --> Panel
    Cfg["StagePreviewStageConfig.asset<br/>(UI3DStageConfig)"] --> Panel
    Ctrl["StagePreviewSampleController"] --> Bridge["UIEmbedded3DInputBridge on DisplaySurface"]
    Bridge -->|SetPointerHandler| Orbit["UIStage3DOrbitController<br/>(sample IUIStage3DPointerHandler)"]
    UGUI["UGUI EventSystem"] --> Bridge
    Panel --> RT["Pooled RenderTexture"] --> Raw["RawImage DisplaySurface"]
    Orbit -->|Drag yaw and Click raycast check| Model["Spawned StagePreviewVisual model"]
```

### Scene structure and serialized bindings

Open `Samples/StagePreview/Scenes/StagePreviewSample.unity`. Its main objects and serialized references are:

- `SampleStageCanvas`: root `Canvas` in `ScreenSpaceOverlay` (`overrideSorting = false`, `sortingOrder = 0`) with `CanvasScaler` and `GraphicRaycaster` (`blockingObjects = None`).
- `StagePreviewPanel` (under `SampleStageCanvas`): carries both `UIEmbedded3DPanel` and `UIStage3DOrbitController`.
  - `UIEmbedded3DPanel` fields: `subCanvas` → child `SubCanvas` `Canvas`; `displaySurface` → `DisplaySurface` `RawImage`; `renderCamera` → `StageRoot/DisplayCamera` `Camera`; `stageRoot` → `StageRoot` `Transform`; `renderLayer` → `30`; `stageConfig` → `StagePreviewStageConfig.asset`; `keyLight` → `StageRoot/KeyLight` `Light`; `stageHost` → `Boot`'s `UI3DStageHost`; `preferredTierIndex` → `0`; `stageVolumeBehaviour` → empty.
  - `UIStage3DOrbitController` fields: `panel` → sibling `UIEmbedded3DPanel` (if left empty, `Awake` resolves `GetComponentInParent<UIEmbedded3DPanel>(true)`); `target` → empty in scene (set at runtime from the spawned model); `dragDegreesPerUnit` → `180`; `rotateOnClickTarget` → `true`; `clickRotationDegrees` → `45`.
- `SubCanvas` has its own `GraphicRaycaster`. Its child `DisplaySurface` holds the raycastable `RawImage` and `UIEmbedded3DInputBridge`. The bridge sends pointer events to `UIStage3DOrbitController`.
  - `StageRoot`: contains `DisplayCamera` (`Camera`) and `KeyLight` (`Light`).
- `EventSystem`: `EventSystem` with UGUI `StandaloneInputModule`.
- `Boot`: `UI3DStageHost` (owns the scene's shared `UI3DStagePool`) and `StagePreviewSampleController` with `panel`, `inputBridge`, `orbitController`, and `stageHost` all assigned.

Before Play Mode, check layer setup and culling masks:

- The sample uses numeric user layer index `30`. Unity reserves indices `8..31` for user layers, so `1 << 30` works in culling masks even if slot `30` has no label in `Project Settings > Tags and Layers`.
- For your own project, assign a named layer to a free user slot in `Project Settings > Tags and Layers`, then set the panel's `renderLayer` to that layer (or leave `renderLayer = -1` and assign layers manually on `stageRoot`). Keep `DisplayCamera`'s culling mask including that layer so the stage camera renders the model, and exclude it from any main scene camera so the stage is not drawn a second time in world space.

### Stage configuration asset

`Samples/StagePreview/Config/StagePreviewStageConfig.asset` is a `UI3DStageConfig` asset configured with:

- `stageId = sample.stage3d.preview` (pool budget key).
- `stageModelPrefab` = `Prefabs/StagePreviewVisual.prefab` (two renderers sharing `StagePreviewMaterial.mat` using `StagePreviewUnlit.shader`, plus a `BoxCollider` so `TryRaycastStage` can hit the model).
- Camera settings: `fieldOfView = 35`, `nearClipPlane = 0.1`, `farClipPlane = 20`, `clearFlags = SolidColor`, `backgroundColor = (0.05, 0.07, 0.12, 1)`.
- `textureTiers`: `512x288x24`, `768x432x24`, `1024x576x24` (`preferredTierIndex = 0` selects `512x288x24`).
- `antiAliasing = 2` (2x MSAA), `useHdrFormat = false`, `refreshMode = DirtyFrame`, `refreshIntervalFrames = 1`.
- `maxActiveInstances = 1`, `overflowPolicy = Reject`, `idleTextureRetentionPerTier = 1`.

Select the asset to edit tiers and budgets in the custom Inspector with validation feedback and memory estimates.

### Running, interaction, and controls

1. Open `Samples/StagePreview/Scenes/StagePreviewSample.unity` and enter Play Mode.
2. `StagePreviewSampleController.Start()` calls `Activate()` when `Application.isPlaying` is `true`:
   - If `panel` is unassigned, it logs an error and returns `Failed`.
   - When both `inputBridge` and `orbitController` are assigned, it calls `inputBridge.SetPointerHandler(orbitController)` to point the bridge at the sample handler.
   - It calls `panel.Activate()`, which validates configuration and hierarchy, acquires a `512x288` 2x MSAA `RenderTexture` from `stageHost.Pool`, applies spatial offset and `renderLayer = 30`, binds `RawImage.texture` and `Camera.targetTexture`, and instantiates `StagePreviewVisual.prefab` under `stageRoot` as `panel.OwnedModelInstance`.
   - On `UI3DStageActivationStatus.Active` with a non-null `orbitController`, it calls `orbitController.SetTarget(panel.OwnedModelInstance.transform)`. `controller.IsReady` (`panel != null && panel.IsActive`) then becomes `true`.
3. Interact on `DisplaySurface`:
   - Drag horizontally: `UIStage3DOrbitController` handles `Drag` and rotates `target` around local Y by `-NormalizedDelta.x * dragDegreesPerUnit` (`-NormalizedDelta.x * 180` degrees), then calls `panel.RequestRedraw()` so the `DirtyFrame` stage renders one frame. `Move` is not handled, so hover callbacks do not rotate the model. Because this sample handler uses `NormalizedDelta.x`, its turn speed follows a fraction of surface width; handlers computing geometric angles should use `ScreenDelta` instead (see the main package's Stage3D guide).
   - Click the model: with `rotateOnClickTarget` enabled (`true` in this scene), `Click` calls `panel.TryRaycastStage(pointerEvent.NormalizedPosition, out _)`. Only a hit on a non-trigger collider inside `stageRoot` rotates `target` by `clickRotationDegrees` (`45` degrees) around local Y and calls `RequestRedraw()`. The controller ignores all events when `isActiveAndEnabled` is `false` or `target` is `null`.
4. Drive display state from your own script. This example talks to `UIEmbedded3DPanel` directly, so it only needs `CycloneGames.UIFramework.Stage3D` and can live in a normal production assembly:

```csharp
using CycloneGames.UIFramework.Stage3D;
using UnityEngine;

namespace Game.UI
{
    public sealed class StagePanelControls : MonoBehaviour
    {
        [SerializeField] private UIEmbedded3DPanel stagePanel;

        public void ToggleVisible(bool visible)
        {
            if (stagePanel != null)
            {
                stagePanel.SetHostVisible(visible);
            }
        }

        public void PauseStage(bool paused)
        {
            if (stagePanel != null)
            {
                stagePanel.SetPaused(paused);
            }
        }

        public void ForceRedraw()
        {
            if (stagePanel != null)
            {
                stagePanel.RequestRedraw();
            }
        }
    }
}
```

`StagePreviewSampleController` also exposes public members for UI buttons or other scripts in assemblies that reference the Sample assembly (Editor/tests only):

- `Activate()` returns `UI3DStageActivationStatus` (`Active` on success, `Rejected` or `Queued` under budget rules, `Failed` on configuration/rig/pool errors with `LastFailureReason` on the panel). Call it again after `Release()` to reactivate.
- `Release()` calls `orbitController.SetTarget(null)` (when `orbitController` is assigned) and `panel.Release()` (when `panel` is assigned). The panel unbinds textures, returns the `RenderTexture` to idle retention (one idle texture kept per tier in this config), and destroys its owned model instance. `OnDestroy` calls `Release()` as cleanup.
- `SetHostVisible(bool)`, `SetPaused(bool)`, and `RequestRedraw()` forward to the panel methods when `panel` is non-null, and `IsReady` returns `panel != null && panel.IsActive`.

## Using the pattern in your own project

Copy these patterns into your own project assemblies rather than referencing `CycloneGames.UIFramework.Samples` (which only compiles for Editor):

1. Add `CycloneGames.UIFramework.Stage3D` to your assembly's asmdef `references` (and `CycloneGames.UIFramework.Runtime` when deriving from `UIWindow`).
2. Create a project-owned `UI3DStageConfig` asset with a non-empty `stageId` and appropriate texture tiers, and place `UI3DStageHost` on a persistent `UIRoot` or application root (or assign `stageHost` explicitly per panel).
3. Create a nested `subCanvas` with a `GraphicRaycaster`, a raycastable `RawImage`, a `stageRoot` and a child `renderCamera`. Bind the panel fields and check `panel.TryValidateRig(out detail)`.
4. Call `panel.Activate()` in `UIWindow.OnOpened` and `panel.Release()` in `OnClosed`. Forward host visibility changes with `panel.SetHostVisible(visible)` so covered windows stop rendering without dropping RT and budget leases.
5. Write an `IUIStage3DPointerHandler` (`MonoBehaviour` or plain C# class) in your own assembly (for example a small orbit/selection handler inspired by `UIStage3DOrbitController`) and bind it through `pointerHandler` or `SetPointerHandler`. Keep drag on `Drag` and hover on `Move`, use `ScreenDelta` for geometric angles, pass all constructor arguments of `StagePointerEvent` explicitly when emitting synthetic events, and call `RequestRedraw()` after model changes in `DirtyFrame` mode.
6. Verify that no production scene references sample scripts. See [Player build isolation](../README.md#player-build-isolation) before removing the sample package.
