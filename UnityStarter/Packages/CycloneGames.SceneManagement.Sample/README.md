# CycloneGames.SceneManagement.Sample

English | [简体中文](README.SCH.md)

Sample package for CycloneGames.SceneManagement: a persistent scene plus two streaming scenes switched through
`SceneFlow`, with a lease provider that creates scenes at runtime, so the sample needs no build settings entry.

The sample assembly is gated by `defineConstraints: ["UNITY_EDITOR"]` and `autoReferenced: false`, and
`SamplePlayerBuildGuard` fails a Player build that would carry sample content.

## Installation and dependencies

Install `com.cyclone-games.scene-management.sample` together with `com.cyclone-games.scene-management`, UniTask,
CycloneGames.Logging and CycloneGames.Logging.Unity. Check package.json for dependency versions.

## Usage

1. Open `Samples/SceneFlowDemo/Scenes/SceneFlowDemo.unity`.
2. Enter Play mode.
3. Read the sample log.

The demo runs these scenarios in order:

- ensure the persistent scene, then switch to the title streaming scene;
- switch to the gameplay streaming scene, which loads one SubScene during initialize;
- switch back to the title scene; the gameplay lifecycle unloads its SubScene before the flow unloads the
  streaming scene;
- cancel a transition before the commit point;
- switch to an unregistered scene ID, which fails with `LifecycleNotRegistered` and recovers the mask.

## Contents

- `Samples/SceneFlowDemo/Scenes/SceneFlowDemo.unity`: demo scene with the runner.
- `Samples/SceneFlowDemo/Scripts/SceneFlowDemoRunner.cs`: composition root and scenario sequence.
- `Samples/SceneFlowDemo/Scripts/SceneFlowDemoSceneLeaseProvider.cs`: `ISceneLeaseProvider` that creates scenes at
  runtime.
- `Samples/SceneFlowDemo/Scripts/SceneFlowDemoSceneLifecycle.cs`: streaming scene lifecycle, including one
  SubScene.
- `Samples/SceneFlowDemo/Scripts/SceneFlowDemoTransitionPresenter.cs`: presenter that stands in for a loading mask.
- `Samples/Diagnostics/SceneManagementSamplesLog.cs`: sample log channel.
- `Editor/SamplePlayerBuildGuard.cs`: fails a Player build that includes sample scenes or sample scripts.

The sample is not a template for production wiring: a project binds its own asset provider, loading UI and memory
reclaim policy.
