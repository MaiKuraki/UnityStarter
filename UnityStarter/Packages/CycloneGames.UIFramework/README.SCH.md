# CycloneGames.UIFramework

[English](README.md) | 简体中文

CycloneGames.UIFramework 为 Unity 项目提供 UGUI 窗口生命周期管理。一个限定在主线程的 `UIService` 持有全部窗口会话：校验配置、通过注入的资源 Provider 加载 Prefab、执行可取消的打开与关闭过渡、挂载 MVP Presenter 与 DI Scope 等可选 Binder、维护导航历史，并在关闭、回滚或停机时释放会话持有的全部资源。

该框架面向需要显式组装与可预测生命周期的项目：不通过反射发现窗口，不保留全局单例，也不绑定特定的资源后端、DI 容器或动画库。

## 特性

- **单一窗口权威**：`UIService` 在 Unity 主线程完成受管窗口的创建、打开、过渡、关闭与销毁；会话基于 `UniTask`，每个 await 点都支持取消。
- **Provider 驱动加载**：可用 `UIWindowConfiguration` 直接开窗，也可通过任意 `IUIWindowAssetProvider` 以稳定窗口 ID 开窗；Lease 归会话所有，且只释放一次。
- **事务式扩展点**：`IUIWindowBinder` 与 `IAsyncUIWindowBinding` 按窗口挂载 Presenter、DI Scope、埋点等能力，任一步失败都会回滚整次开窗事务。
- **因果导航**：`UINavigationService` 维护活跃窗口图，记录 Opener、子窗口关闭策略，并支持双窗口协同过渡。
- **可插拔呈现**：每屏可绑定 `UIPresentationProfile`，选择已注册的呈现后端，用于内嵌 3D 舞台、整屏合成、相机栈路由或项目自定义渲染；默认路径保持 Screen Space - Overlay。
- **可选集成**：AssetManagement、VContainer、DOTween、LitMotion、PrimeTween 以及 URP 14+ 集成仅在安装对应包时参与编译。

## 环境要求与安装

包 ID 为 `com.cyclone-games.ui-framework`，最低 Unity 版本为 `2022.3`。

`package.json` 声明的依赖：

- `com.cysharp.unitask` `2.5.11`
- `com.cyclone-games.io` `1.0.0`
- `com.cyclone-games.logging` `1.0.0`
- `com.unity.ugui` `1.0.0`

可通过 registry、Git URL、本地或嵌入式包方式把本包加入 `Packages/manifest.json`，并在使用对应能力的 asmdef 中显式引用程序集。

### 程序集

| 程序集 | 职责 | 启用方式 |
| --- | --- | --- |
| `CycloneGames.UIFramework.Runtime` | 核心窗口运行时、导航、MVP 与呈现核心 | 始终引用 |
| `CycloneGames.UIFramework.Editor` | 编辑器创作工具、Inspector、模板与诊断 | 仅 Editor |
| `CycloneGames.UIFramework.Presentation.Contracts` | AOT 安全呈现契约、键、值与失败类型 | 显式引用 |
| `CycloneGames.UIFramework.Presentation` | 呈现工厂、注册表、RenderTexture 舞台后端与内嵌 3D 组件 | 显式引用 |
| `CycloneGames.UIFramework.Presentation.UniversalRenderPipeline` | 可选 URP 整屏合成宿主与相机栈路由后端 | `autoReferenced: false`；由 URP `14.0.0` 的 `CYCLONEGAMES_URP_14_OR_NEWER` 门控 |
| `CycloneGames.UIFramework.Runtime.Integrations.AssetManagement` | 把 `CycloneGames.AssetManagement` 句柄适配为窗口 Lease | `autoReferenced: false`；由 `com.cyclone-games.asset-management` `[1.0.0,2.0.0)` 的 `CYCLONEGAMES_HAS_ASSETMANAGEMENT` 门控 |
| `CycloneGames.UIFramework.Runtime.Integrations.VContainer` | 通过 VContainer Scope 为窗口注入依赖 | 安装 `jp.hadashikick.vcontainer` 后启用 |
| `CycloneGames.UIFramework.Runtime.Integrations.DOTween` | DOTween 过渡驱动 | 安装 `com.demigiant.dotween` 后启用 |
| `CycloneGames.UIFramework.Runtime.Integrations.LitMotion` | LitMotion 过渡驱动 | 安装 `com.annulusgames.lit-motion` 后启用 |
| `CycloneGames.UIFramework.Runtime.Integrations.PrimeTween` | PrimeTween 过渡驱动 | 安装 `com.kyrylokuzyk.primetween` 后启用 |

