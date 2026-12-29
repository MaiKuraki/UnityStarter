# Architecture

English | [简体中文](Architecture.SCH.md) | [SceneManagement](../README.md)

## Scene layers

- `PersistentScene`: fallback scene that is never unloaded during a session and stays lighting neutral.
- `StreamingScene`: switchable large scene; at most one is active at a time.
- `SubScene`: layered content owned by one streaming scene; it never changes the Active Scene and unloads before
  its owner.

## Components

```mermaid
flowchart TD
    App["Composition root (AOT)"] --> Flow["SceneFlow<br/>one transition at a time, two-phase cancel, commit point"]
    Flow --> Persistent["IPersistentSceneProvider"]
    Flow --> Lease["ISceneLeaseProvider"]
    Flow --> Life["ISceneLifecycleRegistry"]
    Flow --> Pres["ISceneTransitionPresenter"]
    Flow --> Mem["ISceneMemoryReclaim"]
    Flow --> Diag["ISceneFlowDiagnostics"]
    Lease --> AM["Integrations.AssetManagement"]
    Persistent --> Host["SceneRootHost"]
    Life --> Hot["Project policies (hot-update allowed)"]
    Pres --> Hot
    Mem --> Hot
```

`SceneFlow` is the only entry point that mutates transition state. Every other type either answers a question
about the current state or performs one step of a transition on behalf of the flow.

## Engine access

- Flow logic reaches the engine through `Runtime/Internal/UnitySceneApiCompat.cs` only.
- The shim compares scenes through `Scene` equality, creates and unloads scenes, switches the Active Scene and
  waits for one rendered frame on the UniTask player loop.
- `Runtime/Flow` allows one internal engine seam (`ISceneFlowEngine`); its default implementation calls the shim
  and the Active Scene policy.

## Ownership and threading

- A lease owns the provider handle of one scene; release goes through the provider unload path.
- `SceneRootHost`, `SceneLifecycleRegistry` and `SceneFlow` are owned by the composition root and released
  explicitly.
- State changes are confined to the creating thread and guarded explicitly.
- The package holds no mutable static state.

## Assembly boundaries

- The runtime assembly carries ports, flow, diagnostics and the shim; it is not auto-referenced.
- The Editor assembly carries the scene setup validation and is Editor only.
- Each optional integration is a separate assembly gated by a define constraint paired with a version define.
- Each test scope is a separate assembly; references outside this package are gated the same way.
