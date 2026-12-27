# CycloneGames.UIFramework.Sample

[English](README.md) | 简体中文

[CycloneGames.UIFramework](../CycloneGames.UIFramework/README.SCH.md) 的示例包，包 ID 为 `com.cyclone-games.ui-framework.sample`。它提供两个可直接运行的 Editor 场景和一组小型参考组件，演示窗口生命周期接入、MVP Presenter 绑定、委托式资源加载和 RenderTexture 3D 舞台预览。

## 目录内容

- `Samples/CycloneGames.UIFramework.Samples.asmdef` - 示例程序集（`autoReferenced: false`，`defineConstraints: ["UNITY_EDITOR"]`），命名空间为 `CycloneGames.UIFramework.Samples.ClassicWindow` 和 `CycloneGames.UIFramework.Samples.StagePreview`。
- `Samples/ClassicWindow/` - `ClassicWindowSample.unity`、`SampleClassicWindowConfig.asset`、`SampleUIFramework.prefab` 与 `SampleClassicWindow.prefab`、两个启动脚本（`ClassicWindowSampleBootstrap` 和 `ClassicWindowMvpSampleBootstrap`）、View/Presenter 对（`SampleClassicWindow`、`SampleClassicPresenter`）以及 `DelegatedUIWindowAssetProvider`。
- `Samples/StagePreview/` - `StagePreviewSample.unity`、`StagePreviewStageConfig.asset`、`StagePreviewVisual.prefab` 与 `StagePreviewUnlit.shader`/`StagePreviewMaterial.mat`、生命周期控制器 `StagePreviewSampleController`，以及示例指针处理器 `UIStage3DOrbitController`（实现 `IUIStage3DPointerHandler`）。
- `Samples/Diagnostics/UIFrameworkSamplesLog.cs` - 使用 `CycloneGames.UIFramework` 日志分类的示例日志门面。
- `Editor/CycloneGames.UIFramework.Sample.Editor.asmdef` 与 `Editor/SamplePlayerBuildGuard.cs` - 仅 Editor 编译的打包守卫程序集及其 `IPreprocessBuildWithReport` 实现。
- `Tests/Editor/CycloneGames.UIFramework.Sample.Tests.Editor.asmdef` - 覆盖场景搭建、资产接线、委托 Provider、轨道旋转交互和示例边界的 EditMode 测试。
- `Samples/README.SCH.md` - 场景走读、序列化字段接线与逐步改造指南。

## 依赖

`package.json` 声明：

- `com.cyclone-games.ui-framework`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

`CycloneGames.UIFramework.Samples` 引用 `CycloneGames.UIFramework.Runtime`、`CycloneGames.UIFramework.Stage3D`、`UnityEngine.UI`、`CycloneGames.Logging.Core` 和 `UniTask`。它不引用任何渲染管线包：Classic 窗口在 `Screen Space - Overlay` Canvas 下渲染，`StagePreviewUnlit.shader` 同时带有 `UniversalForward`（URP）和 `ForwardBase`（Built-in）两个 Pass。

Classic 场景使用 Overlay Canvas 和普通相机。Stage Preview 场景使用嵌套 Canvas 和独立的舞台相机，将模型画面输出到纹理。

## 使用方式

1. 在已安装的示例包中打开 `Samples/ClassicWindow/Scenes/ClassicWindowSample.unity` 或 `Samples/StagePreview/Scenes/StagePreviewSample.unity`。
2. 进入 Play Mode。`StagePreviewSample.unity` 的面板默认 `renderLayer = 30`。数值用户层 `8..31` 即使在 `Tags and Layers` 里没有填名字，也能通过位掩码参与相机剔除；在你自己的项目里建议指定一个有名字的专用图层，并同步设置面板 `renderLayer`、舞台相机 Culling Mask 和主相机的排除项。
3. 场景结构、字段接线与代码走读见 [Samples/README.SCH.md](Samples/README.SCH.md)。生产用的 Player 程序集无法引用 `CycloneGames.UIFramework.Samples`（它只在 `UNITY_EDITOR` 下编译），需要类似逻辑时把思路写进你自己的程序集。

## 与 Player 构建的隔离

示例内容通过多层机制与 Player 构建隔离：

1. 所有示例 asmdef 均设置 `autoReferenced: false`，预定义程序集不会隐式引用它们。
2. `CycloneGames.UIFramework.Samples` 设置 `defineConstraints: ["UNITY_EDITOR"]`，使其脚本不参与 Player 编译，同时保留在 Editor 的 Edit Mode 和 Play Mode 下运行的能力。打包守卫和测试 asmdef 额外设置了 `includePlatforms: ["Editor"]`。
3. `SamplePlayerBuildGuard`（`IPreprocessBuildWithReport`，`callbackOrder = -100`）在以下情况抛出 `BuildFailedException`：`EditorBuildSettings.scenes` 中启用场景位于本包内；包外启用场景依赖本包的 `.cs` 脚本；或本包 `Resources` 目录下存在非代码资源。在 Editor 预检代码里调用 `SamplePlayerBuildGuard.FindBuildViolations()` 可以在不构建的情况下列出违规项。
4. 构建守卫无法解析包路径时会中止构建，请检查包注册状态。嵌入式安装时，删除 `testables` 条目不会卸载包。确认项目不再引用示例后，才可移除嵌入目录。通过清单安装时，移除对应的依赖项。

## 诊断日志

示例脚本通过 `UIFrameworkSamplesLog` 写入日志，在 `CycloneGames.Logging.Core` 下使用分类 `CycloneGames.UIFramework`。日志 Writer 的安装与生命周期归宿主负责；未安装 Writer 时由 `NullLogWriter` 丢弃日志。

## 验证

在 EditMode 中运行 `CycloneGames.UIFramework.Sample.Tests.Editor`。分别打开两个场景进入 Play Mode，确认 Classic 窗口保持可见，拖拽预览区域可以旋转模型。示例脚本不持久化用户数据。
