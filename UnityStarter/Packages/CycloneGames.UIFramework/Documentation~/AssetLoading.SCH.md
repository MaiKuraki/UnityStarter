# 窗口配置与资源加载

[English](AssetLoading.md) | 简体中文 | [UIFramework](../README.SCH.md)

## 层级与绘制顺序

`UIRoot` 校验根 Canvas、RectTransform、层引用、配置和 LayerID 的唯一性，并拒绝空 ID。场景作者需确保层列表与子物体顺序一致。

绘制顺序由层级摆放和 `Priority` 决定：

- 层顺序等于 `UIRoot` 下子 GameObject 的顺序，`layerList` 与之一致。
- 层 `Canvas` 使用 `overrideSorting = false`、`sortingOrder = 0`、`additionalShaderChannels = None`。每层有一个启用的 `GraphicRaycaster` 和一个 `UILayer`。
- 窗口按 `Priority` 升序排列，数值相同则保留插入顺序。原有背景节点保持在窗口下方。

包内 `Runtime/ScriptableObject/UI/Layer/` 提供 6 份预置 `UILayerConfiguration` 资产（`UILayer_General`、`UILayer_Dialogue`、`UILayer_Menu`、`UILayer_Notification`、`UILayer_FullScreenMovieOverlay`、`UILayer_System`）。可以直接引用，也可以通过 `Assets > Create > CycloneGames > UIFramework > Layer Configuration` 创建项目自己的层配置。

## 窗口配置字段

通过 `Assets > Create > CycloneGames > UIFramework > Window Configuration` 创建 `UIWindowConfiguration` 资产：

- `WindowId`（`windowId`）：非空标识，在所有活跃会话中唯一。
- `Source`（`PrefabSource`）：`PrefabReference`、`PathLocation` 或 `AssetReference`。
- `WindowPrefab`（`windowPrefab`）：`Source` 为 `PrefabReference` 时使用的序列化引用，指向 Prefab 根节点上的 `UIWindow` 组件；该 Prefab 根节点必须挂有窗口组件。
- `PrefabLocation`（`prefabLocation`）：`Source` 为 `PathLocation` 时传给 Provider 的位置字符串。
- `PrefabAssetReference`（`prefabAssetRef`）：`Source` 为 `AssetReference` 时使用的 `UIAssetReference`。`Location` 是运行期地址，`EditorGuid` 仅供编辑器追踪资源，不能作为运行期地址使用。
- `Layer`（`layer`）：目标 `UILayerConfiguration`，且该资产也被 `UIRoot` 下某个 `UILayer` 引用。
- `Priority`（`priority`）：层内的兄弟插入优先级。
- `IsSceneBound`（`isSceneBound`）：拥有窗口的活跃场景切换时是否关闭窗口（默认 `false`）。
- `CanvasIsolationPolicy`（`SubCanvasPolicy`）：`InheritLayerCanvas`（默认）或 `IsolatedCanvas`。隔离 Canvas 会额外创建 `Canvas` 与 `GraphicRaycaster`，只在实测合批或布局收益值得付出这笔开销时使用。
- `CullWhenHidden`（`cullWhenHidden`）：`false`（默认）时 `SetVisible(false)` 只改 `CanvasGroup`；设为 `true` 时还会停用 GameObject，让隐藏窗口退出渲染与事件处理，代价是再次显示时重建布局。

## 资源 Provider、加载上下文与 Lease

`IUIWindowAssetProvider` 定义 `AcquireConfigurationAsync(windowId, context, ct)` 和 `AcquirePrefabAsync(reference, context, ct)`，返回值均为 `UniTask<IUIAssetLease<T>>`。`UIService` 在 Binding 释放和窗口回收之后把每份会话租约 `Dispose()` 一次。内部有缓存或引用计数的 Provider 会在仍有其他租约（包括预热租约）引用时继续保持底层资源加载状态。

`UIAssetLoadContext` 携带两组独立的字符串：`ConfigBucket`/`ConfigTag`/`ConfigOwner` 用于配置查询，`PrefabBucket`/`PrefabTag`/`PrefabOwner` 用于 Prefab 查询，便于两类资源使用不同的加载元数据。单组参数的构造函数会把同一组值同时赋给两组字段。每个字段独立按以下优先级通过 `Merge` 取值：

1. 当前请求上的 `UIOpenOptions.AssetLoadContext`。
2. `UIRoot` 上挂载了 `UIAssetContextProvider` 时的 `UIRoot.AssetContextProvider.LoadContext`（上下文资产通过 `Assets > Create > CycloneGames > UIFramework > UI Asset Context Asset` 创建）。
3. `UIServiceOptions.DefaultAssetLoadContext`。

