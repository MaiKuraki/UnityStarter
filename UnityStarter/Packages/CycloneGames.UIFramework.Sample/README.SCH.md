# CycloneGames.UIFramework.Sample

[English](README.md) | 简体中文

`CycloneGames.UIFramework` 示例包。包 ID：`com.cyclone-games.ui-framework.sample`。

## 内容

- `Samples/CycloneGames.UIFramework.Samples.asmdef` - 示例程序集（`autoReferenced: false`）。
- `Samples/SampleScene.unity` - 使用显式 URP Base-to-UI camera stack 的 Classic Window 场景。
- `Samples/UIFrameworkSampleBootstrap.cs` - 创建 `UIService`、打开直接配置并等待 shutdown。
- `Samples/UIFrameworkMvpSampleBootstrap.cs` - 使用实例级 `UIPresenterBinder` 的 MVP 组合。
- `Samples/UIWindow_SampleUI.cs` - Window、强类型示例 View、Listener 与 Presenter。
- `Samples/DelegatedUIWindowAssetProvider.cs` - 由宿主加载委托构建的 `IUIWindowAssetProvider`。
- `Samples/Diagnostics/UIFrameworkSampleLog.cs` - 示例日志通道（category `CycloneGames.UIFramework`）。
- `Samples/Resources/` - 示例窗口 Prefab 与配置资产。
- `Samples/README.SCH.md` - 设置与使用说明。
- `Tests/Editor/` - 委托示例 Provider 的 EditMode 测试。

## 依赖

- `com.cyclone-games.ui-framework`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

## 使用

显式引用 `CycloneGames.UIFramework.Samples`。设置步骤见 [Samples/README.SCH.md](Samples/README.SCH.md)，核心 API 见 [UI Framework README](../CycloneGames.UIFramework/README.SCH.md)。
