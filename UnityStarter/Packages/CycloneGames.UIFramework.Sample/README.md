# CycloneGames.UIFramework.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.UIFramework`. Package ID: `com.cyclone-games.ui-framework.sample`.

## Contents

- `Samples/CycloneGames.UIFramework.Samples.asmdef` - sample assembly (`autoReferenced: false`).
- `Samples/SampleScene.unity` - Classic Window scene with an explicit URP Base-to-UI camera stack.
- `Samples/UIFrameworkSampleBootstrap.cs` - creates `UIService`, opens a direct configuration, and awaits shutdown.
- `Samples/UIFrameworkMvpSampleBootstrap.cs` - MVP composition using an instance-owned `UIPresenterBinder`.
- `Samples/UIWindow_SampleUI.cs` - window, typed sample view, listener, and presenter.
- `Samples/DelegatedUIWindowAssetProvider.cs` - `IUIWindowAssetProvider` built from host load delegates.
- `Samples/Diagnostics/UIFrameworkSampleLog.cs` - sample log channel (`CycloneGames.UIFramework` category).
- `Samples/Resources/` - sample window prefab and configuration asset.
- `Samples/README.md` - setup and usage.
- `Tests/Editor/` - EditMode tests for the delegated sample provider.

## Dependencies

- `com.cyclone-games.ui-framework`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

## Usage

Add an explicit reference to `CycloneGames.UIFramework.Samples`. See [Samples/README.md](Samples/README.md) for setup and the [UI Framework README](../CycloneGames.UIFramework/README.md) for core API details.