可选集成的激活符号由 asmdef 的 `versionDefines` 与 `defineConstraints` 派生，不要在 Player Settings 手工定义。设置了 `autoReferenced: false` 的程序集需要宿主 Composition asmdef 显式引用，并且宿主 asmdef 要重复相同的 `versionDefines` 规则，因为版本派生的符号不会跨程序集传播。

本地化绑定由独立的可选包 `CycloneGames.UIFramework.Localization` 提供，本包无需该包即可编译。

Runtime、Editor 与样例诊断共用 `CycloneGames.UIFramework` 日志分类，底层依赖 `CycloneGames.Logging.Core`。宿主未安装日志 Writer 时，`NullLogWriter` 会丢弃记录；Writer 的安装与生命周期由宿主负责。

TextMeshPro 处理为可选能力，能力符号与文本后端注册表见 [TextMeshPro 支持](Documentation~/TextMeshPro.SCH.md)。

## 快速开始

最小场景需要一个带至少一个 `UILayer` 的 `UIRoot`、一个 `UIWindowConfiguration`，以及创建 `UIService` 的 Composition Root。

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

当配置使用直接 Prefab 引用时，直接打开配置不需要资源 Provider。按窗口 ID 通过 Provider 加载时必须提供 `IUIWindowAssetProvider`；示例包中的 `DelegatedUIWindowAssetProvider` 演示了如何用宿主提供的两个委托构造 Provider。

## 核心概念

### 所有权与生命周期

| 对象 | 创建方 | 所有者 | 释放方 |
| --- | --- | --- | --- |
| `UIRoot`、层、配置资产 | 场景或应用创作 | 场景或应用 | 场景或应用策略 |
| `UIService` | Composition Root 或可选 `UIManager` | Composition Root | `ShutdownAsync` 或 `Dispose` |
| `IUIWindowAssetProvider` | Composition Root | Composition Root | 应用策略 |
| `IUIWindowBinder` | Composition Root | Composition Root | 应用策略；仅在无活跃会话时可变更 |
| `IUIWindowBinding` | Binder 在开窗时创建 | 窗口会话 | 清理阶段按创建的逆序释放 |
| 窗口 GameObject 与资源 Lease | `UIService` | 窗口会话 | 关闭、回滚或停机 |
| Presenter | `UIPresenterBinder` 策略 | 注册的释放委托 | Binding 销毁 |

`UIManager` 是可选的 `MonoBehaviour` 宿主，用序列化容量和 `UIRoot` 创建 `UIService`。已有 Composition Root 的项目可以直接构造 `UIService`。

### 窗口生命周期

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

`UIWindowState` 是受管窗口的唯一权威状态。`UIWindow` 校验局部状态转换，`UIService` 负责完整流程、取消、回滚与清理。

开窗流程按以下顺序执行：

1. 预留窗口 ID 并校验容量。
2. 获取配置与 Prefab Lease。
3. 实例化窗口 Prefab 并创建 Binding。
4. 触发 `OnStartOpen`，调用 `UIWindow.OnOpening`，按配置播放打开过渡。
5. 提交 `Open`，调用 `UIWindow.OnOpened`，触发 `OnFinishedOpen`。

任一步失败都会回滚整个会话：按逆序释放 Binding、销毁窗口对象、释放 Lease 并记录失败。关闭流程与之对称。若关闭回调或过渡抛出异常，Service 会把状态强制置为 `Closed`，发布 `OnFinishedClose`，继续清理，并汇总上报异常。

