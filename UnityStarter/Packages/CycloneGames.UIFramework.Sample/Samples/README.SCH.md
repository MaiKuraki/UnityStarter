# UIFramework 示例

[English](README.md) | 简体中文

示例包提供两个场景，按由浅入深的顺序演示三种用法：

1. `ClassicWindowSample.unity` 搭配 `ClassicWindowSampleBootstrap`：用带直接 Prefab 引用的 `UIWindowConfiguration` 打开一个 Overlay 窗口。
2. 同一场景改用 `ClassicWindowMvpSampleBootstrap`：接入 `UIPresenterBinder` 和 `SampleClassicPresenter`；或者配合 `DelegatedUIWindowAssetProvider` 调用 `UIService.OpenAsync(windowId)` 按 ID 打开窗口。
3. `StagePreviewSample.unity`：用 `UI3DStageConfig`、`UIEmbedded3DPanel`、`UIEmbedded3DInputBridge` 和示例 `UIStage3DOrbitController` 搭建 RenderTexture 3D 舞台预览。

下文的资产路径均相对 Sample 包根目录（`Packages/com.cyclone-games.ui-framework.sample/`）。

## 准备工作

- 安装[依赖](../README.SCH.md#依赖)中列出的包。两个场景都使用 UGUI，无需引用 URP 专用的相机组件。
- 示例脚本编译在 `CycloneGames.UIFramework.Samples`（`autoReferenced: false`，`defineConstraints: ["UNITY_EDITOR"]`）。它们在 Editor 的 Edit Mode 和 Play Mode 中运行，不参与 Player 编译，因此生产用的 Player asmdef 无法引用它们。
- Stage Preview 场景通过 `EventSystem` 和 `StandaloneInputModule` 接收输入。宿主应支持 Input Manager 或 Both，也可提供自己的 UGUI 输入模块。Classic 场景只负责展示窗口，未配置 `EventSystem`。
- 项目场景或 Prefab 不要直接引用主包的编辑器模板（例如 `Editor/Templates/UI/UIFramework_TEMPLATED.prefab`）。Classic 示例使用 `Samples/ClassicWindow/Prefabs/` 下自己的 Prefab。

## Classic 窗口示例

1. 在 Editor 中打开 `Samples/ClassicWindow/Scenes/ClassicWindowSample.unity`。
2. 选中 `Boot` 查看 `ClassicWindowSampleBootstrap`：`uiRoot`（显示名 `UI Root`）指向 `UIFramework` Prefab 实例内 `UIRoot` 对象上的 `UIRoot` 组件，`firstWindowConfiguration`（显示名 `First Window Configuration`）指向 `Samples/ClassicWindow/Config/SampleClassicWindowConfig.asset`。
3. 进入 Play Mode。可以看到 `SampleClassicWindow` 在 `General` 层打开；安装了日志 Writer 时，`UIFrameworkSamplesLog` 会输出 `[UIFrameworkSamples] Opened window 'SampleClassicWindow'.`。

场景与资产中可以重点看这几处：

- `UIFramework` Prefab 实例没有 `UICamera`，在 `UIRoot` 下有 6 个层子物体（`Layer_General`、`Layer_Dialogue`、`Layer_Menu`、`Layer_Notification`、`Layer_FullScreenMovieOverlay`、`Layer_System`）。根 `Canvas` 为 `ScreenSpaceOverlay`（`overrideSorting = false`、`sortingOrder = 0`），`CanvasScaler` 参考分辨率为 `1920 x 1080`、匹配值 `0.5`。
- `SampleClassicWindowConfig.asset` 设置 `windowId = SampleClassicWindow`，`source = PrefabReference`（指向 `Prefabs/SampleClassicWindow.prefab`），`layer` 引用主包预置的 `UILayer_General`（位于主包 `Runtime/ScriptableObject/UI/Layer/`）。直接 Prefab 来源不需要资源 Provider。
- `ClassicWindowSampleBootstrap` 配置 `UIServiceOptions`（`InitialWindowCapacity = 4`、`MaxActiveWindows = 8`、`MaxInstantiatesPerFrame = 1`），用 `uiRoot` 和 `options` 构造 `UIService`（不传 Provider），`await OpenAsync(firstWindowConfiguration, cancellationToken: lifetimeToken)` 后通过 `UniTask.WaitUntilCanceled(lifetimeToken)` 等待销毁。在 `finally` 中它会 `await ShutdownAsync(UIShutdownMode.Immediate, CancellationToken.None)`，并在服务尚未 `Dispose` 时调用 `Dispose()`。

### MVP 变体

1. 在 `Boot` 上移除 `ClassicWindowSampleBootstrap`，挂上 `ClassicWindowMvpSampleBootstrap`。
2. 把同一个 `UIRoot` 赋给 `UI Root`，把 `SampleClassicWindowConfig` 赋给 `First Window Configuration`。
3. 进入 Play Mode。`ClassicWindowMvpSampleBootstrap` 会创建 `UIPresenterBinder`（`initialCapacity: 1`），按 `firstWindowConfiguration.WindowId` 注册 `SampleClassicPresenter`，并通过 `binders` 传给 `UIService`。

`SampleClassicWindow` 实现 `ISampleClassicView`，暴露可绑到按钮 `OnClick` 的 `UICmd_PrimaryAction()`。它的 `SetStatus(string)` 把文本写入 `UIFrameworkSamplesLog`，而不是更新场景里的标签，因此 Presenter 的状态提示会出现在日志里。`SampleClassicPresenter` 在 `OnViewOpened` 时调用 `SetStatus("MVP presenter is ready.")`，在 `OnPrimaryAction()` 时调用 `SetStatus("Primary action handled by the presenter.")`，并在 `Dispose()` 中先执行 `View?.SetListener(null)` 再调用 `base.Dispose()`。`SampleClassicWindow.OnDestroy` 也会清空自己的监听器引用。

### 用 Provider 按窗口 ID 加载

按 `windowId` 字符串打开窗口需要传入 `IUIWindowAssetProvider`。`DelegatedUIWindowAssetProvider`（命名空间 `CycloneGames.UIFramework.Samples.ClassicWindow`）把两个宿主委托包装成 Provider。委托类型 `LoadAssetAsync<TAsset>` 的签名为 `(string location, UIAssetLoadContext context, CancellationToken cancellationToken)`，返回 `UniTask<TAsset>`（其中 `TAsset : UnityEngine.Object`）。

将 `SampleClassicWindowConfig.asset` 复制到项目自己的目录，保留 ID `SampleClassicWindow`，将 `Source` 设为 `PathLocation`，将 `PrefabLocation` 设为 `UI/SampleClassicWindow`。禁用原启动脚本，给下面的组件绑定配置副本、`UIRoot` 和 `SampleClassicWindow.prefab` 的根对象。原配置使用直接引用，会跳过 Prefab 加载委托。

在 asmdef 的 `defineConstraints` 中设置 `UNITY_EDITOR`，显式引用 `CycloneGames.UIFramework.Samples`、`CycloneGames.UIFramework.Runtime` 和 `UniTask`。将 `DelegatedProviderDemo` 挂在 `Boot` 上。窗口会保持打开，直到宿主被销毁。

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

改造或参考 `DelegatedUIWindowAssetProvider` 时，了解它的这些行为：

- 获取配置时要求 `windowId` 非空白；获取 Prefab 时要求 `reference.IsValid`（`UIAssetReference.Location` 非空）。两者都会拒绝超过 1024 个字符或含 `'\0'` 的字符串（抛 `ArgumentException`）。
- 两个方法都校验 Unity 主线程（`PlayerLoopHelper.IsMainThread`），并在传入的 Token 已取消时抛出 `OperationCanceledException`。
- 每次 `await` 委托返回后，`AwaitLeaseAsync` 会先 `await UniTask.SwitchToMainThread()` 切回主线程，再次检查取消令牌；若委托返回 `null` 则抛 `InvalidOperationException`，否则包装成 Lease 返回。
- Lease 释放后再读取 `IUIAssetLease<T>.Asset` 会抛 `ObjectDisposedException`。Lease 的 `Dispose()` 只清空会话这一侧的引用（主线程上重复调用安全），底层资源的持有与卸载仍归宿主资源系统负责。

## 3D 舞台预览示例

`StagePreview` 在一个 UGUI Canvas 上直接接好 `UI3DStageConfig`、`UIEmbedded3DPanel` 和 `UIEmbedded3DInputBridge`。面板从 `Activate()` 到 `Release()` 持有自己那份池化 `RenderTexture` 和预算租约。

```mermaid
flowchart LR
    Boot["Boot<br/>StagePreviewSampleController + UI3DStageHost"] --> Panel["StagePreviewPanel<br/>UIEmbedded3DPanel"]
    Host["UI3DStageHost.Pool"] --> Panel
    Cfg["StagePreviewStageConfig.asset<br/>(UI3DStageConfig)"] --> Panel
    Ctrl["StagePreviewSampleController"] --> Bridge["DisplaySurface 上的 UIEmbedded3DInputBridge"]
    Bridge -->|SetPointerHandler| Orbit["UIStage3DOrbitController<br/>(示例 IUIStage3DPointerHandler)"]
    UGUI["UGUI EventSystem"] --> Bridge
    Panel --> RT["池化 RenderTexture"] --> Raw["RawImage DisplaySurface"]
    Orbit -->|Drag 偏航与 Click 射线判断| Model["生成的 StagePreviewVisual 模型"]
```

### 场景结构与序列化绑定

打开 `Samples/StagePreview/Scenes/StagePreviewSample.unity`，主要对象与序列化引用如下：

- `SampleStageCanvas`：根 `Canvas`，`ScreenSpaceOverlay` 模式（`overrideSorting = false`、`sortingOrder = 0`），带 `CanvasScaler` 和 `GraphicRaycaster`（`blockingObjects = None`）。
- `StagePreviewPanel`（`SampleStageCanvas` 的子物体）：同时挂着 `UIEmbedded3DPanel` 和 `UIStage3DOrbitController`。
  - `UIEmbedded3DPanel` 字段：`subCanvas` 指向子节点 `SubCanvas` 的 `Canvas`；`displaySurface` 指向 `DisplaySurface` 的 `RawImage`；`renderCamera` 指向 `StageRoot/DisplayCamera` 的 `Camera`；`stageRoot` 指向 `StageRoot` `Transform`；`renderLayer` 为 `30`；`stageConfig` 指向 `StagePreviewStageConfig.asset`；`keyLight` 指向 `StageRoot/KeyLight` 的 `Light`；`stageHost` 指向 `Boot` 上的 `UI3DStageHost`；`preferredTierIndex` 为 `0`；`stageVolumeBehaviour` 留空。
  - `UIStage3DOrbitController` 字段：`panel` 指向同物体的 `UIEmbedded3DPanel`（留空时 `Awake` 用 `GetComponentInParent<UIEmbedded3DPanel>(true)` 查找）；`target` 在场景里留空（运行时设为生成的模型）；`dragDegreesPerUnit` 为 `180`；`rotateOnClickTarget` 为 `true`；`clickRotationDegrees` 为 `45`。
- `SubCanvas` 配有独立的 `GraphicRaycaster`。子节点 `DisplaySurface` 上的 `RawImage` 开启射线检测，`UIEmbedded3DInputBridge` 将指针事件发送给 `UIStage3DOrbitController`。
  - `StageRoot`：包含 `DisplayCamera`（`Camera`）和 `KeyLight`（`Light`）。
- `EventSystem`：`EventSystem` 搭配 UGUI `StandaloneInputModule`。
- `Boot`：挂有 `UI3DStageHost`（持有本场景共享的 `UI3DStagePool`）和 `StagePreviewSampleController`，控制器的 `panel`、`inputBridge`、`orbitController`、`stageHost` 四个引用都已接好。

进入 Play Mode 前，检查图层和 Culling Mask 设置：

- 示例使用的是数值用户图层索引 `30`。Unity 把 `8..31` 保留给用户图层，所以即使 `Project Settings > Tags and Layers` 第 `30` 格没有填名字，`1 << 30` 也能正常用于 Culling Mask。
- 在你自己的项目里，建议先在 `Project Settings > Tags and Layers` 的空闲用户槽位填一个图层名，再把面板 `renderLayer` 设为该图层（或者保留 `renderLayer = -1`，手动在 `stageRoot` 上设置图层）。同时确保 `DisplayCamera` 的 Culling Mask 包含该图层以便拍入模型，并把它从主场景相机的 Culling Mask 中排除，避免舞台在世界空间里被主相机再画一遍。

### 舞台配置资产

`Samples/StagePreview/Config/StagePreviewStageConfig.asset` 是一份 `UI3DStageConfig`，参数设置如下：

- `stageId = sample.stage3d.preview`（池预算键）。
- `stageModelPrefab` = `Prefabs/StagePreviewVisual.prefab`（两个渲染器共用 `StagePreviewMaterial.mat`，使用 `StagePreviewUnlit.shader`，并带一个 `BoxCollider` 供 `TryRaycastStage` 命中）。
- 相机参数：`fieldOfView = 35`、`nearClipPlane = 0.1`、`farClipPlane = 20`、`clearFlags = SolidColor`、`backgroundColor = (0.05, 0.07, 0.12, 1)`。
- `textureTiers`：`512x288x24`、`768x432x24`、`1024x576x24`（`preferredTierIndex = 0` 选中 `512x288x24`）。
- `antiAliasing = 2`（2x MSAA），`useHdrFormat = false`，`refreshMode = DirtyFrame`，`refreshIntervalFrames = 1`。
- `maxActiveInstances = 1`，`overflowPolicy = Reject`，`idleTextureRetentionPerTier = 1`。

选中该资产即可在自定义 Inspector 中调整档位和预算参数，并查看即时校验反馈和显存估算。

### 运行、交互与控制

1. 打开 `Samples/StagePreview/Scenes/StagePreviewSample.unity` 并进入 Play Mode。
2. `StagePreviewSampleController.Start()` 在 `Application.isPlaying` 为 `true` 时调用 `Activate()`：
   - 若 `panel` 未赋值，记录一条错误日志并返回 `Failed`。
   - 当 `inputBridge` 和 `orbitController` 都已赋值时，调用 `inputBridge.SetPointerHandler(orbitController)`，让指针桥把事件交给示例 Handler。
   - 调用 `panel.Activate()`：校验配置与层级结构，从 `stageHost.Pool` 获取一张 `512x288`、2x MSAA 的 `RenderTexture`，应用空间偏移和 `renderLayer = 30`，绑定 `RawImage.texture` 与 `Camera.targetTexture`，并在 `stageRoot` 下实例化 `StagePreviewVisual.prefab` 作为 `panel.OwnedModelInstance`。
   - 当状态为 `UI3DStageActivationStatus.Active` 且 `orbitController` 非空时，调用 `orbitController.SetTarget(panel.OwnedModelInstance.transform)` 绑定目标。此时 `controller.IsReady`（`panel != null && panel.IsActive`）变为 `true`。
3. 在 `DisplaySurface` 区域内操作：
   - 横向拖拽：`UIStage3DOrbitController` 处理 `Drag` 分支，绕 `target` 局部 Y 轴旋转 `-NormalizedDelta.x * dragDegreesPerUnit`（即 `-NormalizedDelta.x * 180` 度），然后调用 `panel.RequestRedraw()` 让 `DirtyFrame` 舞台补渲一帧。它不处理 `Move`，所以悬停不会转动模型。因为这个示例 Handler 用的是 `NormalizedDelta.x`，转动速度按显示面宽度的比例变化；需要计算真实几何角度的 Handler 应改用 `ScreenDelta`（见主包的 Stage3D 指南）。
   - 点击模型：开启 `rotateOnClickTarget` 时（本场景设为 `true`），`Click` 分支先调用 `panel.TryRaycastStage(pointerEvent.NormalizedPosition, out _)`。只有射线命中 `stageRoot` 子树内非触发器的碰撞体时，才绕局部 Y 轴旋转 `clickRotationDegrees`（`45` 度）并调用 `RequestRedraw()`。当 `isActiveAndEnabled` 为 `false` 或 `target` 为空时，控制器忽略所有事件。
4. 用自己的脚本控制显示状态。下面例子直接调用 `UIEmbedded3DPanel`，只依赖 `CycloneGames.UIFramework.Stage3D`，可以放在普通的生产程序集里：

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

`StagePreviewSampleController` 还暴露了供 UI 按钮或同程序集脚本调用的公开成员（仅 Editor/测试程序集能引用 Sample 程序集）：

- `Activate()` 返回 `UI3DStageActivationStatus`：成功为 `Active`，预算受限时返回 `Rejected` 或 `Queued`，配置、结构或池出错时返回 `Failed`（原因记录在面板的 `LastFailureReason`）。`Release()` 之后可以再次调用它重新激活。
- `Release()` 在 `orbitController` 非空时先调用 `orbitController.SetTarget(null)`，并在 `panel` 非空时调用 `panel.Release()`：面板解绑贴图、按空闲保留上限归还 `RenderTexture`（本配置每档保留 1 张空闲纹理），并销毁自己持有的模型实例。控制器的 `OnDestroy` 会调用 `Release()` 做收尾。
- `SetHostVisible(bool)`、`SetPaused(bool)` 和 `RequestRedraw()` 在 `panel` 非空时直接转发给面板同名方法；`IsReady` 返回 `panel != null && panel.IsActive`。

## 把这一模式用到自己的项目

把下面的做法写进你自己的项目程序集，而不要引用只在 Editor 下编译的 `CycloneGames.UIFramework.Samples`：

1. 在程序集 asmdef 的 `references` 中加入 `CycloneGames.UIFramework.Stage3D`（继承 `UIWindow` 时再加 `CycloneGames.UIFramework.Runtime`）。
2. 创建项目自有的 `UI3DStageConfig` 资产，填写非空 `stageId` 和合适的纹理档位，并在常驻的 `UIRoot` 或应用根节点放一个 `UI3DStageHost`（或在每个面板 `stageHost` 上显式指定）。
3. 搭建带 `GraphicRaycaster` 的嵌套 `subCanvas`、可接收射线的 `RawImage`、`stageRoot` 和子相机 `renderCamera`。绑定面板字段，调用 `panel.TryValidateRig(out detail)` 检查配置。
4. 在 `UIWindow.OnOpened` 调用 `panel.Activate()`，在 `OnClosed` 调用 `panel.Release()`。宿主可见性变化统一用 `panel.SetHostVisible(visible)` 转发，让被遮住的窗口停止渲染而不释放 RT 和预算租约。
5. 在你自己的程序集里实现 `IUIStage3DPointerHandler`（`MonoBehaviour` 或纯 C# 类都可以，例如参考 `UIStage3DOrbitController` 写一个精简的旋转或选中 Handler），通过 `pointerHandler` 或 `SetPointerHandler` 绑定到桥上。拖拽放在 `Drag`、悬停放 `Move` 分开处理，几何角度用 `ScreenDelta`；手工构造 `StagePointerEvent` 时显式传入全部构造参数；在 `DirtyFrame` 模式下改完模型后调用 `RequestRedraw()`。
6. 确认生产场景未引用示例脚本。移除示例包前参阅[与 Player 构建的隔离](../README.SCH.md#与-player-构建的隔离)。
