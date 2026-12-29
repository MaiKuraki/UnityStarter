using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.Logging;
using CycloneGames.SceneManagement.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Samples.SceneFlowDemo
{
    /// <summary>
    /// Streaming scene lifecycle of the demo. Every phase writes to the sample log so the ordering of a
    /// transition is visible. A lifecycle constructed with a sub scene ID owns one SubScene: it loads the
    /// SubScene during initialize and unloads it during exit, before the flow unloads the streaming scene.
    /// </summary>
    public sealed class SceneFlowDemoSceneLifecycle : ISceneLifecycle
    {
        private static readonly LogChannel Log = SceneManagementSamplesLog.Channel;

        private readonly string sceneID;
        private readonly string subSceneID;
        private readonly ISceneLeaseProvider leaseProvider;

        private ISceneLease subSceneLease;

        public SceneFlowDemoSceneLifecycle(
            string sceneID,
            ISceneLeaseProvider leaseProvider = null,
            string subSceneID = null)
        {
            this.sceneID = sceneID;
            this.leaseProvider = leaseProvider;
            this.subSceneID = subSceneID;
        }

        public async UniTask OnInitializeAsync(
            ISceneLease lease,
            ISceneTransitionProgressSink progress,
            CancellationToken cancellationToken)
        {
            var marker = new GameObject(sceneID + "-Marker");
            SceneManager.MoveGameObjectToScene(marker, lease.Scene);
            Log.Info("initialize " + sceneID);

            if (subSceneID != null && leaseProvider != null)
            {
                // A SubScene never changes the Active Scene; the streaming scene stays the active one.
                subSceneLease = await leaseProvider.LoadAsync(
                    new SceneLoadRequest(subSceneID, bucket: "SubScene." + sceneID),
                    cancellationToken);
                Log.Info("sub scene loaded " + subSceneID);
            }

            progress.Report(new SceneTransitionProgress(lease.SceneID, SceneFlowState.Commit, 1f));
        }

        public UniTask OnEnterAsync(ISceneLease lease, CancellationToken cancellationToken)
        {
            Log.Info("enter " + sceneID);
            return UniTask.CompletedTask;
        }

        public async UniTask OnExitAsync(ISceneLease lease, CancellationToken cancellationToken)
        {
            Log.Info("exit " + sceneID);

            if (subSceneLease != null)
            {
                // SubScenes unload before the streaming scene itself.
                await subSceneLease.UnloadAsync(cancellationToken);
                subSceneLease = null;
                Log.Info("sub scene unloaded " + subSceneID);
            }
        }

        public UniTask OnFinalizeAsync(ISceneLease lease, CancellationToken cancellationToken)
        {
            Log.Info("finalize " + sceneID);
            return UniTask.CompletedTask;
        }
    }
}