`IsSceneBound` 在请求被接受时记录当前活跃场景句柄。窗口提交打开后，如果活跃场景切换到不同句柄，该窗口会自动关闭。

### 打开、关闭与停机

- `OpenAsync(string windowId, ...)` 需要 `IUIWindowAssetProvider`。同一窗口 ID 的并发打开只有在配置引用以及全部 `UIOpenOptions` 值完全一致时才合并到同一次完成。
- `OpenAsync(UIWindowConfiguration configuration, ...)` 直接用传入配置开窗；配置使用非直接 Prefab 来源时仍需 Provider。
- 达到 `MaxActiveWindows` 时会在创建新会话前失败；`MaxInstantiatesPerFrame` 将实例化分摊到后续帧。
- `CloseAsync` 在关闭进行中是幂等的，未知或空 ID 返回 `false`。调用方取消只停止等待，权威关闭流程继续完成。
- 启用导航时，`ChildClosePolicy` 决定后代窗口的归属：`Reparent` 把子窗口接到被移除窗口的活跃 Opener，`Cascade` 关闭整棵子树，`Detach` 让子窗口保留为根节点。
- `ShutdownAsync(Immediate)` 取消打开操作、销毁受管窗口、释放 Binding 与 Lease、清空导航，并等待已在途的 Provider 获取结束。`ShutdownAsync(Animated)` 先按逆序通过各窗口的过渡驱动关闭会话，再释放资源。
- `Dispose()` 是同步的紧急释放路径，只能在拥有它的主线程调用。Composition Root 应使用在停机期间仍然有效的 Token 等待 `ShutdownAsync`。

### 层与绘制顺序

`UIRoot` 初始化时校验根 `Canvas` 存在且带 `RectTransform`、每个 `UILayer` 已赋值、每个层引用非空 `LayerID` 的唯一 `UILayerConfiguration`，并且所有层 ID 互不重复。`UIWindowConfiguration.Layer` 引用与目标层相同的资产。

绘制顺序只由三个来源决定：Prefab 层级、`UIRoot.layerList` 与窗口 `Priority`：

- 层顺序等于 `UIRoot` 的子物体顺序，`UIRoot.layerList` 必须与层级顺序一致。
- 层 Canvas 保持 `overrideSorting = false`、`sortingOrder = 0`、`additionalShaderChannels = None`。
- 每个层只有一个启用的 `GraphicRaycaster` 和一个 `UILayer`。
- `Priority` 只决定同一层内兄弟窗口的顺序；同优先级保持插入顺序。

默认模板使用语义化层 ID：`General`、`Dialogue`、`Menu`、`Notification`、`FullScreenMovieOverlay` 与 `System`。新增层可通过 `Create UILayer` 上下文菜单完成，或把子 Canvas 插入目标位置并同步 `layerList`。

### 窗口配置字段

| 字段 | 说明 |
| --- | --- |
| `WindowId` | 稳定且非空的标识；在活跃会话中唯一 |
| `Source` | `PrefabReference`、`PathLocation` 或 `AssetReference` |
| `WindowPrefab` | 直接引用来源使用的 Prefab |
| `PrefabLocation` | `PathLocation` 使用的 Provider 位置 |
| `PrefabAssetReference` | Provider 中立的运行期位置与编辑器跟踪信息 |
| `Layer` | 目标层配置 |
| `Priority` | 层内兄弟顺序 |
| `IsSceneBound` | 活跃场景变化时关闭 |
| `CanvasIsolationPolicy` | 继承层 Canvas 或创建隔离子 Canvas |
| `CullWhenHidden` | 隐藏时停用 GameObject，停止渲染与事件处理 |

Prefab 根节点必须包含派生自 `UIWindow` 的组件。`UIAssetReference.Location` 是运行期契约；`EditorGuid` 只是编辑器辅助信息，不能作为 Player 地址使用。

