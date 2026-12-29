using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace CycloneGames.SceneManagement.Runtime
{
    /// <summary>
    /// Streaming scene transition; only one runs at a time. PreCommit shows the mask and validates without touching any
    /// loaded scene, so a cancellation or a rejected validation leaves the current streaming scene and its
    /// lease untouched. The commit point is the moment every validation passed: from there on external
    /// cancellation is ignored and every port call receives a non cancellable token, because a native unload
    /// or load that already started cannot be stopped and a half finished transition would leave the session
    /// with two streaming scenes or with none. A failed commit step releases what this transition acquired in
    /// reverse order and always ends on the persistent scene with a restored mask.
    /// </summary>
    public sealed class SceneFlow
    {
        private readonly ISceneLeaseProvider leaseProvider;
        private readonly IPersistentSceneProvider persistentSceneProvider;
        private readonly ISceneLifecycleRegistry lifecycleRegistry;
        private readonly ISceneTransitionPresenter presenter;
        private readonly ISceneMemoryReclaim memoryReclaim;
        private readonly ISceneFlowDiagnostics diagnostics;
        private readonly ISceneFlowEngine engine;
        private readonly int ownerThreadID;

        private SceneFlowState state;
        private string currentStreamingSceneID = string.Empty;
        private ISceneLease currentLease;
        private ISceneLifecycle currentLifecycle;
        private SceneTransitionResult lastResult;

        public SceneFlow(
            ISceneLeaseProvider leaseProvider,
            IPersistentSceneProvider persistentSceneProvider,
            ISceneLifecycleRegistry lifecycleRegistry,
            ISceneTransitionPresenter presenter,
            ISceneMemoryReclaim memoryReclaim,
            ISceneFlowDiagnostics diagnostics,
            SceneFlowOptions options)
            : this(
                leaseProvider,
                persistentSceneProvider,
                lifecycleRegistry,
                presenter,
                memoryReclaim,
                diagnostics,
                options,
                new UnitySceneFlowEngine())
        {
        }

        /// <summary>
        /// The engine seam exists so a transition stays drivable where the editor cannot activate a scene or
        /// pump the player loop. It is internal on purpose: the public entry keeps the frozen port list.
        /// </summary>
        internal SceneFlow(
            ISceneLeaseProvider leaseProvider,
            IPersistentSceneProvider persistentSceneProvider,
            ISceneLifecycleRegistry lifecycleRegistry,
            ISceneTransitionPresenter presenter,
            ISceneMemoryReclaim memoryReclaim,
            ISceneFlowDiagnostics diagnostics,
            SceneFlowOptions options,
            ISceneFlowEngine engine)
        {
            this.leaseProvider = leaseProvider ?? throw new ArgumentNullException(nameof(leaseProvider));
            this.persistentSceneProvider = persistentSceneProvider
                ?? throw new ArgumentNullException(nameof(persistentSceneProvider));
            this.lifecycleRegistry = lifecycleRegistry ?? throw new ArgumentNullException(nameof(lifecycleRegistry));
            this.presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
            this.memoryReclaim = memoryReclaim ?? throw new ArgumentNullException(nameof(memoryReclaim));
            this.diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
            this.engine = engine ?? throw new ArgumentNullException(nameof(engine));

            // The immutable options type is the single validation point for the mode and persistent scene ID
            // combination, so the flow re-runs it instead of duplicating the rules. The persistent scene itself
            // stays owned by the provider, so the flow keeps no copy of the decision.
            _ = new SceneFlowOptions(options.Mode, options.PersistentSceneID);

            ownerThreadID = Thread.CurrentThread.ManagedThreadId;
            state = SceneFlowState.Idle;
        }

        /// <summary>
        /// True while a transition owns the flow. State is mutated only by <see cref="SwitchToAsync"/>, which is
        /// guarded to the creating thread; this property is unguarded and never throws, so a read from another
        /// thread is not guaranteed to agree with the other read-only properties.
        /// </summary>
        public bool IsTransitioning => state != SceneFlowState.Idle;

        /// <summary>
        /// Current phase of the transition, read with the same unguarded semantics as
        /// <see cref="IsTransitioning"/>.
        /// </summary>
        public SceneFlowState State => state;

        /// <summary>
        /// Empty while no streaming scene is held, which is the initial state and the state after a fallback
        /// that already unloaded the previous streaming scene. Read with the same unguarded semantics as
        /// <see cref="IsTransitioning"/>.
        /// </summary>
        public string CurrentStreamingSceneID => currentStreamingSceneID;

        /// <summary>
        /// Result of the last transition this flow accepted. It carries <see cref="SceneTransitionStatus.None"/>
        /// until the first transition finishes, so reading it before any transition never reports success. The
        /// value is copied without a guard: a cross thread read may observe a mix of two results.
        /// </summary>
        public SceneTransitionResult LastResult => lastResult;

        public UniTask<SceneTransitionResult> SwitchToAsync(string sceneID, CancellationToken cancellationToken)
        {
            GuardOwnerThread();

            if (string.IsNullOrWhiteSpace(sceneID))
            {
                throw new ArgumentException(
                    "Scene ID must not be null, empty or whitespace.",
                    nameof(sceneID));
            }

            if (state != SceneFlowState.Idle)
            {
                // The rejection must not allocate a state machine or a closure, so it returns before any async
                // body runs and leaves the running transition, its lease and the mask untouched.
                return UniTask.FromResult(new SceneTransitionResult(
                    SceneTransitionStatus.ConcurrentTransition,
                    SceneFailureCode.None,
                    sceneID));
            }

            state = SceneFlowState.PreCommit;
            return TransitionAsync(sceneID, cancellationToken);
        }

        private async UniTask<SceneTransitionResult> TransitionAsync(
            string targetSceneID,
            CancellationToken cancellationToken)
        {
            try
            {
                diagnostics.OnTransitionStarted(targetSceneID);

                // The mask is shown before any validation so every exit path from PreCommit has a symmetric
                // hide or recover, including a token that is already cancelled when the call arrives.
                try
                {
                    await presenter.ShowAsync(targetSceneID, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return await CancelPreCommitAsync(targetSceneID);
                }
                catch (Exception exception)
                {
                    diagnostics.OnPortException(targetSceneID, SceneFailureCode.PresenterShowFailed, exception);
                    return await RejectPreCommitAsync(targetSceneID, SceneFailureCode.PresenterShowFailed);
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    return await CancelPreCommitAsync(targetSceneID);
                }

                if (!lifecycleRegistry.TryGet(targetSceneID, out ISceneLifecycle targetLifecycle))
                {
                    return await RejectPreCommitAsync(targetSceneID, SceneFailureCode.LifecycleNotRegistered);
                }

                if (!persistentSceneProvider.HasPersistentScene)
                {
                    return await RejectPreCommitAsync(targetSceneID, SceneFailureCode.PersistentSceneMissing);
                }

                if (string.Equals(targetSceneID, currentStreamingSceneID, StringComparison.Ordinal))
                {
                    return await RejectPreCommitAsync(targetSceneID, SceneFailureCode.StreamingSceneAlreadyActive);
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    return await CancelPreCommitAsync(targetSceneID);
                }

                string previousSceneID = currentStreamingSceneID;
                ISceneLease previousLease = currentLease;
                ISceneLifecycle previousLifecycle = currentLifecycle;

                diagnostics.OnCommitPointReached(targetSceneID);
                state = SceneFlowState.Commit;

                // Every segment reports the first failure code it hit and the flow short circuits on it, so a
                // failed step can never be followed by a step that assumes the previous one succeeded.
                SceneFailureCode failureCode = await ReleaseCurrentAsync(
                    targetSceneID,
                    previousSceneID,
                    previousLease,
                    previousLifecycle);

                if (failureCode != SceneFailureCode.None)
                {
                    return await RecoverAsync(targetSceneID, failureCode, null, targetLifecycle);
                }

                TargetAcquisition acquisition = await AcquireTargetAsync(targetSceneID);
                if (acquisition.FailureCode != SceneFailureCode.None)
                {
                    return await RecoverAsync(targetSceneID, acquisition.FailureCode, acquisition.Lease, targetLifecycle);
                }

                failureCode = await PresentTargetAsync(targetSceneID, acquisition.Lease, targetLifecycle);
                if (failureCode != SceneFailureCode.None)
                {
                    return await RecoverAsync(targetSceneID, failureCode, acquisition.Lease, targetLifecycle);
                }

                failureCode = await EnterTargetAsync(targetSceneID, acquisition.Lease, targetLifecycle);
                if (failureCode != SceneFailureCode.None)
                {
                    return await RecoverAsync(targetSceneID, failureCode, acquisition.Lease, targetLifecycle);
                }

                currentLease = acquisition.Lease;
                currentLifecycle = targetLifecycle;
                currentStreamingSceneID = targetSceneID;

                return Complete(new SceneTransitionResult(
                    SceneTransitionStatus.Succeeded,
                    SceneFailureCode.None,
                    targetSceneID));
            }
            finally
            {
                // The in-flight state must never survive a transition, including one that leaves through an
                // unexpected exception, or every later call would be rejected forever.
                state = SceneFlowState.Idle;
            }
        }

        private async UniTask<SceneFailureCode> ReleaseCurrentAsync(
            string targetSceneID,
            string previousSceneID,
            ISceneLease previousLease,
            ISceneLifecycle previousLifecycle)
        {
            // The active scene is re-applied unconditionally: an external rewrite must never leave lighting
            // owned by a scene that is about to be unloaded.
            try
            {
                engine.Activate(persistentSceneProvider.PersistentScene);
            }
            catch (Exception exception)
            {
                diagnostics.OnPortException(
                    targetSceneID,
                    SceneFailureCode.ActiveSceneSwitchFailed,
                    exception);
                return SceneFailureCode.ActiveSceneSwitchFailed;
            }

            if (previousLifecycle != null)
            {
                try
                {
                    await previousLifecycle.OnExitAsync(previousLease, CancellationToken.None);
                }
                catch (Exception exception)
                {
                    diagnostics.OnPortException(
                        previousSceneID,
                        SceneFailureCode.LifecycleExitFailed,
                        exception);
                    return SceneFailureCode.LifecycleExitFailed;
                }
            }

            if (previousLease != null)
            {
                try
                {
                    await previousLease.UnloadAsync(CancellationToken.None);
                }
                catch (Exception exception)
                {
                    // The reference is kept so the provider side handle stays reachable for a retry.
                    diagnostics.OnPortException(previousSceneID, SceneFailureCode.LeaseUnloadFailed, exception);
                    return SceneFailureCode.LeaseUnloadFailed;
                }

                currentLease = null;
                currentLifecycle = null;
                currentStreamingSceneID = string.Empty;
            }

            if (previousLifecycle != null)
            {
                try
                {
                    await previousLifecycle.OnFinalizeAsync(previousLease, CancellationToken.None);
                }
                catch (Exception exception)
                {
                    diagnostics.OnPortException(
                        previousSceneID,
                        SceneFailureCode.LifecycleFinalizeFailed,
                        exception);
                    return SceneFailureCode.LifecycleFinalizeFailed;
                }
            }

            try
            {
                await memoryReclaim.ExecuteAsync(CancellationToken.None);
            }
            catch (Exception exception)
            {
                diagnostics.OnPortException(targetSceneID, SceneFailureCode.MemoryReclaimFailed, exception);
                return SceneFailureCode.MemoryReclaimFailed;
            }

            return SceneFailureCode.None;
        }

        private async UniTask<TargetAcquisition> AcquireTargetAsync(string targetSceneID)
        {
            // The persistent scene is checked again right before the target is loaded, because an external
            // unload during the commit must never be followed by a streaming scene without a fallback.
            if (!persistentSceneProvider.HasPersistentScene)
            {
                return new TargetAcquisition(SceneFailureCode.PersistentSceneMissing, null);
            }

            try
            {
                ISceneLease lease = await leaseProvider.LoadAsync(
                    new SceneLoadRequest(targetSceneID),
                    CancellationToken.None);

                if (lease == null)
                {
                    throw new InvalidOperationException(
                        "The lease provider returned no lease for scene '" + targetSceneID + "'.");
                }

                return new TargetAcquisition(SceneFailureCode.None, lease);
            }
            catch (Exception exception)
            {
                diagnostics.OnPortException(targetSceneID, SceneFailureCode.LeaseLoadFailed, exception);
                return new TargetAcquisition(SceneFailureCode.LeaseLoadFailed, null);
            }
        }

        private async UniTask<SceneFailureCode> PresentTargetAsync(
            string targetSceneID,
            ISceneLease targetLease,
            ISceneLifecycle targetLifecycle)
        {
            try
            {
                engine.Activate(targetLease.Scene);
            }
            catch (Exception exception)
            {
                diagnostics.OnPortException(
                    targetSceneID,
                    SceneFailureCode.ActiveSceneSwitchFailed,
                    exception);
                return SceneFailureCode.ActiveSceneSwitchFailed;
            }

            try
            {
                await targetLifecycle.OnInitializeAsync(
                    targetLease,
                    new SceneTransitionProgressChannel(presenter),
                    CancellationToken.None);
            }
            catch (Exception exception)
            {
                diagnostics.OnPortException(
                    targetSceneID,
                    SceneFailureCode.LifecycleInitializeFailed,
                    exception);
                return SceneFailureCode.LifecycleInitializeFailed;
            }

            try
            {
                // The rendered frame gate has no failure code of its own, so it shares the hide step: both must
                // complete before the mask is lifted.
                await engine.WaitForRenderedFrameAsync(CancellationToken.None);
                await presenter.HideAsync(CancellationToken.None);
            }
            catch (Exception exception)
            {
                diagnostics.OnPortException(targetSceneID, SceneFailureCode.PresenterHideFailed, exception);
                return SceneFailureCode.PresenterHideFailed;
            }

            return SceneFailureCode.None;
        }

        private async UniTask<SceneFailureCode> EnterTargetAsync(
            string targetSceneID,
            ISceneLease targetLease,
            ISceneLifecycle targetLifecycle)
        {
            try
            {
                await targetLifecycle.OnEnterAsync(targetLease, CancellationToken.None);
            }
            catch (Exception exception)
            {
                diagnostics.OnPortException(targetSceneID, SceneFailureCode.LifecycleEnterFailed, exception);
                return SceneFailureCode.LifecycleEnterFailed;
            }

            return SceneFailureCode.None;
        }

        private async UniTask<SceneTransitionResult> RecoverAsync(
            string targetSceneID,
            SceneFailureCode failureCode,
            ISceneLease targetLease,
            ISceneLifecycle targetLifecycle)
        {
            state = SceneFlowState.Recovering;

            // Only what this transition acquired is released, and a cleanup failure never replaces the first
            // failure code nor stops the remaining cleanup.
            if (targetLease != null)
            {
                try
                {
                    await targetLease.UnloadAsync(CancellationToken.None);
                }
                catch (Exception exception)
                {
                    diagnostics.OnPortException(targetSceneID, SceneFailureCode.LeaseUnloadFailed, exception);
                }

                if (targetLifecycle != null)
                {
                    try
                    {
                        await targetLifecycle.OnFinalizeAsync(targetLease, CancellationToken.None);
                    }
                    catch (Exception exception)
                    {
                        diagnostics.OnPortException(
                            targetSceneID,
                            SceneFailureCode.LifecycleFinalizeFailed,
                            exception);
                    }
                }
            }

            try
            {
                if (persistentSceneProvider.HasPersistentScene)
                {
                    engine.Activate(persistentSceneProvider.PersistentScene);
                }
            }
            catch (Exception exception)
            {
                diagnostics.OnPortException(targetSceneID, SceneFailureCode.ActiveSceneSwitchFailed, exception);
            }

            try
            {
                await presenter.RecoverAsync(failureCode, CancellationToken.None);
            }
            catch (Exception exception)
            {
                diagnostics.OnPortException(targetSceneID, SceneFailureCode.PresenterRecoverFailed, exception);
            }

            return Complete(new SceneTransitionResult(
                SceneTransitionStatus.Failed,
                failureCode,
                targetSceneID));
        }

        private async UniTask<SceneTransitionResult> RejectPreCommitAsync(
            string targetSceneID,
            SceneFailureCode failureCode)
        {
            try
            {
                await presenter.RecoverAsync(failureCode, CancellationToken.None);
            }
            catch (Exception exception)
            {
                diagnostics.OnPortException(targetSceneID, SceneFailureCode.PresenterRecoverFailed, exception);
            }

            return Complete(new SceneTransitionResult(
                SceneTransitionStatus.Failed,
                failureCode,
                targetSceneID));
        }

        private async UniTask<SceneTransitionResult> CancelPreCommitAsync(string targetSceneID)
        {
            try
            {
                await presenter.HideAsync(CancellationToken.None);
            }
            catch (Exception exception)
            {
                diagnostics.OnPortException(targetSceneID, SceneFailureCode.PresenterHideFailed, exception);

                // A mask that cannot be lifted must not stay half transparent with a locked input, so the
                // presenter is asked to recover and the transition reports the failure instead of the cancel.
                try
                {
                    await presenter.RecoverAsync(SceneFailureCode.PresenterHideFailed, CancellationToken.None);
                }
                catch (Exception recoverException)
                {
                    diagnostics.OnPortException(
                        targetSceneID,
                        SceneFailureCode.PresenterRecoverFailed,
                        recoverException);
                }

                return Complete(new SceneTransitionResult(
                    SceneTransitionStatus.Failed,
                    SceneFailureCode.PresenterHideFailed,
                    targetSceneID));
            }

            return Complete(new SceneTransitionResult(
                SceneTransitionStatus.CancelledPreCommit,
                SceneFailureCode.None,
                targetSceneID));
        }

        private SceneTransitionResult Complete(SceneTransitionResult result)
        {
            lastResult = result;
            diagnostics.OnTransitionFinished(in result);
            return result;
        }

        private void GuardOwnerThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != ownerThreadID)
            {
                throw new InvalidOperationException(
                    "Scene flow state must be mutated on the thread that created the flow.");
            }
        }

        /// <summary>
        /// Carries the lease the acquire segment obtained together with the failure code of that segment, so the
        /// presenting segments and the fallback release exactly what this transition acquired.
        /// </summary>
        private readonly struct TargetAcquisition
        {
            internal TargetAcquisition(SceneFailureCode failureCode, ISceneLease lease)
            {
                FailureCode = failureCode;
                Lease = lease;
            }

            internal SceneFailureCode FailureCode { get; }

            internal ISceneLease Lease { get; }
        }
    }
}
