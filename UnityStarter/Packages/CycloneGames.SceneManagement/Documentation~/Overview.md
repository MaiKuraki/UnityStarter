# Overview

English | [简体中文](Overview.SCH.md) | [SceneManagement](../README.md)

CycloneGames.SceneManagement is a provider-neutral scene flow foundation for Unity. It owns the ordering of a
scene transition, the persistent scene guarantee, explicit scene leases, the Active Scene policy and the memory
reclaim port. Asset providers, transition UI and scene policies are supplied by the host project through ports.

## Dependency budget

- `package.json` declares `com.cysharp.unitask` and `com.cyclone-games.logging`.
- The runtime assembly references `UniTask` and Unity core modules, including `UnityEngine.SceneManagement`.
- The Editor assembly references `CycloneGames.Logging.Core` and writes through the `SceneManagementEditorLog`
  facade; package sources never call `UnityEngine.Debug`.
- Asset management, UI frameworks, networking, render pipelines, input, text rendering and project types are not
  referenced by the package.

## Assemblies

- `CycloneGames.SceneManagement.Runtime` (all platforms, `autoReferenced: false`): ports, flow, diagnostics and the
  Unity API compatibility shim.
- `CycloneGames.SceneManagement.Editor` (Editor, `autoReferenced: true`): editor scene setup validation.
- `CycloneGames.SceneManagement.Integrations.AssetManagement`, `.Integrations.Logging`,
  `.Integrations.VContainer` (`autoReferenced: false`): optional integrations, each gated by a
  `CYCLONEGAMES_HAS_<X>` define constraint paired with a version define.
- `CycloneGames.SceneManagement.Tests.Editor`, `CycloneGames.SceneManagement.Editor.Tests.Editor`,
  `CycloneGames.SceneManagement.Tests.PlayMode` (`autoReferenced: false`): package tests.
- `CycloneGames.SceneManagement.Tests.Performance` (`autoReferenced: false`): optional performance tests, gated by
  `CYCLONEGAMES_HAS_PERFORMANCE_TESTING`.

Every assembly definition declares all fields explicitly. An optional assembly does not compile while its
dependency is absent.

## Boundaries

- Ports are non-generic, so a hot-update assembly can implement them without AOT generic instantiation.
- State changes are confined to the creating thread and guarded explicitly.
- The package carries no lighting assets and never writes `RenderSettings`.
- Scene release goes through the provider unload path; a wrapper `Dispose` is not a substitute.
- Samples are not part of this package; they ship in a separate sample package.

## Installation

Add the package to the project manifest and reference `CycloneGames.SceneManagement.Runtime` from the consuming
assembly:

```json
{
  "dependencies": {
    "com.cyclone-games.scene-management": "file:../path/to/CycloneGames.SceneManagement"
  }
}
```

## Validation

Package tests run in the Editor:

- `CycloneGames.SceneManagement.Tests.Editor`
- `CycloneGames.SceneManagement.Editor.Tests.Editor`
- `CycloneGames.SceneManagement.Tests.PlayMode`

`Tools > CycloneGames > SceneManagement > Validate Open Scene Setup` validates the open scene setup against the
role declaration in a `SceneFlowEditorValidationProfile` asset and fails closed on every violated invariant.

## Documentation

- [Architecture](Architecture.md)
- [Lifecycle and commit](LifecycleAndCommit.md)
- [Persistent scene and Active Scene](PersistentSceneAndActiveScene.md)
- [Ports](Ports.md)
- [Integrations](Integrations.md)
- [Migration](Migration.md)