`CullWhenHidden` 在保留渲染与重建布局之间取舍。默认值 `false` 只关闭 `CanvasGroup`，窗口仍参与渲染，但再次显示不会重建布局；设为 `true` 时还会停用 GameObject，使长期隐藏的重型窗口完全退出合批与事件处理，再次显示时需要重建布局。

### 资源加载与 Lease

`IUIWindowAssetProvider` 返回配置与 Prefab 的 Lease。每个 `IAssetLease<T>` 都由窗口会话在 Binding 清理和窗口销毁后释放一次。Provider 可以在底层共享缓存资源，调用方只释放自己的 Lease。

`UIAssetLoadContext` 携带可选的 `Bucket`、`Tag` 与 `Owner` 元数据。每个非空字段按以下顺序合并：

1. 本次打开的 `UIOpenOptions.AssetLoadContext`。
2. `UIRoot` 上的 `UIAssetContextProvider`。
3. `UIServiceOptions.DefaultAssetLoadContext`。

空字符串表示显式值；传 `null` 才会继承下一级回退。

可选的 `AssetManagementUIWindowAssetProvider` 接收宿主持有的 `IAssetPackage` 与 `IAssetPathBuilder`。使用其他资源系统的项目可直接实现 `IUIWindowAssetProvider`，或以 `DelegatedUIWindowAssetProvider` 为参考。

### 扩展点

按职责选择最小的扩展点：

- 覆写 `UIWindow` 的保护钩子，处理窗口本地的同步视图行为。
- 实现 `IUIWindowBinding`，管理需要释放的窗口级资源。
- 实现 `IAsyncUIWindowBinding`，在提交前后执行有序、可取消的异步工作。
- 实现 `IUIWindowTransitionDriver` 处理单窗口动画，实现 `IUITransitionCoordinator` 处理双窗口导航过渡。

`UIWindowBindingContext` 提供 `OpenerId`、`OpenContext` 与会话的 `LifetimeToken`。该 Token 在关闭回调期间有效，并在 Binding 释放前取消。每个成功 Binding 依次接收 `SetUIService`、`SetView`、`OnViewBound`、`OnViewOpening`、`OnViewOpened`、`OnViewClosing`、`OnViewClosed`，最后执行释放委托。打开失败时，已创建的 Binding 会在回滚阶段执行释放委托。

### MVP Presenter

`UIPresenterBinder` 在实例上维护显式注册，应在开窗前完成注册。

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

需要调用方数据参与 `OnViewOpening` 时使用 `RegisterContextual`：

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

`OpenContext` 是调用方持有的内存对象，应由业务边界校验其类型与内容。

### 依赖注入

项目可以实现自定义 `IUIWindowBinder` 把任意容器接入窗口。可选的 VContainer 适配器为每个窗口建立一个显式 Scope：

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

Binder 按传入顺序执行。第一个失败的 Binder 会中止开窗事务，并按逆序释放已创建的 Binding。

### 导航

在 `UIServiceOptions` 中指定 `UINavigationService` 即可启用导航。图只保存活跃窗口。Opener 必须已经活跃，不能与子窗口 ID 相同，并决定返回路径。Context 是内存对象引用，节点离开图时释放。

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

查询结果写入调用方缓冲区：

```csharp
var history = new List<UINavigationEntry>(16);
ui.NavigationService.CopyHistory(history);
```

`NavigateAsync` 先打开或解析进入窗口，再由一个 `IUITransitionCoordinator` 同时驱动两个窗口，最后关闭离开窗口。每个 `UIService` 同时只能运行一次协同导航，重叠调用会立即失败。进入窗口自身的打开过渡会被抑制。内置协调器为 `CrossFadeTransitionCoordinator` 与 `SlideTransitionCoordinator`，均使用非缩放时间；`SlideTransitionCoordinator` 在 `NavigationDirection.Replace` 时退化为淡入淡出。

### 过渡

