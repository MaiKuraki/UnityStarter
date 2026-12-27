# CycloneGames.UIFramework.Sample

English | [简体中文](README.SCH.md)

Sample package for [CycloneGames.UIFramework](../CycloneGames.UIFramework/README.md). Package ID: `com.cyclone-games.ui-framework.sample`. It provides two runnable Editor scenes and small reference components for window lifecycle setup, MVP presenter binding, delegate-backed asset loading, and a RenderTexture 3D stage preview.

## Contents

- `Samples/CycloneGames.UIFramework.Samples.asmdef` - sample assembly (`autoReferenced: false`, `defineConstraints: ["UNITY_EDITOR"]`), namespaces `CycloneGames.UIFramework.Samples.ClassicWindow` and `CycloneGames.UIFramework.Samples.StagePreview`.
- `Samples/ClassicWindow/` - `ClassicWindowSample.unity`, `SampleClassicWindowConfig.asset`, `SampleUIFramework.prefab` and `SampleClassicWindow.prefab`, two bootstrap components (`ClassicWindowSampleBootstrap` and `ClassicWindowMvpSampleBootstrap`), the view/presenter pair (`SampleClassicWindow`, `SampleClassicPresenter`), and `DelegatedUIWindowAssetProvider`.
- `Samples/StagePreview/` - `StagePreviewSample.unity`, `StagePreviewStageConfig.asset`, `StagePreviewVisual.prefab` and `StagePreviewUnlit.shader`/`StagePreviewMaterial.mat`, lifecycle controller `StagePreviewSampleController`, and example pointer handler `UIStage3DOrbitController` (`IUIStage3DPointerHandler`).
- `Samples/Diagnostics/UIFrameworkSamplesLog.cs` - sample log facade using category `CycloneGames.UIFramework`.
- `Editor/CycloneGames.UIFramework.Sample.Editor.asmdef` and `Editor/SamplePlayerBuildGuard.cs` - Editor-only build guard assembly and its `IPreprocessBuildWithReport` hook.
- `Tests/Editor/CycloneGames.UIFramework.Sample.Tests.Editor.asmdef` - EditMode tests for scene setup, asset wiring, delegated provider behavior, orbit interaction, and sample boundaries.
- `Samples/README.md` - scene walkthrough, serialized bindings, and step-by-step adaptation guide.

## Dependencies

`package.json` declares:

- `com.cyclone-games.ui-framework`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

`CycloneGames.UIFramework.Samples` references `CycloneGames.UIFramework.Runtime`, `CycloneGames.UIFramework.Stage3D`, `UnityEngine.UI`, `CycloneGames.Logging.Core`, and `UniTask`. It does not reference a render pipeline package: Classic windows render on a `Screen Space - Overlay` canvas, and `StagePreviewUnlit.shader` includes both a `UniversalForward` pass (URP) and a `ForwardBase` pass (Built-in).

The Classic scene uses an Overlay Canvas and a standard camera. The Stage Preview scene uses a nested Canvas and a dedicated camera that renders into a texture.

## Usage

1. Open `Samples/ClassicWindow/Scenes/ClassicWindowSample.unity` or `Samples/StagePreview/Scenes/StagePreviewSample.unity` from the installed package.
2. Enter Play Mode. For `StagePreviewSample.unity`, the panel defaults to `renderLayer = 30`. Numeric user layer slots `8..31` work in culling masks even when unnamed in `Tags and Layers`, but for your own project assign a dedicated named layer and set the panel `renderLayer`, stage camera culling mask, and main camera exclusion together.
3. For setup details, scene hierarchy, and code walkthroughs, read [Samples/README.md](Samples/README.md). Production Player assemblies cannot reference `CycloneGames.UIFramework.Samples` because it is compiled only for `UNITY_EDITOR`; copy patterns from sample scripts into your own assemblies instead.

## Player build isolation

Sample content stays out of Player builds through layered guards:

1. All sample asmdefs set `autoReferenced: false`, so predefined assemblies never reference them implicitly.
2. `CycloneGames.UIFramework.Samples` sets `defineConstraints: ["UNITY_EDITOR"]`, excluding its scripts from Player compilation while keeping sample components runnable in Editor Edit Mode and Play Mode. The build guard and test asmdefs additionally set `includePlatforms: ["Editor"]`.
3. `SamplePlayerBuildGuard` (`IPreprocessBuildWithReport`, `callbackOrder = -100`) throws `BuildFailedException` if an enabled scene in `EditorBuildSettings.scenes` is inside the package, an enabled scene outside the package depends on package `.cs` scripts, or non-code assets exist under a `Resources` folder inside the package. Call `SamplePlayerBuildGuard.FindBuildViolations()` from Editor preflight code to list violations without building.
4. If the build guard cannot resolve the package, the build fails. Check the package registration. For an embedded installation, removing a `testables` entry does not uninstall the package. Remove the embedded directory only after checking project references. For a manifest dependency, remove its dependency entry.

## Diagnostics

Sample scripts log through `UIFrameworkSamplesLog` with category `CycloneGames.UIFramework` under `CycloneGames.Logging.Core`. The host installs the log writer and owns its lifecycle; when no writer is installed, `NullLogWriter` discards messages.

## Validation

Run `CycloneGames.UIFramework.Sample.Tests.Editor` in EditMode. In Play Mode, open each scene separately. Check that the Classic window stays visible and that dragging the preview rotates the model. Sample scripts do not persist user data.
