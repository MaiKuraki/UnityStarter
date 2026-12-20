# CycloneGames.UIFramework.Sample

[English](README.md) | 简体中文

`CycloneGames.UIFramework` 的示例包。包 ID 为
`com.cyclone-games.ui-framework.sample`，版本与核心包一致。

## 内容

- `Samples/CycloneGames.UIFramework.Samples.asmdef`：示例程序集（`autoReferenced: false`）。
- `Samples/SampleScene.unity`：使用显式 URP Base-to-UI camera stack 的可运行 Classic Window 场景。
- `Samples/UIFrameworkSampleBootstrap.cs`：创建 `UIService`、打开直接配置并等待 Shutdown。
- `Samples/UIFrameworkMvpSampleBootstrap.cs`：使用实例级 `UIPresenterBinder` 的可选组合。
- `Samples/UIWindow_SampleUI.cs`：Window、强类型 Sample View、Listener 与 Presenter。
- `Samples/DelegatedUIWindowAssetProvider.cs`：由宿主加载委托组合的零依赖参考 `IUIWindowAssetProvider`。
- `Samples/Diagnostics/UIFrameworkSampleLog.cs`：使用 `CycloneGames.UIFramework` 日志分类的示例日志通道。
- `Samples/Resources/`：示例窗口 Prefab 与配置资产。
- `Samples/README.SCH.md`：设置步骤、工作流与验证。
- `Tests/Editor/`：委托示例 Provider 的 EditMode 测试。

## 依赖

- `com.cyclone-games.ui-framework`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

本包不声明可选集成依赖。

## 使用

示例程序集保留名称 `CycloneGames.UIFramework.Samples`，且不自动引用。消费程序集需要显式引用它。
设置步骤见 [Samples/README.SCH.md](Samples/README.SCH.md)，核心 API 说明见
[UI Framework 文档](../CycloneGames.UIFramework/README.SCH.md)。
