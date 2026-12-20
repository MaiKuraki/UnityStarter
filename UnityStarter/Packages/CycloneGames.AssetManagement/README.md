# CycloneGames.AssetManagement

English | [简体中文](README.SCH.md)

`CycloneGames.AssetManagement` provides provider-neutral asset packages, caller-owned handles, bounded caching, optional provider integrations, storage preflight, and content-trust verification.

## Features

- `IAssetModule` and `IAssetPackage` composition without a global package lookup.
- Caller-owned asset, multi-asset, raw-file, instance, and scene handles.
- Package-local Active, Probation, Protected, and Detached cache states.
- Resources provider plus opt-in Addressables and YooAsset providers.
- Optional provider maintenance, downloader, catalog query, storage preflight, and scene capabilities.
- Schema-2 content-trust manifests with SHA-256 and signature verification.
- Bounded runtime diagnostics and Editor inspection windows.

Bundle layout, CDN topology, authentication, entitlement, save slots, and platform certification stay in the product.

## Installation and dependencies

| Item | Value |
| --- | --- |
| Package | `com.cyclone-games.asset-management` `1.0.0` |
| Unity | `2022.3` |
| Runtime dependencies | UniTask, Hash, IO, Logging |
| Core assembly | `CycloneGames.AssetManagement.Runtime` |
| Optional assemblies | Addressables, YooAsset, VContainer, Navigathena |

Add the runtime assembly to the composition asmdef. Reference an optional provider assembly only after its package version and `versionDefines` conditions are satisfied.

## Quick start

Runtime context on the Unity main thread:

```csharp
using CycloneGames.AssetManagement;
using UnityEngine;

var module = new ResourcesModule();
IAssetPackage package = await AssetManager.InitializeDefaultPackageAsync(
    module,
    "BaseContent",
    moduleOptions: default,
    packageOptions: default,
    cancellationToken);

using IAssetHandle<Texture2D> icon =
    package.LoadAssetAsync<Texture2D>(
        "UI/Icons/Inventory",
        cancellationToken: cancellationToken);

await icon.Task;
Texture2D texture = icon.Asset;
```

Do not read `icon.Asset` before `icon.Task` succeeds. Dispose every handle before package or module shutdown.

## Core concepts

The composition root owns `IAssetModule` and every `IAssetPackage`. A package owns its provider state and idle cache. Each load returns a caller lease.

Use capability interfaces such as `IMultiAssetLoader`, `IAssetSceneLoader`, `IYooAssetPackageMaintenance`, and `IAddressablesCatalogMaintenance` explicitly.

```csharp
if (package is not IAssetSceneLoader scenes)
{
    throw new NotSupportedException("Scene loading is unavailable.");
}
```

## First workflow

Load a sprite for a UI scope and release it on every path:

```csharp
IAssetHandle<Sprite> handle = package.LoadAssetAsync<Sprite>(
    "UI/Icons/Inventory",
    bucket: "UI.Inventory",
    tag: "UI",
    owner: nameof(InventoryPresenter),
    cancellationToken: cancellationToken);

try
{
    await handle.Task;
    presenter.SetIcon(handle.Asset);
}
catch
{
    handle.Dispose();
    throw;
}
```

The presenter keeps the handle until the icon is no longer used. A bucket clear removes idle entries only, so active leases remain valid.

## Lifecycle and threading

- Unity object access, provider calls, cache mutation, handle disposal, scene operations, and module lifecycle are main-thread affine.
- Cancelling a handle wait does not cancel a shared provider load.
- Dispose failures retain the exact backend ownership edge and should be retried.
- Package retirement drains owned provider tails before completing.
- Serialized `AssetRef<T>` and `SceneRef` values store an explicit runtime location and an Editor GUID. They do not load assets.

## Validation

- `CycloneGames.AssetManagement.Tests.Editor`
- `CycloneGames.AssetManagement.Tests.PlayMode`
- `CycloneGames.AssetManagement.Providers.Addressables.Tests.Editor`
- `CycloneGames.AssetManagement.Providers.YooAsset.Tests.Editor`
- `CycloneGames.AssetManagement.Integrations.Navigathena.Tests.Editor`

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.AssetManagement.Tests.Editor' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/asset-management-editmode'
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform PlayMode -AssemblyName 'CycloneGames.AssetManagement.Tests.PlayMode' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/asset-management-playmode'
```

## Deep references

- [Runtime reference](Documentation~/RuntimeReference.md)
- [Providers and integrations](Documentation~/Providers.md)
- [Memory, ownership, and lifetime](Documentation~/MemoryAndLifetime.md)
- [Content operations](Documentation~/ContentOperations.md)
- [完整中文 Runtime 参考](Documentation~/RuntimeReference.SCH.md)
