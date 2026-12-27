# Optional integrations

English | [简体中文](Integrations.SCH.md) | [UIFramework](../README.md)

All integration asmdefs use `autoReferenced: false`, declare a `versionDefines` rule that sets their `CYCLONEGAMES_HAS_*` symbol, and list that symbol in `defineConstraints`. Unity derives the symbol from installed packages; do not add `CYCLONEGAMES_HAS_*` symbols manually in Player Settings. If another asmdef references integration types directly, use the same `versionDefines` rule plus `#if CYCLONEGAMES_HAS_*` guards (or matching `defineConstraints`) so its code compiles only when the integration assembly compiles.

- AssetManagement asset provider (`com.cyclone-games.asset-management` version range `[1.0.0,2.0.0)`, symbol `CYCLONEGAMES_HAS_ASSETMANAGEMENT`):
  - Runtime assembly `CycloneGames.UIFramework.Runtime.Integrations.AssetManagement` provides `AssetManagementUIWindowAssetProvider(IAssetPackage package, IAssetPathBuilder configurationPathBuilder)`, bridging `AcquireConfigurationAsync` and `AcquirePrefabAsync` to package handles.
  - Editor assembly `CycloneGames.UIFramework.Editor.Integrations.AssetManagement` provides location resolution support for Window Creator prefab locations.
- VContainer injection binder (`jp.hadashikick.vcontainer`, symbol `CYCLONEGAMES_HAS_VCONTAINER`): runtime assembly `CycloneGames.UIFramework.Runtime.Integrations.VContainer` provides `VContainerWindowBinder` in namespace `CycloneGames.UIFramework.Runtime.Integrations` (usage shown under [Dependency injection](Presentation.md#dependency-injection)).
- DOTween transition driver (`com.demigiant.dotween`, symbol `CYCLONEGAMES_HAS_DOTWEEN`): runtime assembly `CycloneGames.UIFramework.Runtime.Integrations.DOTween` provides `DOTweenTransitionDriver` in `CycloneGames.UIFramework.Runtime` (DOTween sequences use `.SetUpdate(true)` unscaled time).
- LitMotion transition driver (`com.annulusgames.lit-motion`, symbol `CYCLONEGAMES_HAS_LITMOTION`): runtime assembly `CycloneGames.UIFramework.Runtime.Integrations.LitMotion` provides `LitMotionTransitionDriver` in `CycloneGames.UIFramework.Runtime` (`MotionScheduler.UpdateIgnoreTimeScale`).
- PrimeTween transition driver (`com.kyrylokuzyk.primetween`, symbol `CYCLONEGAMES_HAS_PRIMETWEEN`): runtime assembly `CycloneGames.UIFramework.Runtime.Integrations.PrimeTween` provides `PrimeTweenTransitionDriver` in `CycloneGames.UIFramework.Runtime` (`useUnscaledTime: true`).

All three tween drivers implement `IUIWindowTransitionDriver` and accept `TransitionConfigBase` presets (`FadeConfig`, `ScaleConfig`, `SlideConfig`, `CompositeConfig`) or separate open/close configs. Construct a driver and assign it to `UIServiceOptions.DefaultTransitionDriver` or `UIOpenOptions.TransitionDriver`.

An empty version expression enables the assembly when the package is present. Verify the API against the version resolved in the host project. Without the package, leave its adapter out of the host assembly references.

## Verification

- Sample: `CycloneGames.UIFramework.Sample.Tests.Editor` (EditMode)
- AssetManagement: `CycloneGames.UIFramework.Tests.Editor.Integrations.AssetManagement` (EditMode)
- LitMotion: `CycloneGames.UIFramework.Tests.Editor.Integrations.LitMotion` (EditMode) and `CycloneGames.UIFramework.Tests.PlayMode.Integrations.LitMotion` (PlayMode)
- DOTween: `CycloneGames.UIFramework.Tests.PlayMode.Integrations.DOTween` (PlayMode, requires the DOTween package)
- PrimeTween: `CycloneGames.UIFramework.Tests.PlayMode.Integrations.PrimeTween` (PlayMode, requires the PrimeTween package)