`IUIWindowTransitionDriver` 驱动单个窗口的打开或关闭动画；`IUITransitionCoordinator` 驱动导航中的窗口对。可通过 `UIServiceOptions` 设置默认驱动，也可在单次打开时覆盖。只有其他系统负责完整动画时才使用 `suppressWindowTransition: true`。

DOTween、LitMotion 与 PrimeTween 集成提供淡入淡出、缩放、滑动与组合配置的驱动。它们通过 `CanvasGroup` 播放动画；窗口缺少该组件时，`UIWindowTransitionUtility.GetOrAddCanvasGroup` 会在运行时添加，并与窗口对象一同销毁。

所有内置过渡遵循同一取消约定：传入已取消的 Token 时抛出 `OperationCanceledException`；无论完成还是取消，都会把离开与进入窗口的 `interactable`、`blocksRaycasts` 恢复为过渡前快照，避免输入保持阻塞。

### Canvas 与输入建议

- 在根 Canvas 上配置 `CanvasScaler`，匹配产品的参考分辨率与适配策略。
- 多数窗口使用 `InheritLayerCanvas`；只有性能分析表明有收益时才使用 `IsolatedCanvas`，因为每个隔离 Canvas 都会增加画布与射线检测器。
- 需要控制可见性或使用内置过渡的窗口应带 `CanvasGroup`。
- 不要把层顺序编码进对象名或数字槽位，层顺序直接来自层级结构。

## 呈现模块

需要内嵌 3D 表面、整屏合成或自定义渲染后端的窗口或界面可绑定可选的 `UIPresentationProfile`。Profile 选择后端键、声明必需与可选的 Capability 键，并引用后端配置资产。`UIPresentationSurfaceFactory` 依次校验请求与 Profile、查找显式注册的后端、协商 Capability、校验配置、创建 Surface 并激活。任何失败都会闭合处理，不残留半初始化的相机、RenderTarget、池槽位或 Lease。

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

`Runtime/Presentation/` 下的模块：

- `Contracts`：开放键类型、参数值、类型化结果与失败、最小 `IUIPresentationSurface`、可选能力接口、Provider Lease 与指针事件。该程序集不依赖 URP、资源后端、输入系统或 Editor。
- `Core`：后端注册表、Surface 工厂、Profile 校验与共享值类型。
- `Backends/RenderTextureStage`：默认 RenderTexture 舞台后端、`UI3DStageHost` 与有界 `UI3DStagePool`。
- `Backends/Composition`：共享整屏合成后端与配置基类。
- `Components/Embedded3D`：`UIEmbedded3DPanel` 及其 UGUI 指针桥接。
- `Integrations/UniversalRenderPipeline`：可选 `URPCompositionHost` 与相机栈路由后端、路由器和配置，仅使用 URP 14+ 公开 API。

Profile 按屏显式启用。普通窗口保持空 Profile，沿用默认 Overlay 层级与 RenderTexture 舞台路径。共享契约只暴露能力键，后端私有设置留在各自配置资产中。

`UIPresentationCompositionConfig.ResourceBindingId` 是 Provider 中立的绑定选择器，经 `UIPresentationResourceRequest.BindingId` 传递，不是 Unity 资产引用或 GUID。空值选择 Provider 的默认绑定；自定义资源 Provider 为非空 ID 定义映射，并由 Composition Root 注入。

示例包提供三个渐进示例：Overlay 经典窗口、自带 Capability 键与 Provider 的第三方舞台预览后端，以及可选的 URP 合成与相机栈路由演示。详见 [CycloneGames.UIFramework.Sample](../CycloneGames.UIFramework.Sample/README.SCH.md)。

## 编辑器工具

### 模板与窗口创作

模板位于 `Editor/Templates/UI/`，仅存在于 Editor，项目资产不能直接引用包模板。应把模板复制到 `Assets/`，或让 UIWindow Creator 解包为项目自有 Prefab。

