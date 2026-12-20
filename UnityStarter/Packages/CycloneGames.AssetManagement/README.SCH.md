# CycloneGames.AssetManagement

[English](README.md) | 简体中文

`CycloneGames.AssetManagement` 提供与 provider 解耦的 asset package、调用方持有的 handle、有界缓存、可选 provider integration、存储预检和内容信任校验。

## 特性

- 通过 `IAssetModule` 与 `IAssetPackage` 显式组合，不从全局状态查找 package。
- Asset、multi-asset、raw-file、instance 与 scene handle 由调用方持有。
- Package 本地缓存包含 Active、Probation、Protected 与 Detached 状态。
- 内置 Resources provider，并提供按需启用的 Addressables 与 YooAsset provider。
- 可选 provider maintenance、downloader、catalog query、storage preflight 与 scene 能力。
- Schema-2 content-trust manifest，支持 SHA-256 与签名校验。
- 有界运行时诊断与 Editor 检查窗口。

Bundle 布局、CDN 拓扑、认证、授权、存档槽位和平台认证由产品负责。

## 安装与依赖

| 项目 | 值 |
| --- | --- |
| Package | `com.cyclone-games.asset-management` `1.0.0` |
| Unity | `2022.3` |
| Runtime 依赖 | UniTask、Hash、IO、Logging |
| Core assembly | `CycloneGames.AssetManagement.Runtime` |
| 可选 assembly | Addressables、YooAsset、VContainer、Navigathena |

在 composition asmdef 中引用 runtime assembly。可选 provider 的 package 版本与 `versionDefines` 条件成立后，再显式引用相应 assembly。

## 快速开始

在 Unity 主线程运行：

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

`icon.Task` 成功前不要读取 `icon.Asset`。Package 或 module 关闭前必须 Dispose 每个 handle。

## 核心概念

Composition root 持有 `IAssetModule` 与每个 `IAssetPackage`。Package 持有 provider 状态与 idle cache，每次 load 返回一个调用方 lease。

需要扩展能力时显式检查 `IMultiAssetLoader`、`IAssetSceneLoader`、`IYooAssetPackageMaintenance`、`IAddressablesCatalogMaintenance` 等接口。

```csharp
if (package is not IAssetSceneLoader scenes)
{
    throw new NotSupportedException("Scene loading is unavailable.");
}
```

## 第一个工作流

为 UI scope 加载一张 Sprite，并在每条路径上释放：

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

Presenter 在图标使用期间保留 handle。Bucket clear 只移除 idle entry，不会使 active lease 失效。

## 生命周期与线程

- Unity object 访问、provider 调用、缓存修改、handle Dispose、scene 操作与 module 生命周期必须在 Unity 主线程执行。
- 取消 handle 等待不会取消共享 provider load。
- Dispose 失败时保留原后端所有权关系，应继续重试。
- Package 退役时要等自有 provider 尾任务排空后才完成。
- 序列化 `AssetRef<T>` 与 `SceneRef` 保存显式 runtime location 和 Editor GUID，不负责加载资产。

## 验证

- `CycloneGames.AssetManagement.Tests.Editor`
- `CycloneGames.AssetManagement.Tests.PlayMode`
- `CycloneGames.AssetManagement.Providers.Addressables.Tests.Editor`
- `CycloneGames.AssetManagement.Providers.YooAsset.Tests.Editor`
- `CycloneGames.AssetManagement.Integrations.Navigathena.Tests.Editor`

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.AssetManagement.Tests.Editor' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/asset-management-editmode'
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform PlayMode -AssemblyName 'CycloneGames.AssetManagement.Tests.PlayMode' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/asset-management-playmode'
```

## 深层参考

- [完整中文 Runtime 参考](Documentation~/RuntimeReference.SCH.md)
- [Provider 与集成](Documentation~/Providers.SCH.md)
- [内存、所有权与生命周期](Documentation~/MemoryAndLifetime.SCH.md)
- [内容操作](Documentation~/ContentOperations.SCH.md)
- [Runtime reference](Documentation~/RuntimeReference.md)
