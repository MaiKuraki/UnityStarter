# Stage3D Reference and Input Guide

English | [简体中文](Stage3D.SCH.md)

Use a stage to render a character, item or other interactive model into a UGUI window. Reference `CycloneGames.UIFramework.Stage3D` in the assembly that owns the panel. See [UIFramework](../README.md) for window setup.

```mermaid
flowchart LR
    Window["Window view or controller"] -->|Activate / Release| Panel["UIEmbedded3DPanel"]
    Host["UI3DStageHost"] --> Pool["UI3DStagePool"]
    Config["UI3DStageConfig asset"] --> Panel
    Panel --> Pool
    Pool --> RT["Pooled RenderTexture"]
    RT --> Raw["RawImage displaySurface"]
    Panel --> Cam["Stage camera and key light"]
    UGUI["UGUI EventSystem"] --> Bridge["UIEmbedded3DInputBridge"]
    Bridge --> Handler["IUIStage3DPointerHandler"]
    Handler -.->|On-demand queries| Panel
```

## Building the panel hierarchy

1. Add `UIEmbedded3DPanel` to a child GameObject of the window and keep that GameObject active while the stage is open so `LateUpdate` can tick refresh modes.
2. Add a child Canvas (`subCanvas`) under the panel. Leave `overrideSorting` off. For pointer input, put a `GraphicRaycaster` on the Canvas that owns the `RawImage`.
3. Place `RawImage` (`displaySurface`) on or under `subCanvas` with `raycastTarget` enabled for pointer input. Leave `RawImage.texture` empty at authoring time (`Awake` clears it and `Activate` binds the pooled texture).
4. Add an empty child `Transform` `stageRoot` under the panel object and place `renderCamera` (`Camera`) under `stageRoot`. `TryValidateRig(out detail)` checks this hierarchy before allocating resources.
5. Bind `UIEmbedded3DPanel` serialized fields: `subCanvas`, `displaySurface`, `renderCamera`, `stageRoot`, `stageConfig` (create via `Assets > Create > CycloneGames > UIFramework > 3D Stage Config`), optional `keyLight` (defaults to the first child `Light` under `stageRoot`), optional `stageVolumeBehaviour`, optional `stageHost`, `renderLayer` (`-1` or `0..31`, default `-1`), and `preferredTierIndex` (default `0`).
6. Place one `UI3DStageHost` (`[DisallowMultipleComponent]`) on a persistent root such as `UIRoot` or an application root, and keep it alive longer than its panels. A panel resolves its pool from `Activate(poolOverride)` first, then serialized `stageHost`, parent `UI3DStageHost`, or a host under `transform.root`; missing or disposed pools produce `Failed`.
7. For pointer input, add `UIEmbedded3DInputBridge` to `displaySurface.gameObject`, bind `panel` (optional `displayArea` falls back to `panel.DisplaySurface.rectTransform`), and assign an `IUIStage3DPointerHandler` via `pointerHandler` or `SetPointerHandler`. The scene needs an `EventSystem` with an input module and a `GraphicRaycaster` covering `displaySurface`.

## Lifecycle, budgets, and model ownership

Call `Activate()` (or `Activate(poolOverride)`) from `UIWindow.OnOpened` and `Release()` from `OnClosed`. `Activate()` returns `UI3DStageActivationStatus` and is idempotent while `Active` or `Queued`:

- `Inactive` (`0`): initial state, or state after `Release()`.
- `Active` (`1`): holds a pooled `RenderTexture` and budget lease and is bound to `displaySurface`.
- `Rejected` (`2`): `maxActiveInstances` for this `stageId` is full and `overflowPolicy` is `Reject`. Rejection is a policy outcome and does not log an error.
- `Queued` (`3`): budget is full and `overflowPolicy` is `Queue`. The panel waits in a per-`stageId` FIFO queue with no automatic timeout; a release of an active panel with the same `stageId` grants the next queued client. `Release()` cancels a queued entry.
- `Failed` (`4`): invalid configuration, failed rig check, missing/disposed pool, or texture binding failure. Read `panel.LastFailureReason` and call `stageConfig.Validate(errors)` for full validation messages; each entry into `Failed` logs one error under `CycloneGames.UIFramework.Stage3D`.
- `Disposed` (`5`): `OnDestroy` has run; subsequent `Activate()` calls return `Disposed`.

