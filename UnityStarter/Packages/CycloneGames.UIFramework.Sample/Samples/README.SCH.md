# UIFramework 示例

[English](README.md) | 简体中文

示例包提供四组逐层递进的参考设置：

1. 从配置资产直接打开的 Classic Overlay 窗口。
2. 在相同窗口上组合 MVP Presenter 与委托资源 Provider。
3. 仅使用公开呈现契约实现的第三方 3D 舞台后端。
4. 可选的 URP 整屏合成与相机栈路由 Profile。

每个示例拥有自己的场景、Prefab、配置资产与脚本。框架运行时、默认 `UIRoot` Overlay 层级与普通窗口行为保持不变。

## 准备工作

- 使用 Unity 2022.3 或更高版本；URP 示例还需要 URP 14 或更高版本。
- 在加载示例脚本的程序集中显式引用 `CycloneGames.UIFramework.Samples`，该程序集设置了 `autoReferenced: false`。
- 基础示例程序集引用 `CycloneGames.UIFramework.Runtime`、`CycloneGames.UIFramework.Presentation`、`CycloneGames.UIFramework.Presentation.Contracts`、`CycloneGames.Logging.Core`、`UniTask` 与 `UnityEngine.UI`。
- 仅在 URP 14+ 项目中显式引用 `CycloneGames.UIFramework.Samples.URPComposition`。该程序集由 `CYCLONEGAMES_URP_14_OR_NEWER` 门控，不引用基础示例程序集。
- 不要直接引用包内 Editor 模板 `Editor/Templates/UI/UIFramework_TEMPLATED.prefab`。示例场景使用自有副本 `ClassicWindow/Prefabs/SampleUIFramework.prefab`。

## Classic 窗口示例

1. 打开 `Samples/ClassicWindow/Scenes/ClassicWindowSample.unity`。
2. 选择 `Boot`，确认 `UI Root` 引用场景中的 `UIRoot` 组件，`First Window Configuration` 引用 `SampleClassicWindowConfig`。
3. 选择场景相机 `MainCamera`，确认其 URP Camera Stack 为空。`UIFramework` Prefab 实例不含 `UICamera`，UI 以 Screen Space - Overlay 渲染。
4. 进入 Play Mode。

`ClassicWindowSampleBootstrap` 创建 `UIServiceOptions`，使用显式 Root 且不提供资源 Provider 构造 `UIService`，等待 `OpenAsync(firstWindowConfiguration, token)`，等待 `GetCancellationTokenOnDestroy()` 取消，最后等待 `ShutdownAsync(UIShutdownMode.Immediate, CancellationToken.None)`。

### MVP 变体

1. 从 `Boot` 移除 `ClassicWindowSampleBootstrap`，添加 `ClassicWindowMvpSampleBootstrap`。
2. 指定相同的 `UIRoot` 与 `SampleClassicWindowConfig`。
3. 进入 Play Mode。

`ClassicWindowMvpSampleBootstrap` 创建 `UIPresenterBinder`，为 `SampleClassicWindow` 注册 `SampleClassicPresenter`，并把 Binder 传给 `UIService`。`SampleClassicWindow.UICmd_PrimaryAction` 可绑定到 Button 的 `OnClick`；View 通过 `ISampleClassicViewListener` 把命令转发给 Presenter。

### Provider 驱动加载

按窗口 ID 打开窗口时需要提供 `IUIWindowAssetProvider`。`DelegatedUIWindowAssetProvider` 用两个宿主委托构造 Provider，加载与缓存仍由宿主负责：

```csharp
var provider = new DelegatedUIWindowAssetProvider(
    loadConfiguration: (location, context, token) => LoadConfigurationAsync(location, context, token),
    loadPrefab: (location, context, token) => LoadPrefabAsync(location, context, token));

var ui = new UIService(uiRoot, provider, options, binders);
await ui.OpenAsync("SampleClassicWindow", cancellationToken: token);
```

两个委托都在 Unity 主线程执行，响应传入的 Token，并返回非空 Unity 对象。Provider 把返回结果包装为会话持有的 Lease，释放时只清空引用，不销毁共享资产。导航通过 `UIServiceOptions.NavigationService` 配置，Binder 需要在开窗前添加，`ShutdownAsync` 由 Composition Root 负责。

## 3D 舞台预览示例

舞台预览示例说明不修改 `CycloneGames.UIFramework.Presentation*` 程序集也能完成完整的呈现扩展：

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

1. 打开 `Samples/StagePreview/Scenes/StagePreviewSample.unity`。
2. 选择 `Boot`，确认 `Host Root` 引用场景 Canvas 的 `RectTransform`，`Profile` 引用 `StagePreviewProfile.asset`，`Resources` 引用 `StagePreviewResources.asset`，`Content` 引用 `StagePreviewContent.asset`。
3. 进入 Play Mode。控制器注册 `StagePreviewBackend`，通过中立工厂解析 Profile，激活 Surface，并挂载由内容 Provider 获取的视觉对象。
4. 通过控制器公共方法（`RotateVisual`、`SetSpinSpeed`、`SetPaused`、`SetHostVisible`、`RequestRedraw`、`DispatchPointerClick`、`AdvancePreview`、`Shutdown`）或自有 UI 事件驱动示例。

