# CycloneGames.UIFramework.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.UIFramework`. The package ID is
`com.cyclone-games.ui-framework.sample`; its version matches the core package.

## Contents

- `Samples/CycloneGames.UIFramework.Samples.asmdef` - sample assembly (`autoReferenced: false`).
- `Samples/SampleScene.unity` - runnable Classic Window scene with an explicit URP Base-to-UI camera stack.
- `Samples/UIFrameworkSampleBootstrap.cs` - creates `UIService`, opens a direct configuration, and awaits shutdown.
- `Samples/UIFrameworkMvpSampleBootstrap.cs` - optional composition using an instance-owned `UIPresenterBinder`.
- `Samples/UIWindow_SampleUI.cs` - window, typed sample view, listener, and presenter.
- `Samples/DelegatedUIWindowAssetProvider.cs` - zero-dependency reference `IUIWindowAssetProvider` composed from host load delegates.
- `Samples/Diagnostics/UIFrameworkSampleLog.cs` - sample log channel using the `CycloneGames.UIFramework` category.
- `Samples/Resources/` - sample window prefab and configuration asset.
- `Samples/README.md` - setup steps, workflow, and validation.
- `Tests/Editor/` - EditMode tests for the delegated sample provider.

## Dependencies

- `com.cyclone-games.ui-framework`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

The package declares no optional integration dependencies.

## Usage

The sample assembly keeps the name `CycloneGames.UIFramework.Samples` and is not auto-referenced. Add an explicit
reference to it from the consuming assembly. See [Samples/README.md](Samples/README.md) for setup steps and the
[UI Framework README](../CycloneGames.UIFramework/README.md) for core API details.
