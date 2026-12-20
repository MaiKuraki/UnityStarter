# UIFramework 示例

[English](README.md) | 简体中文

## 文件说明

| 文件 | 用途 |
| --- | --- |
| `SampleScene.unity` | 使用显式 URP Base-to-UI camera stack 的 Classic Window 场景 |
| `UIFrameworkSampleBootstrap.cs` | 创建 `UIService`、打开直接配置并等待 shutdown |
| `UIFrameworkMvpSampleBootstrap.cs` | 使用实例级 `UIPresenterBinder` 的 MVP 组合 |
| `UIWindow_SampleUI.cs` | Window、强类型示例 View、Listener 与 Presenter |
| `Resources/UIWindow_SampleUI.prefab` | 示例窗口 Prefab |
| `Resources/UIWindow_SampleUI_Config.asset` | ID 为 `UIWindow_SampleUI` 的配置 |

示例脚本依赖 `UniTask` 与 `CycloneGames.UIFramework.Runtime`。示例程序集 `CycloneGames.UIFramework.Samples` 的 `autoReferenced` 为 `false`。

## Classic 示例

1. 打开 `Packages/CycloneGames.UIFramework.Sample/Samples/SampleScene.unity`。
2. 选择 `Boot`，确认 `UI Root` 引用场景中的 `UIRoot` 组件，`First Window Configuration` 引用 `UIWindow_SampleUI_Config`。
3. 选择场景持有的 Base Camera，确认其 URP camera stack 只包含一次 `UIFramework` Prefab 的 `UICamera`。
4. 进入 Play Mode。

`UIFrameworkSampleBootstrap` 创建 `UIServiceOptions`，使用显式 Root 且不提供 Asset Provider 构造 `UIService`，等待 `OpenAsync(firstWindowConfiguration, token)`，等待 `GetCancellationTokenOnDestroy()` 取消，并等待 `ShutdownAsync(UIShutdownMode.Immediate, CancellationToken.None)`。

## MVP 示例

1. 从 `Boot` 移除 `UIFrameworkSampleBootstrap`，添加 `UIFrameworkMvpSampleBootstrap`。
2. 指定相同的 `UIRoot` 与 `UIWindow_SampleUI_Config`。
3. 进入 Play Mode。

`UIFrameworkMvpSampleBootstrap` 创建 `UIPresenterBinder`，为 `UIWindow_SampleUI` 注册 `SampleUIPresenter`，并将 Binder 传入 `UIService`。`UIWindow_SampleUI.UICmd_PrimaryAction` 可绑定到 Button 的 `OnClick`；View 通过 `ISampleUIViewListener` 将命令转发给 Presenter。

运行时内容使用 `IUIWindowAssetProvider` 并调用 `OpenAsync(windowId)`。`DelegatedUIWindowAssetProvider` 由两个宿主加载委托构建 Provider。导航通过 `UIServiceOptions.NavigationService` 添加；其他 Binder 在打开窗口前添加。Composition root 负责 `ShutdownAsync`。
