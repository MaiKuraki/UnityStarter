# Configure a window and load its assets

English | [简体中文](AssetLoading.SCH.md) | [UIFramework](../README.md)

## Layers and draw order

`UIRoot` checks the root Canvas, RectTransform, assigned layers, nonempty IDs and duplicate configurations or IDs. Keep the layer list aligned with the actual child order when authoring the scene.

Draw order comes from hierarchy placement and `Priority`:

- Layer order is the child GameObject order under `UIRoot`; `layerList` follows the same order.
- Layer `Canvas` components use `overrideSorting = false`, `sortingOrder = 0`, and `additionalShaderChannels = None`. Each layer has one enabled `GraphicRaycaster` and one `UILayer`.
- Windows are ordered by increasing `Priority`. Equal values keep insertion order. Background siblings remain behind the windows.

Six preset `UILayerConfiguration` assets ship in `Runtime/ScriptableObject/UI/Layer/` (`UILayer_General`, `UILayer_Dialogue`, `UILayer_Menu`, `UILayer_Notification`, `UILayer_FullScreenMovieOverlay`, `UILayer_System`). You can reference them or create project-owned assets from `Assets > Create > CycloneGames > UIFramework > Layer Configuration`.

## Window configuration fields

Create `UIWindowConfiguration` assets from `Assets > Create > CycloneGames > UIFramework > Window Configuration`:

- `WindowId` (`windowId`): non-empty identifier, unique among active sessions.
- `Source` (`PrefabSource`): `PrefabReference`, `PathLocation`, or `AssetReference`.
- `WindowPrefab` (`windowPrefab`): serialized `UIWindow` reference on the prefab root asset, used when `Source` is `PrefabReference`. Its root must contain the window component.
- `PrefabLocation` (`prefabLocation`): provider location string when `Source` is `PathLocation`.
- `PrefabAssetReference` (`prefabAssetRef`): `UIAssetReference` when `Source` is `AssetReference`. `Location` is the runtime address; `EditorGuid` is Editor tracking metadata and must not be used as a runtime address.
- `Layer` (`layer`): target `UILayerConfiguration` also referenced by a `UILayer` under `UIRoot`.
- `Priority` (`priority`): sibling insertion priority within the layer.
- `IsSceneBound` (`isSceneBound`): close the window when the owning active scene changes (default `false`).
- `CanvasIsolationPolicy` (`SubCanvasPolicy`): `InheritLayerCanvas` (default) or `IsolatedCanvas`. Isolation adds a `Canvas` and `GraphicRaycaster`; use it only when measured batching or layout needs justify the extra canvas work.
- `CullWhenHidden` (`cullWhenHidden`): when `false` (default), `SetVisible(false)` changes `CanvasGroup` only; when `true`, it also deactivates the GameObject to skip rendering and event processing at the cost of a layout rebuild on show.

## Asset providers, load context, and leases

`IUIWindowAssetProvider` defines `AcquireConfigurationAsync(windowId, context, ct)` and `AcquirePrefabAsync(reference, context, ct)`, both returning `UniTask<IUIAssetLease<T>>`. `UIService` disposes each session lease once after binding disposal and window release. Providers with internal caching or reference counting keep the underlying asset loaded while other leases (including preload leases) still hold references.

`UIAssetLoadContext` carries separate `ConfigBucket`/`ConfigTag`/`ConfigOwner` and `PrefabBucket`/`PrefabTag`/`PrefabOwner` strings so configuration lookup and prefab lookup can use different metadata. A constructor overload takes one shared bucket/tag/owner and applies it to both groups. Fields resolve per property by `Merge`, in this precedence order:

1. `UIOpenOptions.AssetLoadContext` on the current request.
2. `UIRoot.AssetContextProvider.LoadContext` when an `UIAssetContextProvider` component is assigned on `UIRoot` (create its asset from `Assets > Create > CycloneGames > UIFramework > UI Asset Context Asset`).
3. `UIServiceOptions.DefaultAssetLoadContext`.

`Merge` falls back on `null` only: passing `null` inherits the next level's value, while `""` overrides it with an explicit empty string. `HasAnyMetadata` reports whether any of the six strings is non-empty.

