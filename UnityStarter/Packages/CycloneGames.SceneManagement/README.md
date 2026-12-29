# CycloneGames.SceneManagement

English | [简体中文](README.SCH.md)

Provider-neutral scene flow foundation for Unity. `SceneFlow` switches one streaming scene at a time while a
persistent scene stays loaded; asset providers, transition UI and scene policies come from the host project through
ports.

## Features

- One transition at a time, with a cancellable pre-commit phase and a non-interruptible commit phase. A failed
  commit step releases what the transition acquired in reverse order and ends on the persistent scene with a
  restored mask.
- Persistent scene guarantee: at least one persistent scene is loaded at every moment, and a streaming scene never
  unloads it.
- Explicit scene leases: `ISceneLeaseProvider` loads additively and returns an activated lease; release goes
  through the provider unload path.
- Active Scene policy: the flow re-applies the persistent scene before unloading and the target scene after
  loading.
- Non-generic ports, so hot-update assemblies implement them without AOT generic instantiation; state changes are
  guarded to the creating thread.
- Optional integrations for AssetManagement, Logging and VContainer in separate assemblies gated by define
  constraints and version defines.
- Editor scene setup validation that fails closed on every violated invariant.
- The core runtime depends on `com.cysharp.unitask` and Unity core modules only; the package owns no lighting assets
  and never writes `RenderSettings`.

## Installation and dependencies

Install `com.cyclone-games.scene-management` with UniTask. For an embedded installation, keep the package directory
in the project under `Packages/`. For an external installation, configure the package source in the host manifest.
Check package.json for dependency versions.

### Core assemblies

- `CycloneGames.SceneManagement.Runtime` (`autoReferenced: false`): ports, flow, diagnostics and the Unity API shim.
- `CycloneGames.SceneManagement.Editor` (`includePlatforms: ["Editor"]`, `autoReferenced: true`): scene setup
  validation.
- `CycloneGames.SceneManagement.Integrations.AssetManagement`, `.Integrations.Logging`, `.Integrations.VContainer`
  (`autoReferenced: false`): optional integrations, each gated by `CYCLONEGAMES_HAS_<X>`.

A consuming assembly must list `CycloneGames.SceneManagement.Runtime` in its asmdef `references`.

## Quick start

1. Register one `ISceneLifecycle` per scene ID in an `ISceneLifecycleRegistry`.
2. Create the flow in the composition root and ensure the persistent scene once.
3. Switch with `SwitchToAsync` and read `LastResult`.

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;

var options = new SceneFlowOptions(PersistentSceneMode.RuntimeEmpty, null);
var rootHost = new SceneRootHost();
var persistent = new PersistentSceneProvider(options, leaseProvider, rootHost, diagnostics);
var flow = new SceneFlow(
    leaseProvider,
    persistent,
    lifecycleRegistry,
    presenter,
    memoryReclaim,
    diagnostics,
    options);

await persistent.EnsureAsync(cancellationToken);
SceneTransitionResult result = await flow.SwitchToAsync("title", cancellationToken);
```

## Concepts

- `PersistentScene`: fallback scene that is never unloaded during a session and stays lighting neutral.
- `StreamingScene`: switchable large scene; at most one is active at a time.
- `SubScene`: layered content owned by one streaming scene; it never changes the Active Scene and unloads before
  its owner.
- Lease: explicit ownership of one provider scene handle.

## Lifecycle and threading

PreCommit shows the mask and validates; Commit releases the current scene, reclaims memory, loads the target and
enters it. A second call during a transition returns `ConcurrentTransition`. State is mutated only on the creating
thread; the read-only properties are unguarded and never throw.

## Diagnostics and limits

`ISceneFlowDiagnostics` observes transitions and port exceptions without changing flow state. The package performs
no memory snapshots, no threshold decisions and no resource caching; the memory reclaim port is a no-op by default.
Performance conclusions require a Player build on target hardware.

## Validation

- `CycloneGames.SceneManagement.Tests.Editor`
- `CycloneGames.SceneManagement.Editor.Tests.Editor`
- `CycloneGames.SceneManagement.Tests.PlayMode`

Optional integration and performance test assemblies compile only while their dependency package is installed.
`Tools > CycloneGames > SceneManagement > Validate Open Scene Setup` validates the open scene setup.

## Documentation

- [Overview](Documentation~/Overview.md)
- [Architecture](Documentation~/Architecture.md)
- [Lifecycle and commit](Documentation~/LifecycleAndCommit.md)
- [Persistent scene and Active Scene](Documentation~/PersistentSceneAndActiveScene.md)
- [Ports](Documentation~/Ports.md)
- [Integrations](Documentation~/Integrations.md)
- [Migration](Documentation~/Migration.md)
- [概览](Documentation~/Overview.SCH.md)
