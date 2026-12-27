# 可选集成

[English](Integrations.md) | 简体中文 | [UIFramework](../README.SCH.md)

所有集成 asmdef 都设置了 `autoReferenced: false`，通过 `versionDefines` 根据已安装包推导出对应的 `CYCLONEGAMES_HAS_*` 符号，并把该符号写进 `defineConstraints`。请不要在 Player Settings 里手动添加 `CYCLONEGAMES_HAS_*` 宏。如果其他 asmdef 直接调用集成类型，请给该 asmdef 配置相同的 `versionDefines` 规则并在源码中用 `#if CYCLONEGAMES_HAS_*` 包住调用代码（或使用匹配的 `defineConstraints`），保证只在集成程序集参与编译时才编译这段代码。

- AssetManagement 资源 Provider（包 `com.cyclone-games.asset-management` 版本范围 `[1.0.0,2.0.0)`，符号 `CYCLONEGAMES_HAS_ASSETMANAGEMENT`）：
  - 运行时程序集 `CycloneGames.UIFramework.Runtime.Integrations.AssetManagement` 提供 `AssetManagementUIWindowAssetProvider(IAssetPackage package, IAssetPathBuilder configurationPathBuilder)`，把 `AcquireConfigurationAsync` 和 `AcquirePrefabAsync` 桥接到资源包句柄。
  - Editor 程序集 `CycloneGames.UIFramework.Editor.Integrations.AssetManagement` 为 Window Creator 提供 Prefab 位置解析支持。
- VContainer 注入 Binder（包 `jp.hadashikick.vcontainer`，符号 `CYCLONEGAMES_HAS_VCONTAINER`）：运行时程序集 `CycloneGames.UIFramework.Runtime.Integrations.VContainer` 提供命名空间 `CycloneGames.UIFramework.Runtime.Integrations` 下的 `VContainerWindowBinder`（用法见 [依赖注入](Presentation.SCH.md#依赖注入)）。
- DOTween 过渡驱动（包 `com.demigiant.dotween`，符号 `CYCLONEGAMES_HAS_DOTWEEN`）：运行时程序集 `CycloneGames.UIFramework.Runtime.Integrations.DOTween` 提供命名空间 `CycloneGames.UIFramework.Runtime` 下的 `DOTweenTransitionDriver`（DOTween Sequence 使用 `.SetUpdate(true)` 非缩放时间）。
- LitMotion 过渡驱动（包 `com.annulusgames.lit-motion`，符号 `CYCLONEGAMES_HAS_LITMOTION`）：运行时程序集 `CycloneGames.UIFramework.Runtime.Integrations.LitMotion` 提供 `LitMotionTransitionDriver`（使用 `MotionScheduler.UpdateIgnoreTimeScale`）。
- PrimeTween 过渡驱动（包 `com.kyrylokuzyk.primetween`，符号 `CYCLONEGAMES_HAS_PRIMETWEEN`）：运行时程序集 `CycloneGames.UIFramework.Runtime.Integrations.PrimeTween` 提供 `PrimeTweenTransitionDriver`（使用 `useUnscaledTime: true`）。

三个补间驱动都实现 `IUIWindowTransitionDriver`，接受 `TransitionConfigBase` 预设（`FadeConfig`、`ScaleConfig`、`SlideConfig`、`CompositeConfig`）或分别传入打开与关闭配置。创建驱动实例后赋给 `UIServiceOptions.DefaultTransitionDriver` 或 `UIOpenOptions.TransitionDriver` 即可生效。

版本表达式为空时，安装对应包即可满足程序集的版本条件。接入时还需核对宿主实际安装的 API。未安装依赖时，宿主程序集应移除对相应适配器的引用。

## 验证

- Sample：`CycloneGames.UIFramework.Sample.Tests.Editor`（EditMode）
- AssetManagement：`CycloneGames.UIFramework.Tests.Editor.Integrations.AssetManagement`（EditMode）
- LitMotion：`CycloneGames.UIFramework.Tests.Editor.Integrations.LitMotion`（EditMode）和 `CycloneGames.UIFramework.Tests.PlayMode.Integrations.LitMotion`（PlayMode）
- DOTween：`CycloneGames.UIFramework.Tests.PlayMode.Integrations.DOTween`（PlayMode，需安装 DOTween 包）
- PrimeTween：`CycloneGames.UIFramework.Tests.PlayMode.Integrations.PrimeTween`（PlayMode，需安装 PrimeTween 包）