示例与框架扩展点的对应关系：

| 扩展点 | 示例实现 | 无需修改核心的原因 |
| --- | --- | --- |
| 开放键 | `StagePreviewKeys`（`cyclone-games.ui.sample.*`） | 键是不透明规范值，核心只比较键集合 |
| 可继承 Profile | `StagePreviewProfile`（`displayTitle`） | `UIPresentationProfile` 可继承，`Validate()` 为虚方法 |
| 后端配置 | `StagePreviewConfig`（`spinSpeedDegreesPerSecond`、`backgroundColor`、`fieldOfView`） | 继承 `UIPresentationCompositionConfig`，校验自身字段并发布参数键 |
| 第三方后端 | `StagePreviewBackend`、`StagePreviewSurface` | 实现 `IUIPresentationBackend` 与可选 Surface 接口并显式注册 |
| 自定义能力 | `stage-preview`、`spin-control` 键，`IStagePreviewControlSurface` | 可选接口按能力键协商，调用方先检查 `Capabilities` 再转换 |
| 资源 Provider | `StagePreviewResourceProvider` | 把绑定 ID 与资源键解析为序列化材质 Lease，支持可选预取 |
| 内容 Provider | `StagePreviewContentProvider`、`StagePreviewContentSession` | 可取消地获取序列化视觉 Prefab，并负责挂载、暂停与释放 |
| Editor 扩展 | `StagePreviewConfigEditor`、`StagePreviewProfileEditor` | 派生 Inspector 通过受保护钩子与 `InspectorUiUtility` 复用基类区段 |

示例相机与 `RenderTexture` 仅在演示中使用，由 Surface 在激活、释放与销毁时创建和回收。

## URP 组合示例

URP 示例复用中立 `UIPresentationCompositionBackend`、`URPCompositionHost` 与显式 opt-in 的 Profile：

1. 确认项目安装 URP 14 或更高版本，使 `CycloneGames.UIFramework.Samples.URPComposition` 参与编译。
2. 打开 `Samples/UniversalRenderPipelineComposition/Scenes/URPCompositionSample.unity`。
3. 选择 `Boot`，确认 `Profile` 引用 `URPCompositionSampleProfile.asset`，`Resources` 引用 `URPCompositionSampleResources.asset`，`Visual Prefab` 引用 `StagePreviewVisual.prefab`。
4. 进入 Play Mode。`URPCompositionSampleController` 创建 `URPCompositionHost`，注册 `UIPresentationCompositionBackend`，协商必需与 opt-in 能力键，激活 Surface 并旋转实例化后的视觉对象。

`URPCompositionSampleProfile.asset` 要求 `fullscreen-composition`、`visual-rotation`、`host-visibility-suppression` 与 `pause-control`，并 opt-in `shared-post-processing` 与 `scoped-styling`。`URPCompositionSampleConfig.asset` 选择 `HDR Linear` 输出与 Bloom、颜色调整，`URPCompositionSampleResources.asset` 提供风格化材质。资源缺失或能力协商失败会拒绝激活，不创建半初始化的相机、渲染目标或画布。

## URP Camera Stack 路由示例

`URPCameraStackRoutingSampleProfile.asset` 演示可选 URP Camera Stack 路由集成的按屏 opt-in。Profile 要求 `viewport-isolation`、`host-visibility-suppression` 与 `pause-control`，opt-in `camera-stack-routing`，选择 `cyclone-games.ui.presentation.backend.urp-camera-stack-routing` 后端，并绑定 `URPCameraStackRoutingSampleConfig.asset`（`canvasPlaneDistance = 1`、`cullingMask = -1`、`renderPostProcessing = true`、`clearDepth = true`）。

Composition Root 使用显式 Base 相机构造 `URPCameraStackRouter`，注册 `URPCameraStackRoutingBackend`，并通过 `UIPresentationSurfaceFactory` 解析 Profile。激活时向 Base 相机栈追加自有 Overlay 相机并创建根 `ScreenSpaceCamera` 画布；释放时移除二者，不修改 Base 相机、Overlay UI 根或默认窗口路径。`Tests/Editor/URPComposition/URPCameraStackRoutingSampleTests.cs` 中的 URP 门控 EditMode 测试覆盖 opt-in 校验、路由激活与非法 Base 相机失败闭合。

## Editor 示例

`Samples/Editor/` 包含 Editor-only 扩展程序集。`StagePreviewConfigEditor` 继承 `UIPresentationCompositionConfigEditor`，`StagePreviewProfileEditor` 继承 `UIPresentationProfileEditor`，通过 `protected override` 钩子复用基类 Inspector 区段，并使用 `InspectorUiUtility` 追加示例字段。
