using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Owns the persistent scene for the whole session. The held scene is re-validated against the engine on
    /// every read, so an external unload turns <see cref="HasPersistentScene"/> false immediately instead of
    /// leaving the flow with a stale guard. A replacement establishes the new scene before the old one is
    /// unloaded, which keeps at least one persistent scene loaded at every moment.
    /// </summary>
    public sealed class PersistentSceneProvider : IPersistentSceneProvider
    {
        private const string RuntimeEmptySceneName = "CycloneGames.PersistentScene";

        private readonly SceneFlowOptions options;
        private readonly ISceneLeaseProvider leaseProvider;
        private readonly SceneRootHost rootHost;
        private readonly ISceneFlowDiagnostics diagnostics;
        private readonly int ownerThreadID;

        private Scene persistentScene;
        private ISceneLease persistentLease;
        private PersistentSceneMode currentMode;

        public PersistentSceneProvider(
            SceneFlowOptions options,
            ISceneLeaseProvider leaseProvider,
            SceneRootHost rootHost,
            ISceneFlowDiagnostics diagnostics)
        {
            this.options = options;
            this.leaseProvider = leaseProvider ?? throw new ArgumentNullException(nameof(leaseProvider));
            this.rootHost = rootHost ?? throw new ArgumentNullException(nameof(rootHost));
            this.diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
            ownerThreadID = Thread.CurrentThread.ManagedThreadId;
            currentMode = options.Mode;
        }

        /// <summary>
        /// Mode that produced the persistent scene currently held, or the configured mode while none exists.
        /// </summary>
        public PersistentSceneMode Mode => currentMode;

        public bool HasPersistentScene => UnitySceneApiCompat.IsLoaded(persistentScene);

        public Scene PersistentScene => HasPersistentScene ? persistentScene : default(Scene);

        public async UniTask EnsureAsync(CancellationToken cancellationToken)
        {
            GuardMainThread();

            if (HasPersistentScene)
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();
            await ReleaseStaleLeaseAsync();
            await EstablishAsync(options.Mode, cancellationToken);
        }

        public async UniTask ReplaceAsync(CancellationToken cancellationToken)
        {
            GuardMainThread();

            PersistentSceneMode targetMode = ResolveReplacementMode();
            if (!HasPersistentScene)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await ReleaseStaleLeaseAsync();
                await EstablishAsync(targetMode, cancellationToken);
                return;
            }

            if (currentMode == targetMode)
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            Scene previousScene = persistentScene;
            ISceneLease previousLease = persistentLease;
            PersistentSceneMode previousMode = currentMode;

            await EstablishAsync(targetMode, cancellationToken);

            // The replacement already is the persistent scene, so a failure here can never leave the session
            // without one; the previous scene stays loaded and the caller decides whether to retry.
            await UnloadHeldAsync(previousScene, previousLease, previousMode);
        }

        public async UniTask ReleaseAsync(CancellationToken cancellationToken)
        {
            GuardMainThread();

            if (!HasPersistentScene && persistentLease == null)
            {
                rootHost.Detach();
                ClearState();
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            Scene scene = persistentScene;
            ISceneLease lease = persistentLease;
            PersistentSceneMode mode = currentMode;

            await UnloadHeldAsync(scene, lease, mode);

            rootHost.Detach();
            ClearState();
        }

        private async UniTask EstablishAsync(PersistentSceneMode mode, CancellationToken cancellationToken)
        {
            Scene newScene;
            ISceneLease newLease = null;

            switch (mode)
            {
                case PersistentSceneMode.RuntimeEmpty:
                    newScene = UnitySceneApiCompat.CreateScene(RuntimeEmptySceneName);
                    break;
                case PersistentSceneMode.ProjectScene:
                    newLease = await leaseProvider.LoadAsync(
                        new SceneLoadRequest(options.PersistentSceneID),
                        cancellationToken);
                    if (newLease == null)
                    {
                        throw new InvalidOperationException(
                            "The lease provider returned no lease for the persistent scene.");
                    }

                    newScene = newLease.Scene;
                    break;
                case PersistentSceneMode.AdoptActive:
                    newScene = UnitySceneApiCompat.GetActiveScene();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(mode), "Unknown persistent scene mode.");
            }

            if (!UnitySceneApiCompat.IsLoaded(newScene))
            {
                await RollbackAcquisitionAsync(newScene, newLease, mode);
                throw new InvalidOperationException("The persistent scene could not be established as a loaded scene.");
            }

            try
            {
                rootHost.Attach(newScene);
            }
            catch (Exception exception)
            {
                diagnostics.OnPortException(
                    newScene.name,
                    SceneFailureCode.PersistentSceneEnsureFailed,
                    exception);
                await RollbackAcquisitionAsync(newScene, newLease, mode);
                throw;
            }

            persistentScene = newScene;
            persistentLease = newLease;
            currentMode = mode;
        }

        private async UniTask RollbackAcquisitionAsync(Scene scene, ISceneLease lease, PersistentSceneMode mode)
        {
            if (mode == PersistentSceneMode.AdoptActive)
            {
                // An adopted scene was never acquired here, so a rollback must leave it loaded.
                return;
            }

            try
            {
                await UnloadHeldAsync(scene, lease, mode);
            }
            catch (Exception exception)
            {
                diagnostics.OnPortException(
                    scene.name,
                    SceneFailureCode.PersistentSceneEnsureFailed,
                    exception);
            }
        }

        private async UniTask ReleaseStaleLeaseAsync()
        {
            if (persistentLease == null)
            {
                return;
            }

            // The reference is dropped only after the authoritative unload succeeds, so a failed release can
            // be retried instead of leaking provider side tracking.
            await persistentLease.UnloadAsync(CancellationToken.None);
            persistentLease = null;
        }

        private static async UniTask UnloadHeldAsync(Scene scene, ISceneLease lease, PersistentSceneMode mode)
        {
            if (mode == PersistentSceneMode.ProjectScene)
            {
                await lease.UnloadAsync(CancellationToken.None);
                return;
            }

            if (!UnitySceneApiCompat.IsLoaded(scene))
            {
                return;
            }

            // A native unload cannot be stopped once started, so cancellation is honoured by the callers
            // before this point and the started unload always runs to completion.
            await UnitySceneApiCompat.UnloadSceneAsync(scene, CancellationToken.None);
        }

        private PersistentSceneMode ResolveReplacementMode()
        {
            // AdoptActive is a boot time borrow, so a replacement always lands on the steady mode.
            return options.Mode == PersistentSceneMode.AdoptActive
                ? PersistentSceneMode.RuntimeEmpty
                : options.Mode;
        }

        private void ClearState()
        {
            persistentScene = default(Scene);
            persistentLease = null;
            currentMode = options.Mode;
        }

        private void GuardMainThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != ownerThreadID)
            {
                throw new InvalidOperationException(
                    "Persistent scene state must be mutated on the thread that created the provider.");
            }
        }
    }
}
