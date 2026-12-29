# Persistent scene and Active Scene

English | [简体中文](PersistentSceneAndActiveScene.SCH.md) | [SceneManagement](../README.md)

## Modes

- `RuntimeEmpty`: `SceneManager.CreateScene` at runtime; zero assets, zero addresses, zero bundles. Default.
- `ProjectScene`: loaded through `ISceneLeaseProvider` with the declared persistent scene ID.
- `AdoptActive`: the scene that is active when the provider is created; a boot time borrow.

`SceneFlowOptions` validates the combination: only `ProjectScene` may declare a persistent scene ID, and it must
declare one.

## Guarantees

- At least one persistent scene is loaded at every moment of a session.
- A streaming scene never unloads the persistent scene.
- Without a persistent scene the flow refuses to unload a streaming scene and returns `PersistentSceneMissing`.
- A replacement establishes the new persistent scene before the old one is unloaded.
- `HasPersistentScene` re-validates the held scene against the engine on every read.

```mermaid
stateDiagram-v2
    [*] --> None
    None --> Held: EnsureAsync
    Held --> Held: ReplaceAsync
    Held --> None: ReleaseAsync
```

`AdoptActive` is a boot time borrow: a replacement always lands on the steady mode.

## Active Scene policy

- Before unloading a streaming scene the flow re-applies the persistent scene.
- After loading the target it applies the target scene.
- During a fallback it re-applies the persistent scene.

The package carries no lighting assets and never writes `RenderSettings`; isolation between persistent renderable
objects and a streaming scene's lighting is a project concern (layers, light culling masks, unlit materials,
camera culling).

## Lighting neutrality

The persistent scene becomes the Active Scene for a moment during every transition, so a persistent scene owns no
lighting: no lights, no light probe groups, no reflection probes, no light receiving renderers, no skybox material
and no baked lighting data. `SceneRootHost` hosts persistent service roots in that scene and migrates them when
the persistent scene is replaced.

`Tools > CycloneGames > SceneManagement > Validate Open Scene Setup` asserts these invariants against the open
scene setup. The roles come from a `SceneFlowEditorValidationProfile` asset created through
`Assets > Create > CycloneGames > SceneManagement > Editor Validation Profile`. A violated invariant is reported as
an error and raises `SceneFlowEditorValidationException`.

## SubScenes

A streaming scene may own several SubScenes. A SubScene uses the same lease and lifecycle capabilities as a
streaming scene, is loaded and unloaded by its owner's lifecycle, never changes the Active Scene and must be
unloaded before its owner.