通过 `Tools > CycloneGames > UI Framework > UIWindow Creator` 生成 Window 脚本、Prefab、配置与可选 MVP 文件。写入前，Creator 会校验输出目录、所选模板、层配置、稳定窗口 ID、来源模式，以及每个生成脚本目录解析到的程序集是否可引用 `CycloneGames.UIFramework.Runtime`。写入使用临时文件与 create-new move，Prefab 与配置最后通过 `AssetDatabase.MoveAsset` 提交。Pending Binding 使用存放在 `UserSettings/` 的有界 Journal，可跨域重载恢复。

模板引用守卫会在资产导入时检测对包模板的直接引用，提供 `Tools/CycloneGames/UI Framework/Validate Prefab Template References` 菜单、命令行校验入口，并在 Player 构建前中止违规引用。

也可以手工创建资产：`Assets > Create > CycloneGames > UIFramework > Window Configuration`、`Layer Configuration` 与 `UI Asset Context Asset`。在 `UIRoot` 组件标题右键选择 `Create UILayer`，可创建带 `RectTransform`、`Canvas`、`GraphicRaycaster` 与 `UILayer` 的子层 Canvas。

### 呈现 Inspector

`InspectorUiUtility` 为 UIFramework 与 Presentation Inspector 提供共享 IMGUI 绘制能力，包括语义化折叠徽标、嵌套折叠区、紧凑数组编辑、状态行与提示条。Presentation Inspector 基于这些原语和受保护扩展钩子组织界面，项目或示例 Inspector 无需复制基础段落即可追加字段。

### 诊断

`UIService.GetPerformanceStats()` 返回活跃会话、生命周期阶段、场景绑定窗口、Binder、隔离 Canvas、层以及配置上限的计数。`CopyActiveWindows` 与 `CopyLayerRuntimeStats` 把结果写入调用方缓冲区。

`Tools > CycloneGames > UI Framework > Runtime Monitor` 显示所选 `UIManager` 的有界快照。Performance Auditor 扫描项目并给出布局权威、射线检测器、材质、贴图、Mask 与 Canvas 边界等排查候选项，不会修改资产。

## 性能与内存

### 容量选项

| 选项 | 默认值 | 含义 |
| --- | ---: | --- |
| `InitialWindowCapacity` | 16 | 会话集合的初始容量 |
| `MaxActiveWindows` | 64 | 预留、打开中、已打开与关闭中会话的总上限 |
| `MaxInstantiatesPerFrame` | 2 | 每帧实例化预算，超额工作延后到后续帧 |

按实测并发 UI 需求设置容量。较大的初始容量会用更多常驻内存换取更少的扩容分配；上限是稳定性边界，不是目标占用值。

打开与关闭是生命周期操作，不是零分配循环。一个会话可能分配状态对象、取消与完成源、Lease、窗口实例与 Binding 数组。Provider 加载路径会为每次资源获取分配一个短生命周期完成源，用于在停机时确认没有在途的 Provider 调用。

Service 没有逐帧轮询循环，运行期工作只发生在显式操作、活跃过渡、Provider 等待与场景切换清理期间。需要重复查询时，复用并预留 `List<T>` 缓冲区容量，配合 `CopyActiveWindows`、`CopyLayerRuntimeStats` 与导航的 `Copy*` 方法使用。

Service 不保留已关闭窗口的池或缓存。只有性能分析确认实例化开销显著，并且产品明确了容量、重置、耗尽、陈旧引用、场景与停机策略后，才应引入池化。

## 线程与 AOT

`UIService` 记录创建它的 Unity 线程，并拒绝其他线程访问。Binder、Presenter、生命周期回调、过渡、层级修改与 Lease 使用都必须在该线程执行。资源 Provider 可以在自己的策略下用后台线程执行 I/O 或解压，但 Unity 对象在参与校验与实例化前必须切回主线程。不要围绕 Unity 对象访问加锁。

核心使用显式注册，不依赖反射发现、运行时代码生成或仅 JIT 可用的委托，可在 IL2CPP 与 AOT 构建下工作。第三方容器或资源后端仍可能需要自己的生成注册或 `link.xml`，应在代表性 Player 构建中验证裁剪结果。

