#if CYCLONEGAMES_HAS_ASSETMANAGEMENT
using System;
using System.Threading;

using Cysharp.Threading.Tasks;

using UnityEngine.SceneManagement;

using CycloneGames.AssetManagement.Runtime;
using CycloneGames.SceneManagement.Runtime;

namespace CycloneGames.SceneManagement.Integrations.AssetManagement
{
    /// <summary>
    /// Ownership handle over one provider scene. It is deliberately not disposable: the provider keeps the
    /// authoritative handle, so releasing goes through the provider unload path and only then drops the caller
    /// wrapper ownership. A failed unload keeps the handle reachable so the flow can retry.
    /// </summary>
    internal sealed class AssetManagementSceneLease : ISceneLease
    {
        private readonly IAssetSceneLoader sceneLoader;
        private readonly ISceneHandle handle;
        private readonly Scene scene;
        private readonly int ownerThreadID;

        private bool released;

        internal AssetManagementSceneLease(
            IAssetSceneLoader sceneLoader,
            ISceneHandle handle,
            string sceneID,
            Scene scene)
        {
            this.sceneLoader = sceneLoader;
            this.handle = handle;
            this.scene = scene;
            SceneID = sceneID;
            ownerThreadID = Thread.CurrentThread.ManagedThreadId;
        }

        public string SceneID { get; }

        public Scene Scene => scene;

        /// <summary>
        /// Re-read from the engine on every access, so a scene unloaded outside this lease reads as not loaded.
        /// </summary>
        public bool IsLoaded => !released && UnitySceneApiCompat.IsLoaded(scene);

        public async UniTask UnloadAsync(CancellationToken cancellationToken)
        {
            if (Thread.CurrentThread.ManagedThreadId != ownerThreadID)
            {
                throw new InvalidOperationException(
                    "A scene lease must be released on the thread that created it.");
            }

            if (released)
            {
                // The authoritative unload already completed; a repeated release must not re-enter the provider.
                return;
            }

            await sceneLoader.UnloadSceneAsync(handle, cancellationToken);

            released = true;
            handle.Dispose();
        }
    }
}
#endif
