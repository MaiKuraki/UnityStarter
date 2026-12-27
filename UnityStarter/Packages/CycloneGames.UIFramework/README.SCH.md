# CycloneGames.UIFramework

[English](README.md) | 简体中文

`UIService` 负责打开、关闭和协调 UGUI 窗口。场景提供层级，每个窗口由配置资产和 Prefab 组成。先用直接引用打开一个窗口，再根据需要接入异步资源加载或 Presenter 绑定。

## 特性

- 可取消的窗口生命周期：包含五个明确状态（`Created`、`Opening`、`Open`、`Closing`、`Closed`），打开失败执行回滚，关闭失败汇总上报错误。
- 确定的绘制顺序：层顺序取 `UIRoot` 子物体顺序，同层窗口按 `Priority` 升序排列且同值保持稳定顺序，不依赖数值排序层槽位。
- 可替换的资源加载：通过 `IUIWindowAssetProvider` 和 `IUIAssetLease<T>` 句柄加载间接资源；直接引用 `PrefabReference` 的 Prefab 不需要 Provider。
- 有界资源预热：`PreloadWindowAsync` 持有独立的保温租约，驻留槽位按 FIFO 淘汰，并单独限制在途 Provider 获取并发数。
- 可扩展绑定模型：用 `IUIWindowBinder` 和 `IUIWindowBinding` 为窗口挂载 Presenter、DI 注入或自定义生命周期逻辑，MVP 接线可直接使用 `UIPresenterBinder`。
- 导航与过渡：提供记录 Opener 关系的导航图、显式 Back 目标解析、单窗口 `IUIWindowTransitionDriver` 与双窗口 `IUITransitionCoordinator`。
- 本地显隐与生命周期解耦：通过 `SetVisible` 和 `IsVisibilityRequested` 控制视图显隐与输入，不改动会话状态，也不释放资源租约。
- 可选 3D 舞台：`CycloneGames.UIFramework.Stage3D` 把舞台相机渲染到池化 `RenderTexture`，提供按 `stageId` 划分的并发预算和 UGUI 指针桥。

## 安装与依赖

安装 `com.cyclone-games.ui-framework` 及其依赖 UniTask、CycloneGames.IO、CycloneGames.Logging 和 UGUI。

嵌入式安装时，将包目录放在项目的 `Packages/` 下。通过外部来源安装时，在宿主项目的清单中指定包来源。依赖版本以包内 `package.json` 为准。

### 核心程序集

- `CycloneGames.UIFramework.Runtime`（`autoReferenced: true`）：窗口生命周期、`UIService`、`UIRoot`、`UILayer`、资源抽象、Binding、MVP Presenter、导航与过渡协调器。
- `CycloneGames.UIFramework.Editor`（`includePlatforms: ["Editor"]`，`autoReferenced: true`）：Window Creator、自定义 Inspector、Prefab 模板与只读诊断工具。
- `CycloneGames.UIFramework.Stage3D`（`autoReferenced: false`）：`UIEmbedded3DPanel`、`UI3DStageConfig`、`UI3DStageHost`、`UI3DStagePool` 和 `UIEmbedded3DInputBridge`。通过 UniTask 检查主线程，使用 UGUI 处理显示和输入，通过 `CycloneGames.Logging.Core` 记录诊断信息。它独立于 `CycloneGames.UIFramework.Runtime`。

同时使用 `UIWindow` 和 `UIEmbedded3DPanel` 的窗口类，必须在自己的 asmdef `references` 中同时加上 `CycloneGames.UIFramework.Runtime` 和 `CycloneGames.UIFramework.Stage3D`。由于 `Stage3D` 设置了 `autoReferenced: false`，预定义的 `Assembly-CSharp` 不会隐式引用它。

日志统一经 `CycloneGames.Logging.Core` 输出，使用三个分类：运行时 `CycloneGames.UIFramework`、Editor 工具 `CycloneGames.UIFramework.Editor`、舞台程序集 `CycloneGames.UIFramework.Stage3D`。宿主未安装日志 Writer 时由 `NullLogWriter` 丢弃记录。

## 快速上手

1. 在 Overlay Canvas 上添加 `UIRoot` 和 `CanvasScaler`，绑定 `Root Canvas`。从 `UIRoot` 组件菜单选择 `Create UILayer`，为新层绑定一份 `LayerID` 唯一的 `UILayerConfiguration`，按层级顺序排列层列表。需要交互时，在场景中配置 `EventSystem` 和项目使用的输入模块。
2. 从 `Assets > Create > CycloneGames > UIFramework > Window Configuration` 创建窗口配置资产。填写 `WindowId`（例如 `MainMenu`），保持 `Source = PrefabReference`，把 `Layer` 设为已绑定到某个 `UILayer` 的 `UILayerConfiguration`，并把 `WindowPrefab` 指向根节点带 `UIWindow` 子类的 Prefab。
3. 在场景对象上挂一个启动脚本，在 Inspector 中指定 `uiRoot` 和 `firstWindow`：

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