For the built-in adapter see [AssetManagement](Integrations.md). For a custom backend, implement `IUIWindowAssetProvider` and return one independently releasable lease per acquisition.

## Preloading window assets

Preloading warms assets in the provider's cache before `OpenAsync` is called. It never instantiates `UIWindow` GameObjects, changes window state or `OpenerId`, touches navigation, or requires `UILayer` registration. Preload entries hold independent `IUIAssetLease<T>` handles; `OpenAsync` always acquires its own session leases. Speed-up depends on the provider sharing cached assets by reference count: a provider that reloads unconditionally on every `Acquire` still behaves leak-free, but gains no cache hit from preloading.

`IUIService` and `UIService` expose four members:

- `PreloadWindowAsync(string windowId, CancellationToken cancellationToken = default)`: starts or joins one shared preload per case-sensitive `WindowId`. Concurrent calls for the same key share one acquisition, and calls after `IsPreloaded` is `true` complete immediately. The external `cancellationToken` cancels only that caller's wait; other joiners continue.
- `bool IsPreloaded(string windowId)`: allocation-free check returning `true` only when all required leases are held in a valid warm state. Returns `false` while loading, after failure/release/eviction, for null or empty keys, and after `Dispose()`.
- `void ReleasePreload(string windowId)`: removes the resident entry immediately, cancels its shared acquisition token, and disposes currently held leases synchronously on the main thread. Idempotent, safe on unknown or empty keys, and a no-op after `Dispose()`. All callers still awaiting that preload receive `OperationCanceledException` immediately, even if the provider ignores cancellation.
- `int PreloadedWindowCount`: resident preload slot count (loading plus ready entries), always `<= MaxPreloadedWindows`.

Limits, eviction, and failure rules:

- `UIServiceOptions.MaxPreloadedWindows` defaults to `8` and accepts `0..64` (`Validate()` throws `ArgumentOutOfRangeException` outside this range). `0` disables preloading: `PreloadWindowAsync` throws `InvalidOperationException` without calling the provider.
- `PreloadWindowAsync` throws synchronously for a null or whitespace key (`ArgumentException`), a disposed service (`ObjectDisposedException`), a shutting-down service, off-main-thread calls, no configured provider, an already-canceled caller token (`OperationCanceledException`), or all in-flight slots being full (all `InvalidOperationException` except where noted).
- Eviction is FIFO by resident insertion order. Queries and duplicate preload hits never refresh FIFO position. `ReleasePreload` and eviction free resident slots immediately, but an entry evicted while still loading continues to occupy an in-flight acquisition slot until its provider `Acquire` call exits. Both resident slots and concurrent in-flight acquisitions are capped at `MaxPreloadedWindows`, so rapid preload/release churn cannot start unbounded parallel loads.
- On failure (invalid or mismatched configuration, null prefab asset in a lease, or provider exception), every lease already acquired by that attempt is disposed once on the main thread, the entry is removed immediately, and the failure is thrown to callers. The same key can be preloaded again immediately.
- Leases delivered after release, eviction, cancellation, shutdown, or dispose are disposed once on the main thread and never re-register an entry. `ShutdownAsync` rejects new preloads, releases resident preloads, and drains in-flight preloads with the same `MaxProviderDrainSeconds` rule as window acquisitions (a positive timeout logs a warning and leaves late leases to be disposed on return). `Dispose()` releases ready leases synchronously and is idempotent.

When eviction calls a lease that starts a different preload, the nested request can take the last slot. The outer request then fails with `InvalidOperationException`. Retry when capacity is available.

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.UIFramework.Runtime;

public sealed class WindowWarmupDriver
{
    private readonly IUIService _uiService;

    public WindowWarmupDriver(IUIService uiService)
    {
        _uiService = uiService;
    }

    public UniTask WarmupLobbyAsync(CancellationToken cancellationToken)
    {
        return _uiService.PreloadWindowAsync("Lobby", cancellationToken);
    }

    public void ClearLobbyWarmup()
    {
        _uiService.ReleasePreload("Lobby");
    }
}
```