Budgets are shared per `stageConfig.StageId` across panels on the same `UI3DStagePool`. Model ownership follows three rules:

- `stageModelPrefab` on the config is instantiated by the panel under `stageRoot`, exposed as `panel.OwnedModelInstance`, and destroyed on `Release()`.
- Objects already placed under `stageRoot` in the prefab stay children of the prefab and are not destroyed by `Release()`.
- Objects passed to `AttachVisual` are tracked by reference only. Neither `DetachVisual` nor `Release()` destroys them or changes their parent; reparent or dispose them from the script or asset provider that owns them.

All panels sharing a `stageId` in one pool must agree on `maxActiveInstances`. The first admission fixes the limit until the last release. A client owns one active or queued request. A conflicting limit or full queue returns `Rejected`. The pool accepts up to 64 pending requests by default. Call `Release()` to cancel a queued panel. A failed or throwing grant hands the slot to the next waiter.

```csharp
using CycloneGames.UIFramework.Runtime;
using CycloneGames.UIFramework.Stage3D;
using UnityEngine;

namespace Game.UI
{
    public sealed class CharacterPreviewWindow : UIWindow
    {
        [SerializeField] private UIEmbedded3DPanel stagePanel;

        protected override void OnOpened()
        {
            base.OnOpened();
            if (stagePanel != null)
            {
                stagePanel.Activate();
            }
        }

        protected override void OnClosed()
        {
            if (stagePanel != null)
            {
                stagePanel.Release();
            }

            base.OnClosed();
        }

        public bool ShowExternalModel(GameObject loadedInstance)
        {
            return stagePanel != null && stagePanel.AttachVisual(loadedInstance);
        }

        public void ReturnExternalModel(GameObject loadedInstance, Transform ownerRoot)
        {
            if (stagePanel == null || loadedInstance == null)
            {
                return;
            }

            if (stagePanel.DetachVisual(loadedInstance))
            {
                loadedInstance.transform.SetParent(ownerRoot, false);
            }
        }
    }
}
```

## Configuration asset: UI3DStageConfig

Create an asset from `Assets > Create > CycloneGames > UIFramework > 3D Stage Config`. `UI3DStageConfig` is a `ScriptableObject` (not sealed) whose 17 serialized fields map to read-only PascalCase properties. A panel reads only this asset for camera, lighting, texture tiers, MSAA/HDR, refresh mode, and instance budget.

Field defaults and valid ranges:

