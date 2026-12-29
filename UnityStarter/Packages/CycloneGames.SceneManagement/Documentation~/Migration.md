# Migration

English | [简体中文](Migration.SCH.md) | [SceneManagement](../README.md)

The package must be resolvable and the consuming assembly must reference
`CycloneGames.SceneManagement.Runtime`.

## 1. Build the composition root

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;

namespace Game.Composition
{
    public sealed class SceneFlowComposition
    {
        private readonly SceneFlow sceneFlow;
        private readonly PersistentSceneProvider persistentSceneProvider;

        public SceneFlowComposition(
            ISceneLeaseProvider leaseProvider,
            ISceneLifecycleRegistry lifecycleRegistry,
            ISceneTransitionPresenter presenter,
            ISceneMemoryReclaim memoryReclaim,
            ISceneFlowDiagnostics diagnostics)
        {
            var options = new SceneFlowOptions(PersistentSceneMode.RuntimeEmpty, null);
            var rootHost = new SceneRootHost();
            persistentSceneProvider = new PersistentSceneProvider(options, leaseProvider, rootHost, diagnostics);
            sceneFlow = new SceneFlow(
                leaseProvider,
                persistentSceneProvider,
                lifecycleRegistry,
                presenter,
                memoryReclaim,
                diagnostics,
                options);
        }

        public UniTask EnsurePersistentSceneAsync(CancellationToken cancellationToken)
        {
            return persistentSceneProvider.EnsureAsync(cancellationToken);
        }

        public UniTask<SceneTransitionResult> EnterTitleAsync(CancellationToken cancellationToken)
        {
            return sceneFlow.SwitchToAsync("title", cancellationToken);
        }
    }
}
```

## 2. Register one lifecycle per scene ID

A transition fails with `LifecycleNotRegistered` when the target ID has no lifecycle. `Register` returns false for
a duplicate ID.

## 3. Supply the project ports

- Presenter: binds the loading mask, input lock and progress. `ShowAsync` makes the mask opaque and locks input,
  `HideAsync` lifts it, `RecoverAsync` restores the UI after a failure. A presenter failure is a transition
  failure.
- Memory reclaim: the default is a no-op; a project policy calls `Resources.UnloadUnusedAssets` and applies a
  collection strategy measured on the target device.
- Diagnostics: `NullSceneFlowDiagnostics` until a logging integration is wired.

## 4. Replace ad-hoc loads

Replace direct `SceneManager.LoadScene` calls with `SwitchToAsync` and remove manual unloads and manual
`SetActiveScene` calls; the flow owns both.

## 5. Adopt a boot scene

1. Create the provider with `PersistentSceneMode.AdoptActive`.
2. Call `EnsureAsync` so the active boot scene becomes the temporary persistent scene.
3. Call `ReplaceAsync`, which establishes the steady scene first and unloads the borrowed one afterwards.
4. Migrate persistent service roots through `SceneRootHost`.

## 6. Dedicated server

A headless entry creates the persistent scene and loads server streaming scenes with
`NullSceneTransitionPresenter` and `NullSceneMemoryReclaim`. No UI scene is loaded and no UI input is subscribed.

## 7. AOT and hot update

The runtime and integration assemblies are AOT, because a boot phase needs scene switching before hot-update
assemblies exist. Project policies are implemented by hot-update code behind the ports; AOT never references
hot-update members.

## 8. Validate the editor scene setup

Create the editor validation profile, declare the roles and run
`Tools > CycloneGames > SceneManagement > Validate Open Scene Setup`.

## Checklist

- The composition root owns `SceneFlow`, `PersistentSceneProvider`, `SceneRootHost` and the registry.
- Every scene ID used by `SwitchToAsync` has a registered lifecycle.
- No code unloads a streaming scene or sets the Active Scene behind the flow.
- The persistent scene stays lighting neutral and the editor validation passes.