4. 进入 Play Mode。`WindowPrefab` 是直接引用，因此不需要 `IUIWindowAssetProvider` 就能打开窗口。启动对象销毁时，`lifetimeToken` 取消等待，`finally` 块完成服务的停机与释放。

`UIManager` 是可选的 `MonoBehaviour` 宿主，用序列化容量字段和 `UIRoot` 构造 `UIService`。已有组合根的项目可以直接 `new UIService`。

## 核心概念：生命周期、显隐与所有权

### 所有权

- 场景与项目创作侧持有 `UIRoot`、`UILayer`、`UIWindowConfiguration` 和 `UILayerConfiguration` 资产。
- 组合根创建并持有 `UIService`、它的 `IUIWindowAssetProvider` 和 `IUIWindowBinder` 实例。请在开窗前注册好 Binder；存在活跃会话时 `UIService` 拒绝替换 Binder 集合。`IUIWindowBinder` 对象本身仍归调用方释放。
- 每个窗口会话持有自己实例化的窗口 GameObject、获取到的 `IUIAssetLease<T>` 句柄和创建的 `IUIWindowBinding` 实例。清理时先按创建逆序释放 Binding，再销毁窗口并各释放一次租约。
- `UIPresenterBinder` 在 `PresenterBinding.Dispose()` 执行时通过注册的释放回调回收 Presenter。继承 `UIPresenter<TView>` 的自定义 Presenter 在 `base.Dispose()` 中会清空 `View` 引用。

### 窗口状态与回调

`UIWindowState` 是由 `UIService` 管理的会话状态，`UIWindow` 负责校验自身的局部状态转换。

```mermaid
stateDiagram-v2
    [*] --> Created
    Created --> Opening: RunOpenAsync
    Opening --> Open: 调用 OnOpened 前
    Opening --> Closing: 回滚
    Open --> Closing: 请求关闭
    Closing --> Closed: 调用 OnClosed 前
    Closed --> [*]
```

一次打开请求按以下顺序执行：

1. 预留 `WindowId` 并检查 `MaxActiveWindows`。同一 ID 的并发 `OpenAsync` 只有在配置资产与所有 `UIOpenOptions` 字段一致时才合并到同一个会话。
2. 通过 Provider 获取配置与 Prefab 租约，或直接读取 `WindowPrefab` 引用。
3. 把 Prefab 实例化到目标 `UILayer` 下。`Awake` 在 `Instantiate` 内同步执行，早于 `Configuration` 和 `WindowId` 注入；随后 `InitializeRuntime` 注入运行时状态，Binder 按数组顺序执行 `Bind`。需要读取 `Configuration` 或 `WindowId` 的视图初始化请放在 `OnOpening` 或之后的时机。
4. 派发 `OnStartOpen` Binding 回调，调用 `UIWindow.OnOpening`，若配置了 `IUIWindowTransitionDriver` 则执行打开过渡。
5. 把 `State` 切换为 `Open`，调用 `UIWindow.OnOpened`，再派发 `OnFinishedOpen` Binding 回调。

关闭顺序为：先派发 `OnStartClose` Binding 回调，再执行 `RunCloseAsync`（`OnClosing`、关闭过渡、`OnClosed`），最后派发 `OnFinishedClose` Binding 回调。如果关闭过渡或回调抛异常，或结束后仍未到达 `Closed`，`UIService` 会调用 `ForceClosed` 并继续完成清理，确保资源被释放。

`Immediate` 停机时直接清理会话并取消未完成请求。`Animated` 跳过尚未打开的窗口，按相反顺序关闭已打开的会话。所有关闭动画和回调共用 `MaxAnimatedShutdownSeconds` 预算，默认 30 秒，必须为正值。超时后服务清理剩余窗口，并通过 `AggregateException` 返回 `TimeoutException`。

## 使用指南

- [窗口状态、显隐与导航](Documentation~/WindowLifecycle.SCH.md)
- [层级、资源加载与预热](Documentation~/AssetLoading.SCH.md)
- [绑定、Presenter 与依赖注入](Documentation~/Presentation.SCH.md)
- [3D 预览、资源预算与指针输入](Documentation~/Stage3D.SCH.md)
- [指针输入与手势](Documentation~/StageInput.SCH.md)
- [可选集成](Documentation~/Integrations.SCH.md)
- [窗口创建、本地文件与故障排查](Documentation~/EditorTools.SCH.md)
- [TextMeshPro 与自定义文本后端](Documentation~/TextMeshPro.SCH.md)

## 性能、线程与平台说明

`UIServiceOptions` 上的容量控制项：

- `InitialWindowCapacity`（默认 `16`）：会话字典与列表的预分配容量。调大可以减少早期扩容分配，代价是常驻内存略增。
- `MaxActiveWindows`（默认 `64`）：预留、打开中、已打开和关闭中会话的硬上限，超限时在创建会话前失败。
- `MaxInstantiatesPerFrame`（默认 `2`）：每帧最多实例化的窗口数，超出的实例化请求延后到后续帧。
- `MaxProviderDrainSeconds` 默认为 5 秒。释放会话后，窗口加载与预热中尚未返回的资源请求共用这段等待时间。设为 0 会无限等待。迟到的租约仍由服务在主线程释放。
- `MaxPreloadedWindows`（默认 `8`，范围 `0..64`）：驻留与在途预热的数量上限（`0` 禁用预热）。