- `stageId` (`string`, default `""`): pool budget key, not an asset path. Must be non-empty with no leading or trailing whitespace. Panels sharing a pool and the same `StageId` share one concurrency budget.
- `stageModelPrefab` (`GameObject`, default `null`): optional model prefab spawned by the panel on activation. When non-null, it must contain at least one child `Renderer` (checked with `GetComponentInChildren<Renderer>(true)`). Leave it `null` to keep models already under `StageRoot` or to attach models later with `AttachVisual`.
- `fieldOfView` (`float`, default `35`): camera vertical FOV in degrees, finite and inside `(0, 180)`. Typical previews use `10` to `90`.
- `nearClipPlane` (`float`, default `0.1`) and `farClipPlane` (`float`, default `20`): finite positive distances with `farClipPlane > nearClipPlane`.
- `clearFlags` (`CameraClearFlags`, default `SolidColor`): `SolidColor`, `Depth`, or `Nothing`. `Skybox` is rejected. `backgroundColor` (`Color`, default `(0.05, 0.07, 0.12, 1)`) requires finite components and is used by the camera when `clearFlags` is `SolidColor`.
- `lighting` (`UI3DStageLightingSettings`): `applyToKeyLight` (default `true`), `keyLightColor` (`Color.white`), `keyLightIntensity` (`1.1`, finite and `>= 0`), `keyLightEulerAngles` (`(40, 50, 0)`, finite components), and `keyLightShadows` (`LightShadows.None`; `None`, `Hard`, or `Soft`).
- `volume` (`UI3DStageVolumeSettings`): `enabled` (default `false`), `weight` (`0`, valid `0..1`), and `priority` (`0`, valid `-100..100`).
- `textureTiers` (`UI3DStageTextureTier[]`): default three tiers `512x288x24`, `768x432x24`, `1024x576x24`. Array must be non-empty with no duplicate `(width, height, depth)` entries. `width` and `height` must be in `16..4096`; `depth` must be `0`, `16`, or `24`.
- `antiAliasing` (`int`, default `1`): MSAA sample count, restricted to `1`, `2`, `4`, or `8`.
- `useHdrFormat` (`bool`, default `false`): when `true`, pooled textures request `RenderTextureFormat.DefaultHDR`; when `false`, `RenderTextureFormat.ARGB32` (both use `RenderTextureReadWrite.sRGB`). Neither flag changes project color space, enables post-processing, or assigns materials.
- `refreshMode` (`UI3DStageRefreshMode`, default `Continuous`): `Continuous`, `DirtyFrame`, or `FrameLimited`.
- `refreshIntervalFrames` (`int`, default `1`): frame interval for `FrameLimited`, in `1..120`.
- `maxActiveInstances` (`int`, default `1`): concurrent active budget per `stageId` in this pool, in `1..64`.
- `overflowPolicy` (`UI3DStageOverflowPolicy`, default `Reject`): `Reject` or `Queue`.
- `idleTextureRetentionPerTier` (`int`, default `0`): maximum idle textures retained per tier, in `0..8`. Default `0` destroys textures on release.

### Validation methods

- `bool IsValid`: returns a boolean without formatting strings or allocating collections. Panels call it before requesting resources.
- `bool Validate(ICollection<string> errors)`: throws `ArgumentNullException` when `errors` is `null`. Otherwise appends every detected English error string to `errors` (without clearing existing entries) and returns `true` only when zero errors were found for this config.
- `bool HasTextureTier(int width, int height, int depth)`: returns `true` when a tier with exactly matching width, height, and depth exists.

`IsValid` and `Validate` return the same pass/fail result and do not query GPU capabilities. Hardware support for MSAA levels or `DefaultHDR` appears only as non-blocking Inspector hints, so a config asset validates identically across Editor machines and GPUs.

## Custom Inspector (UI3DStageConfigEditor)

`UI3DStageConfigEditor` (`Editor/InspectorDrawer/UI3DStageConfigEditor.cs`) shows a `VALID` or `INVALID` badge and lists all validation errors above the foldouts. It supports multi-object editing (`[CanEditMultipleObjects]`) with mixed-value indicators and one Undo/Redo group per edit batch. Fields are organized into six foldout groups:

- `Stage & Model`: `stageId` and `stageModelPrefab`, with hints explaining that `Stage Id` is a budget key and that leaving the model prefab empty uses prefab children or runtime-attached visuals.
- `Camera`: `fieldOfView`, `nearClipPlane`/`farClipPlane` (inline red notice when clip ordering is invalid), `clearFlags` dropdown (`Solid Color`, `Depth`, `Nothing`, with an error notice if a serialized value falls outside that set), and `backgroundColor` (disabled unless `Clear Flags` is `Solid Color`).
- `Key Light`: `Apply to Key Light` toggle and child fields for color, intensity, Euler angles, and shadows. Child fields stay visible and are greyed out when the toggle is off.
- `Stage Volume`: `Enable Stage Volume` toggle plus `weight` slider (`0..1`) and `priority` field (`-100..100`), greyed out while the toggle is off. The muted hint states the actual runtime rule: the panel toggles the assigned `stageVolumeBehaviour` enabled state only, while `weight` and `priority` must be set on the `Volume` component itself or from upper-layer code.
- `Render Texture Tiers`: compact `width`/`height`/`depth` rows with `depth` dropdown (`0 (No Depth)`, `16-bit`, `24-bit`), per-row delete (disabled on the last remaining tier or mixed values), `+ Add Tier`, `Presets` menu, and a `Remove Duplicates` button shown only when duplicates exist. Each row shows its GCD aspect ratio, a memory estimate (`width * height * (color bytes + depth / 8) * MSAA` with 4 color bytes for LDR and 8 for HDR), and a yellow notice when duplicated.
- `Refresh, Anti-Aliasing & Budget`: `refreshMode` explanation, `refreshIntervalFrames` (greyed out unless `FrameLimited`, which also shows an approximate frame rate hint), `antiAliasing` dropdown (`1 (Off)` to `8 (8x MSAA)`, with an MSAA memory/resolve hint above 1), `useHdrFormat` explanation and non-blocking `SystemInfo` warning when `DefaultHDR` is unsupported, `maxActiveInstances` slider (`1..64`), `overflowPolicy` explanation matching real pool behavior, and `idleTextureRetentionPerTier` slider (`0..8`) with retention and concurrent-budget memory upper-bound estimates. Estimates cover this config's unique tiers, not a live byte counter per config in the pool.