`Merge` 只对 `null` 回退：字段为 `null` 时继承下一级的值，为 `""` 时表示显式空字符串、覆盖下一级。`HasAnyMetadata` 表示六个字符串中是否至少有一个非空。

使用现成的加载适配器时请参阅 [AssetManagement](Integrations.SCH.md)。自定义加载器实现 `IUIWindowAssetProvider`，每次获取都应返回可独立释放的租约。

## 窗口资源预热

预热在调用 `OpenAsync` 之前先把资源保温在 Provider 缓存中。它不实例化 `UIWindow` GameObject，不改动窗口状态、`OpenerId` 或导航图，也不要求 `UILayer` 已注册。预热条目持有自己独立的 `IUIAssetLease<T>` 租约，`OpenAsync` 始终获取自己的会话租约。预热能否加快开窗取决于 Provider 是否按引用计数共享底层缓存：如果某个 Provider 每次 `Acquire` 都重新加载资源，预热仍能保证无泄漏，但不会产生缓存命中加速。

`IUIService` 和 `UIService` 暴露四个成员：

- `PreloadWindowAsync(string windowId, CancellationToken cancellationToken = default)`：按区分大小写的 `WindowId` 启动或加入同一个共享预热。同键的并发调用共享一次底层获取，`IsPreloaded` 已为 `true` 后再次调用立即完成。传入的 `cancellationToken` 只取消该调用者自己的等待，不影响其他并发加入者。
- `bool IsPreloaded(string windowId)`：无分配查询，仅在所需租约全部获取并处于有效保温状态时返回 `true`。加载中、失败、释放或淘汰后、键为 null 或空字符串、以及 `Dispose()` 之后均返回 `false`。
- `void ReleasePreload(string windowId)`：立即移除驻留条目，取消共享获取令牌，并在主线程同步释放当前持有的租约。重复调用幂等，未知键或空键安全返回，`Dispose()` 后调用无效果。仍在等待该预热的所有调用者会立即收到 `OperationCanceledException`，即使 Provider 忽略取消。
- `int PreloadedWindowCount`：当前驻留预热占用的槽位数（含加载中与已就绪条目），恒 `<= MaxPreloadedWindows`。

上限、淘汰与失败规则：

- `UIServiceOptions.MaxPreloadedWindows` 默认 `8`，取值范围 `0..64`（越界时 `Validate()` 抛 `ArgumentOutOfRangeException`）。设为 `0` 表示禁用预热：`PreloadWindowAsync` 直接抛 `InvalidOperationException`，不调用 Provider。
- `PreloadWindowAsync` 在以下情况同步抛异常：`windowId` 为 null 或空白（`ArgumentException`）、服务已 `Dispose`（`ObjectDisposedException`）、正在停机（`InvalidOperationException`）、非主线程调用（`InvalidOperationException`）、未配置 Provider（`InvalidOperationException`）、调用方 Token 已取消（`OperationCanceledException`）、所有在途预热获取槽位占满（`InvalidOperationException`）。
- 驻留淘汰按条目加入驻留的时间先进先出（FIFO）。查询和重复预热命中不会刷新 FIFO 位置。`ReleasePreload` 和淘汰会立即释放驻留槽位，但仍在加载中的条目在被淘汰后仍占着一个在途获取槽位，直到它的 Provider `Acquire` 真正返回。驻留槽位和并发在途获取都受 `MaxPreloadedWindows` 约束，因此反复“预热后立刻释放”不会刷出无界并发加载。
- 预热失败时（配置无效或 `WindowId` 不匹配、Prefab 租约的 `Asset` 为 null、Provider 抛异常），本次已获取的每个租约都在主线程恰好释放一次，条目立即从驻留集合移除，异常抛给调用者；同键随后可以立即重新预热。
- 在释放、淘汰、取消、停机或 `Dispose` 之后才返回的迟到租约会在主线程释放一次，且绝不会重新注册为驻留条目。`ShutdownAsync` 会拒绝新的预热请求、释放驻留预热，并按与窗口获取相同的 `MaxProviderDrainSeconds` 规则等待在途预热收尾（正数超时会上报一条警告并结束等待，迟到租约在返回时释放）。`Dispose()` 同步释放已就绪租约，可重复调用。

淘汰过程中，租约的释放回调可能启动另一项预热并占用最后一个槽位。此时外层请求抛出 `InvalidOperationException`，可在容量释放后重试。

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
