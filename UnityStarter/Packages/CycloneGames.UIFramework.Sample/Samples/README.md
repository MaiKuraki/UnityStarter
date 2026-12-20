# UIFramework Samples

English | [简体中文](README.SCH.md)

## Contents

| File | Purpose |
| --- | --- |
| `SampleScene.unity` | Classic Window scene with an explicit URP Base-to-UI camera stack |
| `UIFrameworkSampleBootstrap.cs` | Creates `UIService`, opens a direct configuration, and awaits shutdown |
| `UIFrameworkMvpSampleBootstrap.cs` | MVP composition using an instance-owned `UIPresenterBinder` |
| `UIWindow_SampleUI.cs` | Window, typed sample view, listener, and presenter |
| `Resources/UIWindow_SampleUI.prefab` | Sample window prefab |
| `Resources/UIWindow_SampleUI_Config.asset` | Configuration with ID `UIWindow_SampleUI` |

The sample scripts require `UniTask` and `CycloneGames.UIFramework.Runtime`. The sample assembly `CycloneGames.UIFramework.Samples` has `autoReferenced: false`.

## Classic sample

1. Open `Packages/CycloneGames.UIFramework.Sample/Samples/SampleScene.unity`.
2. Select `Boot` and verify that `UI Root` references the scene's `UIRoot` component and `First Window Configuration` references `UIWindow_SampleUI_Config`.
3. Select the scene-owned Base Camera and verify that its URP camera stack contains the `UIFramework` prefab's `UICamera` once.
4. Enter Play Mode.

`UIFrameworkSampleBootstrap` creates `UIServiceOptions`, constructs `UIService` with the explicit root and no asset provider, awaits `OpenAsync(firstWindowConfiguration, token)`, waits for `GetCancellationTokenOnDestroy()`, and awaits `ShutdownAsync(UIShutdownMode.Immediate, CancellationToken.None)`.

## MVP sample

1. Remove `UIFrameworkSampleBootstrap` from `Boot` and add `UIFrameworkMvpSampleBootstrap`.
2. Assign the same `UIRoot` and `UIWindow_SampleUI_Config`.
3. Enter Play Mode.

`UIFrameworkMvpSampleBootstrap` creates a `UIPresenterBinder`, registers `SampleUIPresenter` for `UIWindow_SampleUI`, and passes the binder to `UIService`. `UIWindow_SampleUI.UICmd_PrimaryAction` can be bound to a Button `OnClick` event; the view forwards the command through `ISampleUIViewListener` to the presenter.

For runtime content, implement `IUIWindowAssetProvider` and call `OpenAsync(windowId)`. `DelegatedUIWindowAssetProvider` builds a provider from two host load delegates. Add navigation through `UIServiceOptions.NavigationService` and additional binders before opening windows. The composition root owns `ShutdownAsync`.
