using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Samples.SceneFlowDemo
{
    /// <summary>
    /// Lease provider that materialises a streaming scene at runtime instead of loading an asset, so the demo
    /// needs no scene assets, no build settings entry and no address. A project replaces this with the
    /// AssetManagement provider or its own provider; the flow does not change.
    /// </summary>
    public sealed class SceneFlowDemoSceneLeaseProvider : ISceneLeaseProvider
    {
        public async UniTask<ISceneLease> LoadAsync(SceneLoadRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Scene scene = SceneManager.CreateScene(request.SceneID);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                throw new InvalidOperationException(
                    "The demo provider could not create a loaded scene for '" + request.SceneID + "'.");
            }

            if (cancellationToken.IsCancellationRequested)
            {
                // A scene that was already created must be released before the cancellation surfaces, otherwise
                // the session keeps a scene nobody owns.
                await SceneManager.UnloadSceneAsync(scene).ToUniTask(cancellationToken: CancellationToken.None);
                cancellationToken.ThrowIfCancellationRequested();
            }

            return new DemoSceneLease(request.SceneID, scene);
        }

        private sealed class DemoSceneLease : ISceneLease
        {
            private readonly Scene scene;
            private readonly int ownerThreadID;
            private bool released;

            internal DemoSceneLease(string sceneID, Scene scene)
            {
                SceneID = sceneID;
                this.scene = scene;
                ownerThreadID = Thread.CurrentThread.ManagedThreadId;
            }

            public string SceneID { get; }

            public Scene Scene => scene;

            public bool IsLoaded => !released && scene.IsValid() && scene.isLoaded;

            public async UniTask UnloadAsync(CancellationToken cancellationToken)
            {
                if (Thread.CurrentThread.ManagedThreadId != ownerThreadID)
                {
                    throw new InvalidOperationException(
                        "A scene lease must be released on the thread that created it.");
                }

                if (released)
                {
                    return;
                }

                await SceneManager.UnloadSceneAsync(scene).ToUniTask(cancellationToken: cancellationToken);
                released = true;
            }
        }
    }
}