At runtime, camera fields and lighting (when `applyToKeyLight` is enabled) are applied to `renderCamera` and `keyLight` (or the first child `Light` under `stageRoot` when `keyLight` is empty). For volume, the panel only executes `stageVolumeBehaviour.enabled = config.Volume.enabled` when `stageVolumeBehaviour` is assigned.

## Pool and panel lifecycle details

`UI3DStagePool` caches idle `RenderTexture` instances by `UI3DStageTextureTier` value equality (`width`, `height`, `depth`). Pool-created textures use bilinear filtering, clamp wrap, and mipmaps disabled, and are named `"UIEmbedded3D_" + ownerInstanceId`.

When `AcquireTexture` checks an idle list, it matches `candidate.graphicsFormat` against `GraphicsFormatUtility.GetGraphicsFormat(format, true)` and `candidate.antiAliasing` against the requested MSAA count. Comparing resolved `GraphicsFormat` matters because `DefaultHDR` resolves to a device-dependent format such as `ARGBHalf` on D3D11, which does not equal `RenderTextureFormat.DefaultHDR`. Mismatching idle textures in that tier bucket are destroyed instead of returned. `ReleaseTexture` keeps textures while the idle list count is below `idleTextureRetentionPerTier` and destroys surplus textures immediately.

Pool counters and methods:

- `ActiveLeaseCount`: active budget leases (active admissions).
- `IdleTextureCount` and `PendingCount`: current idle cached texture count and queued client count.
- Cumulative counters: `CreatedTextureCount`, `ReusedTextureCount`, `DestroyedTextureCount`, `RejectedCount`, `QueuedRequestCount`, `GrantedFromQueueCount`.
- `TrimIdle()` destroys all idle textures without touching active leases. `ReleaseAll()` disposes the pool and destroys all textures it tracks, idle or active. After disposal, `RequestActivation` and `AcquireTexture` throw `ObjectDisposedException`.
- Use the Unity main thread for pool methods, panel commands and input events.

Panel state transitions and component callbacks:

- `Awake` applies camera/light/volume-toggle settings, disables `renderCamera`, and clears `displaySurface.texture`. Resources are acquired only on explicit `Activate()` (typically from `UIWindow.OnOpened`).
- `Activate()` while `Active` reapplies visibility/pause suppression and returns `Active`. `Activate()` while `Queued` returns `Queued` without adding a second queue entry.
- `Release()` cancels a queued request, disables the camera, unbinds and returns its texture, destroys the owned model, then returns the admission slot. The next queued client can reuse the texture immediately.
- `OnDisable` disables `renderCamera` immediately; `OnEnable` reapplies suppression if still `Active`; `OnDestroy` calls `Release()` and sets status to `Disposed`.
- `SetHostVisible(bool)` and `SetPaused(bool)` keep the RT and budget leases and resume with a dirty redraw in `DirtyFrame` mode. `RequestRedraw()` only takes effect in `DirtyFrame` while `Active` (and increments `RedrawRequestCount`).
- `AttachVisual(GameObject visual, Transform anchor = null)` requires `Active`, a non-null `visual`, and no parent cycle. It parents under `anchor` when `anchor` is `stageRoot` or its descendant (otherwise `stageRoot`), resets local position/rotation/scale, strips a `(Clone)` name suffix, applies the effective layer recursively, and marks dirty. It returns `false` on invalid input or when inactive.
- A preferred tier index outside the configured range falls back to the first tier.