## 故障排查

| 现象 | 可能原因 | 处理方式 |
| --- | --- | --- |
| `WindowId` 校验失败 | `WindowId` 为空 | 在配置资产中填写稳定 ID |
| 提示 `Opening by id requires an IUIWindowAssetProvider` | 未提供 Provider | 为 `UIService` 注入 Provider，或改用直接配置开窗 |
| 配置校验不完整 | 缺少来源字段、位置或层 | 按 `Source` 填好对应字段与 `Layer`，确认 `LayerID` 可解析 |
| 层未注册 | 没有 `UILayer` 绑定该配置 | 把每个层配置资产绑定到 `UIRoot` 上唯一的 `UILayer` |
| Prefab 被拒绝 | 根节点缺少 `UIWindow` 组件 | 在 Prefab 根节点添加派生窗口组件 |
| 达到容量后打开失败 | 活跃会话达到 `MaxActiveWindows` | 关闭闲置会话，或按实测提高上限 |
| Binder 注册被拒绝 | 当前仍有活跃会话 | 关闭全部窗口后再变更 Binder |
| 导航注册失败 | Opener 不活跃、缺失、指向自身或子 ID 重复 | 使用活跃 Opener 与唯一子窗口 ID |
| 协同导航立即失败 | 已有 `NavigateAsync` 在执行 | 在业务层串行化导航调用 |
| 工作线程调用抛异常 | 跨线程访问 | 把调用切回 Unity 主线程 |
| 关闭后资源仍被占用 | Provider 共享或缓存策略 | 检查 Provider 共享策略与 Lease 释放记录 |
| 过渡结束后输入仍被阻塞 | 自定义过渡未恢复状态 | 在 `finally` 中恢复 `CanvasGroup` 相关标志 |

## 测试

包测试分为 EditMode 与 PlayMode 程序集。可在 Unity Test Runner 中运行，也可使用 Unity 2022.3 命令行：

```text
<UnityEditor> -batchmode -nographics -projectPath <project-root> -runTests -testPlatform EditMode -testFilter CycloneGames.UIFramework.Tests.Editor -testResults <result-path> -quit
```

示例包提供场景、脚本与 EditMode 测试，覆盖窗口组装、资源委托、舞台预览后端以及可选 URP 集成。

## API 概览

| 类型或成员 | 用途 |
| --- | --- |
| `UIService` | 主线程窗口会话权威 |
| `UIServiceOptions` | 容量、实例化预算、默认加载上下文与过渡、导航服务 |
| `UIOpenOptions` | Opener、Context、场景绑定覆盖、单次加载上下文与过渡、过渡抑制 |
| `UIShutdownMode` | `Immediate` 或 `Animated` 停机 |
| `UIWindow`、`UIWindowState`、`UIWindowConfiguration` | 窗口行为、状态与配置资产 |
| `UIRoot`、`UILayer`、`UILayerConfiguration` | 层级、绘制顺序与层路由 |
| `IUIWindowAssetProvider`、`IAssetLease<T>`、`UIAssetReference`、`UIAssetLoadContext` | Provider 中立加载与 Lease |
| `IUIWindowBinder`、`IUIWindowBinding`、`IAsyncUIWindowBinding`、`UIWindowBindingContext` | 事务式窗口扩展 |
| `UIPresenterBinder`、`UIPresenter<TView>` | 显式 MVP Presenter 绑定 |
| `UINavigationService`、`IUINavigationService`、`UINavigationEntry` | 活跃窗口图与返回导航 |
| `IUIWindowTransitionDriver`、`IUITransitionCoordinator` | 单窗口与导航过渡 |
| `UIPresentationProfile`、`UIPresentationBackendRegistry`、`UIPresentationSurfaceFactory` | 呈现配置、注册与激活 |
| `IUIPresentationBackend`、`IUIPresentationSurface` | 呈现后端与 Surface 契约 |
