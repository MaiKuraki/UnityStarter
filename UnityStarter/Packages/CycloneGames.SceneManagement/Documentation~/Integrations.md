# Integrations

English | [简体中文](Integrations.SCH.md) | [SceneManagement](../README.md)

Optional integrations live in their own assemblies. Each one pairs `defineConstraints` with `versionDefines` and
wraps its sources in the same macro, so it does not compile while its dependency is absent.

- `Integrations.AssetManagement`: `CYCLONEGAMES_HAS_ASSETMANAGEMENT`, bound to
  `com.cyclone-games.asset-management` `[1.0.0,2.0.0)`.
- `Integrations.Logging`: `CYCLONEGAMES_HAS_LOGGING`, bound to `com.cyclone-games.logging`, any version.
- `Integrations.VContainer`: `CYCLONEGAMES_HAS_VCONTAINER`, bound to `jp.hadashikick.vcontainer`, any version.

## AssetManagement

`AssetManagementSceneLeaseProvider` implements `ISceneLeaseProvider` over an `IAssetSceneLoader`:

```csharp
var provider = new AssetManagementSceneLeaseProvider(assetSceneLoader);
```

- Every load is additive and uses `SceneActivationMode.ActivateOnLoad`, so the returned lease is already activated.
- `bucket`, `tag` and `owner` of the `SceneLoadRequest` pass through unchanged.
- Cancellation is honoured only before the provider call starts; a load that already began reaches its terminal
  state, the handle is released through the authoritative unload path and the cancellation then surfaces.
- An optional `ISceneTransitionProgressSink` receives provider load progress.

`AssetManagementSceneLease` is not disposable: `UnloadAsync` performs the provider unload first, a failed unload
keeps the handle reachable for a retry, and a repeated release does not re-enter the provider.

## Logging

`LoggingSceneFlowDiagnostics` adapts `ISceneFlowDiagnostics` to an explicitly injected `ILogWriter`. It holds no flow
state, never drops a record and never throws; a port exception is forwarded as an exception record and a missing
exception is still reported as a plain record. `Succeeded` and `CancelledPreCommit` map to info,
`ConcurrentTransition` to warning, `Failed` to error.

## VContainer

`SceneScope` creates a child scope from a caller supplied parent resolver and installer. `Release` disposes the
scope exactly once and throws from another thread; `Resolver` fails closed after the release. The type implements
neither `IDisposable` nor `ISceneLifecycle`.

## Another provider

Replacing the asset provider means replacing one `ISceneLeaseProvider` implementation; the flow does not change.

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;
using UnityEngine.SceneManagement;

namespace Game.SceneFlow
{
    public sealed class BuiltInSceneLeaseProvider : ISceneLeaseProvider
    {
        public async UniTask<ISceneLease> LoadAsync(SceneLoadRequest request, CancellationToken cancellationToken)
        {
            AsyncOperation operation = SceneManager.LoadSceneAsync(request.SceneID, LoadSceneMode.Additive);
            await operation.ToUniTask(cancellationToken: cancellationToken);
            Scene scene = SceneManager.GetSceneByName(request.SceneID);
            return new BuiltInSceneLease(request.SceneID, scene);
        }

        private sealed class BuiltInSceneLease : ISceneLease
        {
            private readonly Scene scene;

            internal BuiltInSceneLease(string sceneID, Scene scene)
            {
                SceneID = sceneID;
                this.scene = scene;
            }

            public string SceneID { get; }

            public Scene Scene => scene;

            public bool IsLoaded => scene.IsValid() && scene.isLoaded;

            public async UniTask UnloadAsync(CancellationToken cancellationToken)
            {
                AsyncOperation operation = SceneManager.UnloadSceneAsync(scene);
                await operation.ToUniTask(cancellationToken: cancellationToken);
            }
        }
    }
}
```