## Spatial isolation, layers, and refresh

A pool assigns each active client a distinct local offset and recycles its slot on release. The default spacing is 100 local units. To change the queue budget and spacing, pass a shared `new UI3DStagePool(maxPendingRequests: 16, stageSpacing: 200f)` to `panel.Activate(pool)` and call `pool.ReleaseAll()` after releasing all panels. Check the model bounds and parent transforms. Different pools and different local coordinate systems can overlap in world space. Exclude the stage layer from the world camera.

`renderLayer` rules:

- `renderLayer = -1` (default): no override on `stageRoot` layers or camera/light culling masks. Models spawned from `stageModelPrefab` or added with `AttachVisual` receive `stageRoot.gameObject.layer` (objects manually placed under `stageRoot` keep their own layer).
- `renderLayer` in `0..31`: sets every GameObject in the `stageRoot` subtree to that layer, sets `renderCamera.cullingMask` to `1 << renderLayer`, and sets all child `Light.cullingMask` values to the same mask. Attached and config-spawned visuals use `renderLayer` too.
- `renderLayer` never affects Canvas `sortingOrder`, sibling index, or window `Priority`.
- Physics raycasts compute mask explicitly (`renderLayer >= 0 ? 1 << renderLayer : renderCamera.cullingMask`) because C# masks shift counts by 31.

Refresh behavior while `Active` and not suppressed:

- `Continuous`: `renderCamera.enabled` stays `true`; Unity renders every frame. Use for animated models.
- `DirtyFrame`: `renderCamera.enabled` stays `false`; `LateUpdate` calls `renderCamera.Render()` once when dirty. Activation, `RequestRedraw()`, `AttachVisual`, `DetachVisual`, and resuming from visibility/pause suppression mark the panel dirty. Use for static or gesture-driven previews to save GPU time.
- `FrameLimited`: `renderCamera.enabled` stays `false`; `LateUpdate` calls `renderCamera.Render()` once at least `refreshIntervalFrames` frames have elapsed since the last render.

## On-demand queries

`UIEmbedded3DPanel` never raycasts automatically during pointer callbacks. Two stateless methods are available to upper-layer code:

- `bool TryGetNormalizedViewportPosition(Vector2 screenPosition, Camera eventCamera, out Vector2 normalizedViewportPosition)` converts `screenPosition` into `displaySurface.rectTransform` local space with `RectTransformUtility.ScreenPointToLocalPointInRectangle` (pass `eventCamera = null` for Screen Space - Overlay), maps to UV in `[0, 1]`, applies `displaySurface.uvRect`, and clamps again. Returns `false` (and writes `Vector2.zero` to `normalizedViewportPosition`) when `displaySurface` is null, conversion fails, or the surface rect width or height is not positive. Allocates nothing, mutates no state, and works before activation.
- `bool TryRaycastStage(Vector2 normalizedViewportPosition, out RaycastHit hit)` returns `false` unless `Active` with non-null `renderCamera` and `stageRoot`. It clamps the input to `[0, 1]`, builds a ray with `renderCamera.ViewportPointToRay`, runs `Physics.SyncTransforms()` and `Physics.Raycast(..., farClipPlane, mask, QueryTriggerInteraction.Ignore)`, and returns `true` only when the hit collider is inside the `stageRoot` subtree (`hit.collider.transform.IsChildOf(stageRoot)`); otherwise it resets `hit` to `default` and returns `false`. Because it calls `Physics.SyncTransforms()`, call it on user actions such as click rather than on every hover tick.

See [Stage pointer input](StageInput.md) for drag, click, custom routing and gesture examples.
