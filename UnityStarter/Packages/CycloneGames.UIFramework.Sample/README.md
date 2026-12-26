# CycloneGames.UIFramework.Sample

English | [简体中文](README.SCH.md)

Sample package for [CycloneGames.UIFramework](../CycloneGames.UIFramework/README.md). It provides reference scenes and assemblies for explicit window composition, asset delegation, MVP presenters, third-party presentation backends, and optional URP integrations. Package ID: `com.cyclone-games.ui-framework.sample`.

## Dependencies

- `com.cyclone-games.ui-framework`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

The base sample assembly compiles without URP. The URP demo assembly references `CycloneGames.UIFramework.Presentation.UniversalRenderPipeline` only when URP 14 or newer is installed.

## Assemblies

| Assembly | Scope | Contents |
| --- | --- | --- |
| `CycloneGames.UIFramework.Samples` | Base sample scripts and components (`autoReferenced: false`) | Classic window bootstraps, view/presenter pair, delegated asset provider, and stage preview backend |
| `CycloneGames.UIFramework.Samples.Editor` | Editor-only sample inspectors (`autoReferenced: false`) | Derived stage preview configuration and profile inspectors |
| `CycloneGames.UIFramework.Samples.URPComposition` | Optional URP demo (`autoReferenced: false`) | URP full-screen composition and camera-stack routing controller, gated by `CYCLONEGAMES_URP_14_OR_NEWER` |
| `CycloneGames.UIFramework.Sample.Tests.Editor` | EditMode tests | Classic sample, delegated provider, stage preview, and boundary tests |
| `CycloneGames.UIFramework.Sample.Tests.URPComposition.Editor` | URP-gated EditMode tests | URP composition and camera-stack routing sample tests |

## Samples

- `Samples/ClassicWindow/`: Overlay classic window scene, direct and MVP bootstraps, sample view/presenter, and `DelegatedUIWindowAssetProvider`.
- `Samples/StagePreview/`: third-party presentation backend with its own configuration, resource and content providers, controller, material, visual prefab, and scene.
- `Samples/UniversalRenderPipelineComposition/`: optional URP full-screen composition and camera-stack routing demo with its own profile and configuration assets.
- `Samples/Editor/`: derived inspectors that extend the framework inspectors through protected hooks.
- `Samples/Diagnostics/UIFrameworkSamplesLog.cs`: sample log facade using the `CycloneGames.UIFramework` category.

## Getting started

Add an explicit reference to `CycloneGames.UIFramework.Samples` from the assembly that loads the sample scripts. Reference `CycloneGames.UIFramework.Samples.URPComposition` only in projects with URP 14 or newer.

Read [Samples/README.md](Samples/README.md) for scene setup, controls, and extension walkthroughs.

## Diagnostics

Sample code logs through `UIFrameworkSamplesLog` under the `CycloneGames.UIFramework` category and the `CycloneGames.Logging` contract. The host installs the log writer and owns its lifecycle.