打开和关闭会分配会话对象、取消源与完成源、租约包装、窗口实例和 Binding 数组，它们属于生命周期事务而不是每帧循环。`UIService` 没有每帧轮询循环，也不维护已关闭窗口对象池；重复查询请使用接收调用方列表的 `Copy*` 方法复用缓冲。只有在 Profiler 证明窗口实例化开销成为瓶颈，并且你明确了池容量、重置、场景切换与停机清理规则之后，才建议在自有上层加窗口对象池。

在 Unity 主线程调用服务和 Stage3D 组件。资源池操作、面板命令和输入回调会检查线程。工作线程不得读取 Unity 对象。Provider 可在后台执行 I/O，并应响应取消。超时依赖 PlayerLoop 持续运行，无法中断阻塞主线程的同步代码。

核心运行时和 `Stage3D` 采用显式注册，不依赖反射扫描程序集、运行时代码生成或仅限 JIT 的委托生成；`StagePointerEvent` 通过 `in` 参数传递，不发生装箱。托管代码裁剪（Managed Stripping）对第三方 DI Binder 和资源 Provider 注册的影响，请在目标平台的 IL2CPP Player 构建上配合宿主的裁剪保护配置一并验证。MSAA（`antiAliasing > 1`）、HDR（`useHdrFormat`）和舞台相机绘制开销请在目标硬件 Player 上用 Profiler 实测，Editor 帧率不能作为性能预算依据。

## 示例

配套的 `com.cyclone-games.ui-framework.sample` 包提供了两个可直接运行的场景：

- `ClassicWindowSample.unity` 默认通过 Prefab 引用打开窗口。场景指南介绍如何接入 Presenter 和按 ID 加载。
- `StagePreviewSample.unity`：组合 `UI3DStageConfig`、`UIEmbedded3DPanel`、`UIEmbedded3DInputBridge` 和示例轨道 Handler，演示 `DirtyFrame` 重绘。

示例程序集均设置了 `autoReferenced: false` 和 `defineConstraints: ["UNITY_EDITOR"]`，并由 `SamplePlayerBuildGuard` 守卫，避免示例代码与场景进入 Player 构建。详情见 [Sample 包 README](../CycloneGames.UIFramework.Sample/README.SCH.md) 和 [Sample 场景指南](../CycloneGames.UIFramework.Sample/Samples/README.SCH.md)。

## 验证

包测试位于 EditMode 和 PlayMode 测试程序集中。当本包以 Git、registry 或本地 `file:` 形式的 UPM 依赖被引用时，需要在宿主工程 `Packages/manifest.json` 的 `"testables"` 中加入 `"com.cyclone-games.ui-framework"`（要运行 Sample 测试再加 `"com.cyclone-games.ui-framework.sample"`），Unity 才会编译这些测试程序集。直接放在工程 `Packages/` 目录下的嵌入包会自动编译其测试 asmdef。

测试请在已打开的 Unity Editor 的 Test Runner 中运行。当项目已在某个 Editor 中打开时，不要在同一项目目录上再启动命令行 Editor。确认没有 Editor 占用该项目时，可用批处理模式运行；不要加 `-quit`，让 Test Runner 跑完后自行退出：

```text
<UnityEditor> -batchmode -projectPath <project-root> -runTests -testPlatform EditMode -assemblyNames CycloneGames.UIFramework.Tests.Editor -testResults <results-xml> -logFile <log-file>
```

PlayMode 测试把参数改为 `-testPlatform PlayMode -assemblyNames CycloneGames.UIFramework.Tests.PlayMode`。Sample 与各可选集成测试有各自的程序集：

- Sample：`CycloneGames.UIFramework.Sample.Tests.Editor`（EditMode）
- AssetManagement：`CycloneGames.UIFramework.Tests.Editor.Integrations.AssetManagement`（EditMode）
- LitMotion：`CycloneGames.UIFramework.Tests.Editor.Integrations.LitMotion`（EditMode）和 `CycloneGames.UIFramework.Tests.PlayMode.Integrations.LitMotion`（PlayMode）
- DOTween：`CycloneGames.UIFramework.Tests.PlayMode.Integrations.DOTween`（PlayMode，需安装 DOTween 包）
- PrimeTween：`CycloneGames.UIFramework.Tests.PlayMode.Integrations.PrimeTween`（PlayMode，需安装 PrimeTween 包）

手工验证时，可在 Editor 中运行两个 Sample 场景，选中 `UI3DStageConfig` 资产检查自定义 Inspector，并执行一次 `Tools > CycloneGames > UI Framework > Validate Prefab Template References`。发布前请在目标平台的 IL2CPP Player 构建中确认托管代码裁剪、显存占用以及 MSAA/HDR 表现。
