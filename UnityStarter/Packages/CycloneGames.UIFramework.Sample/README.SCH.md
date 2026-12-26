# CycloneGames.UIFramework.Sample

[English](README.md) | 简体中文

[CycloneGames.UIFramework](../CycloneGames.UIFramework/README.SCH.md) 的示例包，提供窗口显式组装、资源委托、MVP Presenter、第三方呈现后端与可选 URP 集成的参考场景和程序集。包 ID：`com.cyclone-games.ui-framework.sample`。

## 依赖

- `com.cyclone-games.ui-framework`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

基础示例程序集不依赖 URP。URP 演示程序集仅在安装 URP 14 或更高版本时引用 `CycloneGames.UIFramework.Presentation.UniversalRenderPipeline`。

## 程序集

| 程序集 | 范围 | 内容 |
| --- | --- | --- |
| `CycloneGames.UIFramework.Samples` | 基础示例脚本与组件（`autoReferenced: false`） | Classic 窗口启动脚本、View/Presenter 对、委托资源 Provider 与舞台预览后端 |
| `CycloneGames.UIFramework.Samples.Editor` | Editor 示例 Inspector（`autoReferenced: false`） | 派生的舞台预览配置与 Profile Inspector |
| `CycloneGames.UIFramework.Samples.URPComposition` | 可选 URP 演示（`autoReferenced: false`） | URP 整屏合成与相机栈路由控制器，由 `CYCLONEGAMES_URP_14_OR_NEWER` 门控 |
| `CycloneGames.UIFramework.Sample.Tests.Editor` | EditMode 测试 | Classic 示例、委托 Provider、舞台预览与边界测试 |
| `CycloneGames.UIFramework.Sample.Tests.URPComposition.Editor` | URP 门控 EditMode 测试 | URP 合成与相机栈路由示例测试 |

## 示例内容

- `Samples/ClassicWindow/`：Overlay 经典窗口场景、直接与 MVP 启动脚本、示例 View/Presenter 以及 `DelegatedUIWindowAssetProvider`。
- `Samples/StagePreview/`：自带配置、资源与内容 Provider、控制器、材质、视觉 Prefab 与场景的第三方呈现后端。
- `Samples/UniversalRenderPipelineComposition/`：可选的 URP 整屏合成与相机栈路由演示，使用独立 Profile 与配置资产。
- `Samples/Editor/`：通过受保护钩子扩展现有框架 Inspector 的派生 Inspector。
- `Samples/Diagnostics/UIFrameworkSamplesLog.cs`：使用 `CycloneGames.UIFramework` 分类的示例日志门面。

## 开始使用

在加载示例脚本的程序集中显式引用 `CycloneGames.UIFramework.Samples`。仅在 URP 14 或更高版本项目中引用 `CycloneGames.UIFramework.Samples.URPComposition`。

场景设置、操作方式与扩展说明见 [Samples/README.SCH.md](Samples/README.SCH.md)。

## 诊断

示例代码通过 `UIFrameworkSamplesLog` 以 `CycloneGames.UIFramework` 分类写入 `CycloneGames.Logging` 契约。日志 Writer 的安装与生命周期由宿主负责。
