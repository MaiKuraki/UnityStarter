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
    /// Scene lease provider over an AssetManagement scene capability. Every load is additive and the returned
    /// lease is already activated on the provider side, because the flow makes the scene active right after the
    /// load. A provider load cannot be aborted once started, so a cancellation observed after the load began
    /// still waits for the provider terminal state and releases the acquired handle through the authoritative
    /// unload path before the cancellation surfaces.
    /// </summary>
    public sealed class AssetManagementSceneLeaseProvider : ISceneLeaseProvider
    {
        private readonly IAssetSceneLoader sceneLoader;
        private readonly ISceneTransitionProgressSink progressSink;
        private readonly int ownerThreadID;

        /// <param name="progressSink">
        /// Optional load progress observer. The port carries no progress channel, so a host that wants provider
        /// load progress injects its own sink; without one the provider awaits the terminal state directly.
        /// </param>
        public AssetManagementSceneLeaseProvider(
            IAssetSceneLoader sceneLoader,
            ISceneTransitionProgressSink progressSink = null)
        {
            this.sceneLoader = sceneLoader ?? throw new ArgumentNullException(nameof(sceneLoader));
            this.progressSink = progressSink;
            ownerThreadID = Thread.CurrentThread.ManagedThreadId;
        }

        public async UniTask<ISceneLease> LoadAsync(SceneLoadRequest request, CancellationToken cancellationToken)
        {
            GuardOwnerThread();

            // Cancellation is honoured only before provider mutation starts; a native scene load that already
            // began has to reach its terminal state before the acquired handle can be released.
            cancellationToken.ThrowIfCancellationRequested();

            ISceneHandle handle = sceneLoader.LoadSceneAsync(
                request.SceneID,
                new LoadSceneParameters(LoadSceneMode.Additive),
                SceneActivationMode.ActivateOnLoad,
                bucket: request.Bucket,
                tag: request.Tag,
                owner: request.Owner);

            if (handle == null)
            {
                throw new InvalidOperationException(
                    "The asset scene loader returned no handle for scene '" + request.SceneID + "'.");
            }

            try
            {
                await AwaitProviderLoadAsync(handle, request.SceneID);
                cancellationToken.ThrowIfCancellationRequested();

                Scene scene = handle.Scene;
                if (!UnitySceneApiCompat.IsLoaded(scene))
                {
                    throw new InvalidOperationException(
                        "The asset scene loader did not produce a loaded scene for '" + request.SceneID + "'.");
                }

                return new AssetManagementSceneLease(sceneLoader, handle, request.SceneID, scene);
            }
            catch (Exception acquisitionFailure)
            {
                await ReleaseAcquisitionAsync(handle, acquisitionFailure);
                throw;
            }
        }

        private async UniTask AwaitProviderLoadAsync(ISceneHandle handle, string sceneID)
        {
            if (progressSink == null)
            {
                await handle.Task;
                return;
            }

            while (!handle.IsDone)
            {
                ReportProgress(sceneID, handle.Progress);
                await UniTask.Yield();
            }

            await handle.Task;
            ReportProgress(sceneID, 1f);
        }

        private void ReportProgress(string sceneID, float value)
        {
            // Provider progress is observational; clamping keeps a provider that reports NaN or an out-of-range
            // value from faulting the transition through the validated progress contract.
            float normalized = float.IsNaN(value) ? 0f : (value < 0f ? 0f : (value > 1f ? 1f : value));
            SceneTransitionProgress progress = new SceneTransitionProgress(
                sceneID,
                SceneFlowState.Commit,
                normalized);
            progressSink.Report(in progress);
        }

        private async UniTask ReleaseAcquisitionAsync(ISceneHandle handle, Exception acquisitionFailure)
        {
            try
            {
                await sceneLoader.UnloadSceneAsync(handle, CancellationToken.None);
                handle.Dispose();
            }
            catch (Exception cleanupFailure)
            {
                throw new AggregateException(
                    "Scene acquisition failed and deterministic cleanup also failed.",
                    acquisitionFailure,
                    cleanupFailure);
            }
        }

        private void GuardOwnerThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != ownerThreadID)
            {
                throw new InvalidOperationException(
                    "Scene leases must be acquired on the thread that created the provider.");
            }
        }
    }
}
#endif
