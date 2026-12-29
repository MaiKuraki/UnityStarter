using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    public sealed class SceneFlowTests
    {
        private const string FirstSceneID = "streaming-a";
        private const string SecondSceneID = "streaming-b";

        [Test]
        public void Constructor_RejectsMissingPorts()
        {
            Harness harness = new Harness();
            SceneFlowOptions options = new SceneFlowOptions(PersistentSceneMode.RuntimeEmpty, null);

            Assert.Throws<ArgumentNullException>(() => new SceneFlow(
                null,
                harness.PersistentScene,
                harness.Registry,
                harness.Presenter,
                harness.MemoryReclaim,
                harness.Diagnostics,
                options));
            Assert.Throws<ArgumentNullException>(() => new SceneFlow(
                harness.LeaseProvider,
                null,
                harness.Registry,
                harness.Presenter,
                harness.MemoryReclaim,
                harness.Diagnostics,
                options));
            Assert.Throws<ArgumentNullException>(() => new SceneFlow(
                harness.LeaseProvider,
                harness.PersistentScene,
                null,
                harness.Presenter,
                harness.MemoryReclaim,
                harness.Diagnostics,
                options));
            Assert.Throws<ArgumentNullException>(() => new SceneFlow(
                harness.LeaseProvider,
                harness.PersistentScene,
                harness.Registry,
                null,
                harness.MemoryReclaim,
                harness.Diagnostics,
                options));
            Assert.Throws<ArgumentNullException>(() => new SceneFlow(
                harness.LeaseProvider,
                harness.PersistentScene,
                harness.Registry,
                harness.Presenter,
                null,
                harness.Diagnostics,
                options));
            Assert.Throws<ArgumentNullException>(() => new SceneFlow(
                harness.LeaseProvider,
                harness.PersistentScene,
                harness.Registry,
                harness.Presenter,
                harness.MemoryReclaim,
                null,
                options));
            Assert.Throws<ArgumentNullException>(() => new SceneFlow(
                harness.LeaseProvider,
                harness.PersistentScene,
                harness.Registry,
                harness.Presenter,
                harness.MemoryReclaim,
                harness.Diagnostics,
                options,
                null));
        }

        [Test]
        public void SwitchToAsync_RejectsAnEmptySceneIDWithoutTouchingTheMask()
        {
            Harness harness = new Harness();

            Assert.Throws<ArgumentException>(
                () => harness.Flow.SwitchToAsync(" ", CancellationToken.None));
            Assert.That(harness.Recorder.ToArray(), Is.Empty);
            Assert.That(harness.Flow.IsTransitioning, Is.False);
        }

        [Test]
        public void SwitchToAsync_FromAnotherThreadIsRejectedWithoutChangingState()
        {
            Harness harness = new Harness();
            harness.AddLifecycle(FirstSceneID);
            Exception captured = null;

            Thread worker = new Thread(() =>
            {
                try
                {
                    harness.Flow.SwitchToAsync(FirstSceneID, CancellationToken.None);
                }
                catch (Exception exception)
                {
                    captured = exception;
                }
            });

            worker.Start();
            worker.Join();

            Assert.That(captured, Is.TypeOf<InvalidOperationException>());
            Assert.That(harness.Flow.IsTransitioning, Is.False);
            Assert.That(harness.Recorder.ToArray(), Is.Empty);
        }

        [Test]
        public void LastResult_BeforeTheFirstTransitionNeverReadsAsSuccess()
        {
            Harness harness = new Harness();

            Assert.That(harness.Flow.LastResult.Status, Is.EqualTo(SceneTransitionStatus.None));
            Assert.That(harness.Flow.IsTransitioning, Is.False);
            Assert.That(harness.Flow.CurrentStreamingSceneID, Is.Empty);
        }

        [Test]
        public void FirstSwitch_RunsTheCommittedOrderWithoutAStreamingSceneToRelease()
        {
            Harness harness = new Harness();
            harness.AddLifecycle(FirstSceneID);

            SceneTransitionResult result = harness.Switch(FirstSceneID);

            Assert.That(result.Status, Is.EqualTo(SceneTransitionStatus.Succeeded));
            Assert.That(result.FailureCode, Is.EqualTo(SceneFailureCode.None));
            Assert.That(result.TargetSceneID, Is.EqualTo(FirstSceneID));
            Assert.That(harness.Recorder.ToArray(), Is.EqualTo(new[]
            {
                "show:" + FirstSceneID,
                "activate:persistent",
                "reclaim",
                "load:" + FirstSceneID,
                "activate:target",
                "initialize:" + FirstSceneID,
                "frame-gate",
                "hide",
                "enter:" + FirstSceneID,
            }));
            Assert.That(harness.Flow.CurrentStreamingSceneID, Is.EqualTo(FirstSceneID));
            Assert.That(harness.Flow.State, Is.EqualTo(SceneFlowState.Idle));
            Assert.That(harness.Flow.IsTransitioning, Is.False);
            Assert.That(harness.Flow.LastResult.Status, Is.EqualTo(SceneTransitionStatus.Succeeded));
        }

        [Test]
        public void SwitchBetweenStreamingScenes_RunsTheFullCommittedOrder()
        {
            Harness harness = CreateHarnessWithActiveScene();

            SceneTransitionResult result = harness.Switch(SecondSceneID);

            Assert.That(result.Status, Is.EqualTo(SceneTransitionStatus.Succeeded));
            Assert.That(harness.Recorder.ToArray(), Is.EqualTo(new[]
            {
                "show:" + SecondSceneID,
                "activate:persistent",
                "exit:" + FirstSceneID,
                "unload:" + FirstSceneID,
                "finalize:" + FirstSceneID,
                "reclaim",
                "load:" + SecondSceneID,
                "activate:target",
                "initialize:" + SecondSceneID,
                "frame-gate",
                "hide",
                "enter:" + SecondSceneID,
            }));
            Assert.That(harness.Flow.CurrentStreamingSceneID, Is.EqualTo(SecondSceneID));
            Assert.That(harness.LeaseProvider.GetUnloadCount(FirstSceneID), Is.EqualTo(1));
            Assert.That(
                harness.PersistentScene.ReleaseCount,
                Is.Zero,
                "A transition must never release the persistent scene.");
        }

        [Test]
        public void SwitchToAsync_RejectsAnUnregisteredLifecycleBeforeLoadingAnything()
        {
            Harness harness = CreateHarnessWithActiveScene();

            SceneTransitionResult result = harness.Switch("unregistered");

            Assert.That(result.Status, Is.EqualTo(SceneTransitionStatus.Failed));
            Assert.That(result.FailureCode, Is.EqualTo(SceneFailureCode.LifecycleNotRegistered));
            Assert.That(harness.Recorder.ToArray(), Is.EqualTo(new[]
            {
                "show:unregistered",
                "recover:" + SceneFailureCode.LifecycleNotRegistered,
            }));
            Assert.That(harness.Flow.CurrentStreamingSceneID, Is.EqualTo(FirstSceneID));
            Assert.That(harness.LeaseProvider.LoadCount, Is.EqualTo(1));
        }

        [Test]
        public void SwitchToAsync_RejectsAMissingPersistentSceneWithoutUnloadingTheCurrentScene()
        {
            Harness harness = CreateHarnessWithActiveScene();
            harness.PersistentScene.HasPersistentScene = false;

            SceneTransitionResult result = harness.Switch(SecondSceneID);

            Assert.That(result.FailureCode, Is.EqualTo(SceneFailureCode.PersistentSceneMissing));
            Assert.That(harness.Recorder.ToArray(), Is.EqualTo(new[]
            {
                "show:" + SecondSceneID,
                "recover:" + SceneFailureCode.PersistentSceneMissing,
            }));
            Assert.That(harness.Flow.CurrentStreamingSceneID, Is.EqualTo(FirstSceneID));
            Assert.That(harness.LeaseProvider.GetUnloadCount(FirstSceneID), Is.Zero);
        }

        [Test]
        public void SwitchToAsync_RejectsAnAlreadyActiveStreamingScene()
        {
            Harness harness = CreateHarnessWithActiveScene();

            SceneTransitionResult result = harness.Switch(FirstSceneID);

            Assert.That(result.FailureCode, Is.EqualTo(SceneFailureCode.StreamingSceneAlreadyActive));
            Assert.That(harness.Recorder.ToArray(), Is.EqualTo(new[]
            {
                "show:" + FirstSceneID,
                "recover:" + SceneFailureCode.StreamingSceneAlreadyActive,
            }));
            Assert.That(harness.LeaseProvider.GetUnloadCount(FirstSceneID), Is.Zero);
        }

        [Test]
        public void PreCommitCancellation_KeepsTheCurrentSceneAndRestoresTheMask()
        {
            Harness harness = CreateHarnessWithActiveScene();

            SceneTransitionResult result = harness.Switch(SecondSceneID, new CancellationToken(true));

            Assert.That(result.Status, Is.EqualTo(SceneTransitionStatus.CancelledPreCommit));
            Assert.That(result.FailureCode, Is.EqualTo(SceneFailureCode.None));
            Assert.That(harness.Recorder.ToArray(), Is.EqualTo(new[]
            {
                "show:" + SecondSceneID,
                "hide",
            }));
            Assert.That(harness.Flow.CurrentStreamingSceneID, Is.EqualTo(FirstSceneID));
            Assert.That(harness.LeaseProvider.GetUnloadCount(FirstSceneID), Is.Zero);
        }

        [Test]
        public void PreCommitCancellationDuringShow_KeepsTheCurrentSceneAndRestoresTheMask()
        {
            Harness harness = CreateHarnessWithActiveScene();
            CancellationTokenSource cancellation = new CancellationTokenSource();
            harness.Presenter.CancelOnShow = cancellation;

            SceneTransitionResult result = harness.Switch(SecondSceneID, cancellation.Token);

            Assert.That(result.Status, Is.EqualTo(SceneTransitionStatus.CancelledPreCommit));
            Assert.That(harness.Recorder.ToArray(), Is.EqualTo(new[]
            {
                "show:" + SecondSceneID,
                "hide",
            }));
            Assert.That(harness.Flow.CurrentStreamingSceneID, Is.EqualTo(FirstSceneID));
            Assert.That(harness.LeaseProvider.GetUnloadCount(FirstSceneID), Is.Zero);
        }

        [Test]
        public void PreCommitCancellationDuringShowThatThrows_StillRestoresTheMask()
        {
            Harness harness = CreateHarnessWithActiveScene();
            CancellationTokenSource cancellation = new CancellationTokenSource();
            harness.Presenter.CancelOnShow = cancellation;
            harness.Presenter.ShowFailure = new OperationCanceledException(cancellation.Token);

            SceneTransitionResult result = harness.Switch(SecondSceneID, cancellation.Token);

            Assert.That(result.Status, Is.EqualTo(SceneTransitionStatus.CancelledPreCommit));
            Assert.That(harness.Recorder.ToArray(), Is.EqualTo(new[]
            {
                "show:" + SecondSceneID,
                "hide",
            }));
            Assert.That(harness.Flow.CurrentStreamingSceneID, Is.EqualTo(FirstSceneID));
        }

        [Test]
        public void PostCommitCancellation_IsIgnoredAndTheTransitionReachesItsEndState()
        {
            Harness harness = CreateHarnessWithActiveScene();
            CancellationTokenSource cancellation = new CancellationTokenSource();
            harness.LifecycleOf(FirstSceneID).CancelOnExit = cancellation;

            SceneTransitionResult result = harness.Switch(SecondSceneID, cancellation.Token);

            Assert.That(cancellation.IsCancellationRequested, Is.True);
            Assert.That(result.Status, Is.EqualTo(SceneTransitionStatus.Succeeded));
            Assert.That(harness.Recorder.ToArray(), Is.EqualTo(new[]
            {
                "show:" + SecondSceneID,
                "activate:persistent",
                "exit:" + FirstSceneID,
                "unload:" + FirstSceneID,
                "finalize:" + FirstSceneID,
                "reclaim",
                "load:" + SecondSceneID,
                "activate:target",
                "initialize:" + SecondSceneID,
                "frame-gate",
                "hide",
                "enter:" + SecondSceneID,
            }));
        }

        [Test]
        public void ConcurrentSwitch_ReturnsImmediatelyWithoutTouchingTheRunningTransition()
        {
            Harness harness = CreateHarnessWithActiveScene();
            UniTaskCompletionSource pendingShow = new UniTaskCompletionSource();
            harness.Presenter.PendingShow = pendingShow;

            UniTask<SceneTransitionResult> running = harness.Flow.SwitchToAsync(SecondSceneID, CancellationToken.None);
            SceneTransitionResult rejected = harness.Flow.SwitchToAsync(FirstSceneID, CancellationToken.None)
                .GetAwaiter()
                .GetResult();

            Assert.That(rejected.Status, Is.EqualTo(SceneTransitionStatus.ConcurrentTransition));
            Assert.That(rejected.FailureCode, Is.EqualTo(SceneFailureCode.None));
            Assert.That(harness.Flow.IsTransitioning, Is.True);
            Assert.That(harness.Flow.State, Is.EqualTo(SceneFlowState.PreCommit));
            Assert.That(harness.LeaseProvider.LoadCount, Is.EqualTo(1));
            Assert.That(harness.LeaseProvider.GetUnloadCount(FirstSceneID), Is.Zero);

            pendingShow.TrySetResult();
            SceneTransitionResult finished = running.GetAwaiter().GetResult();

            Assert.That(finished.Status, Is.EqualTo(SceneTransitionStatus.Succeeded));
            Assert.That(harness.Flow.CurrentStreamingSceneID, Is.EqualTo(SecondSceneID));
            Assert.That(harness.Flow.IsTransitioning, Is.False);
        }

        [Test]
        public void CommittedStepFailure_FallsBackWithTheFirstFailureCode(
            [Values(FailurePoint.Show, FailurePoint.Exit, FailurePoint.UnloadCurrent, FailurePoint.FinalizeCurrent,
                FailurePoint.Reclaim, FailurePoint.Load, FailurePoint.ActivateTarget, FailurePoint.Initialize,
                FailurePoint.Hide, FailurePoint.Enter)]
            FailurePoint failurePoint)
        {
            Harness harness = CreateHarnessWithActiveScene();
            harness.InjectFailure(failurePoint);

            SceneTransitionResult result = harness.Switch(SecondSceneID);

            Assert.That(result.Status, Is.EqualTo(SceneTransitionStatus.Failed));
            Assert.That(result.FailureCode, Is.EqualTo(ExpectedFailureCode(failurePoint)));
            Assert.That(harness.Recorder.ToArray(), Is.EqualTo(ExpectedFallbackOrder(failurePoint)));
            Assert.That(harness.Diagnostics.Finished.Count, Is.EqualTo(1));
            Assert.That(harness.Diagnostics.Finished[0].FailureCode, Is.EqualTo(ExpectedFailureCode(failurePoint)));
            Assert.That(harness.Flow.IsTransitioning, Is.False);
            Assert.That(harness.Flow.State, Is.EqualTo(SceneFlowState.Idle));
        }

        [Test]
        public void UnloadFailure_KeepsTheCurrentLeaseForARetry()
        {
            Harness harness = CreateHarnessWithActiveScene();
            harness.LeaseProvider.GetLease(FirstSceneID).UnloadFailure =
                new InvalidOperationException("provider refused the unload");

            SceneTransitionResult result = harness.Switch(SecondSceneID);

            Assert.That(result.FailureCode, Is.EqualTo(SceneFailureCode.LeaseUnloadFailed));
            Assert.That(harness.Flow.CurrentStreamingSceneID, Is.EqualTo(FirstSceneID));
            Assert.That(harness.LeaseProvider.GetUnloadCount(FirstSceneID), Is.EqualTo(1));
            Assert.That(harness.LeaseProvider.LoadCount, Is.EqualTo(1), "The target must not load after a failed unload.");
        }

        [Test]
        public void FallbackCleanupFailures_NeverReplaceTheFirstFailureCode()
        {
            Harness harness = CreateHarnessWithActiveScene();
            harness.LifecycleOf(SecondSceneID).InitializeFailure = new InvalidOperationException("initialize failed");
            harness.LifecycleOf(SecondSceneID).FinalizeFailure = new InvalidOperationException("finalize failed");
            harness.LeaseProvider.TargetUnloadFailure = new InvalidOperationException("target unload failed");

            SceneTransitionResult result = harness.Switch(SecondSceneID);

            Assert.That(result.FailureCode, Is.EqualTo(SceneFailureCode.LifecycleInitializeFailed));
            Assert.That(harness.Diagnostics.PortFailureCodes, Is.EqualTo(new[]
            {
                SceneFailureCode.LifecycleInitializeFailed,
                SceneFailureCode.LeaseUnloadFailed,
                SceneFailureCode.LifecycleFinalizeFailed,
            }));
            Assert.That(harness.Recorder.ToArray(), Is.EqualTo(new[]
            {
                "show:" + SecondSceneID,
                "activate:persistent",
                "exit:" + FirstSceneID,
                "unload:" + FirstSceneID,
                "finalize:" + FirstSceneID,
                "reclaim",
                "load:" + SecondSceneID,
                "activate:target",
                "initialize:" + SecondSceneID,
                "unload:" + SecondSceneID,
                "finalize:" + SecondSceneID,
                "activate:persistent",
                "recover:" + SceneFailureCode.LifecycleInitializeFailed,
            }));
        }

        [Test]
        public void RecoverFailure_KeepsTheFirstFailureCodeAndRecordsDiagnostics()
        {
            Harness harness = CreateHarnessWithActiveScene();
            harness.LeaseProvider.LoadFailure = new InvalidOperationException("address not found");
            harness.Presenter.RecoverFailure = new InvalidOperationException("mask stuck");

            SceneTransitionResult result = harness.Switch(SecondSceneID);

            Assert.That(result.FailureCode, Is.EqualTo(SceneFailureCode.LeaseLoadFailed));
            Assert.That(harness.Diagnostics.PortFailureCodes, Is.EqualTo(new[]
            {
                SceneFailureCode.LeaseLoadFailed,
                SceneFailureCode.PresenterRecoverFailed,
            }));
        }

        [Test]
        public void PersistentSceneUnloadedDuringCommit_ReportsPersistentSceneMissing()
        {
            Harness harness = CreateHarnessWithActiveScene();
            harness.MemoryReclaim.DropPersistentSceneOnExecute = true;

            SceneTransitionResult result = harness.Switch(SecondSceneID);

            Assert.That(result.FailureCode, Is.EqualTo(SceneFailureCode.PersistentSceneMissing));
            Assert.That(harness.Recorder.ToArray(), Is.EqualTo(new[]
            {
                "show:" + SecondSceneID,
                "activate:persistent",
                "exit:" + FirstSceneID,
                "unload:" + FirstSceneID,
                "finalize:" + FirstSceneID,
                "reclaim",
                "recover:" + SceneFailureCode.PersistentSceneMissing,
            }));
            Assert.That(harness.LeaseProvider.LoadCount, Is.EqualTo(1), "Only the seeding load may happen.");
            Assert.That(harness.Flow.CurrentStreamingSceneID, Is.Empty);
        }

        [Test]
        public void RepeatedSwitches_KeepOneStreamingSceneAndSwapTheActiveScene()
        {
            Harness harness = CreateHarnessWithActiveScene();

            harness.Switch(SecondSceneID);
            harness.Switch(FirstSceneID);

            Assert.That(harness.Flow.CurrentStreamingSceneID, Is.EqualTo(FirstSceneID));
            Assert.That(harness.LeaseProvider.GetUnloadCount(FirstSceneID), Is.EqualTo(1));
            Assert.That(harness.LeaseProvider.GetUnloadCount(SecondSceneID), Is.EqualTo(1));
            Assert.That(harness.PersistentScene.ReleaseCount, Is.Zero);
        }

        [Test]
        public void PortExceptions_AreReportedThroughDiagnosticsAndNeverCarriedInTheResult()
        {
            Harness harness = CreateHarnessWithActiveScene();
            InvalidOperationException failure = new InvalidOperationException("lifecycle exploded");
            harness.LifecycleOf(FirstSceneID).ExitFailure = failure;

            SceneTransitionResult result = harness.Switch(SecondSceneID);

            Assert.That(result.Status, Is.EqualTo(SceneTransitionStatus.Failed));
            Assert.That(harness.Diagnostics.PortExceptions.Count, Is.EqualTo(1));
            Assert.That(harness.Diagnostics.PortExceptions[0], Is.SameAs(failure));
            Assert.That(harness.Diagnostics.Started, Is.EqualTo(new[] { SecondSceneID }));
            Assert.That(harness.Diagnostics.CommitPointCount, Is.EqualTo(1));
        }

        [Test]
        public void LifecycleProgress_ReachesThePresenterThroughTheChannel()
        {
            Harness harness = CreateHarnessWithActiveScene();
            harness.LifecycleOf(SecondSceneID).ReportProgressOnInitialize = true;

            harness.Switch(SecondSceneID);

            Assert.That(harness.Presenter.ProgressCount, Is.EqualTo(1));
            Assert.That(harness.Presenter.LastProgress.SceneID, Is.EqualTo(SecondSceneID));
            Assert.That(harness.Presenter.LastProgress.State, Is.EqualTo(SceneFlowState.Commit));
            Assert.That(harness.Presenter.LastProgress.NormalizedProgress, Is.EqualTo(0.5f));
        }

        [Test]
        public void IdleState_AllocatesNothing()
        {
            Harness harness = CreateHarnessWithActiveScene();
            int checksum = 0;

            long allocations = AllocationProbe.Measure(() =>
            {
                for (int index = 0; index < 1024; index++)
                {
                    checksum += harness.Flow.IsTransitioning ? 1 : 0;
                    checksum += (int)harness.Flow.State;
                    checksum += harness.Flow.CurrentStreamingSceneID.Length;
                    checksum += (int)harness.Flow.LastResult.Status;
                }
            });

            Assert.That(allocations, Is.Zero, "An idle flow must stay allocation free.");
            Assert.That(checksum, Is.GreaterThan(0));
        }

        private static Harness CreateHarnessWithActiveScene()
        {
            Harness harness = new Harness();
            harness.AddLifecycle(FirstSceneID);
            harness.AddLifecycle(SecondSceneID);
            harness.Switch(FirstSceneID);
            harness.Recorder.Clear();
            harness.Diagnostics.Clear();
            return harness;
        }

        private static SceneFailureCode ExpectedFailureCode(FailurePoint failurePoint)
        {
            switch (failurePoint)
            {
                case FailurePoint.Show:
                    return SceneFailureCode.PresenterShowFailed;
                case FailurePoint.Exit:
                    return SceneFailureCode.LifecycleExitFailed;
                case FailurePoint.UnloadCurrent:
                    return SceneFailureCode.LeaseUnloadFailed;
                case FailurePoint.FinalizeCurrent:
                    return SceneFailureCode.LifecycleFinalizeFailed;
                case FailurePoint.Reclaim:
                    return SceneFailureCode.MemoryReclaimFailed;
                case FailurePoint.Load:
                    return SceneFailureCode.LeaseLoadFailed;
                case FailurePoint.ActivateTarget:
                    return SceneFailureCode.ActiveSceneSwitchFailed;
                case FailurePoint.Initialize:
                    return SceneFailureCode.LifecycleInitializeFailed;
                case FailurePoint.Hide:
                    return SceneFailureCode.PresenterHideFailed;
                case FailurePoint.Enter:
                    return SceneFailureCode.LifecycleEnterFailed;
                default:
                    throw new ArgumentOutOfRangeException(nameof(failurePoint));
            }
        }

        private static string[] ExpectedFallbackOrder(FailurePoint failurePoint)
        {
            string[] released =
            {
                "show:" + SecondSceneID,
                "activate:persistent",
                "exit:" + FirstSceneID,
                "unload:" + FirstSceneID,
                "finalize:" + FirstSceneID,
                "reclaim",
            };

            string[] tail =
            {
                "activate:persistent",
                "recover:" + ExpectedFailureCode(failurePoint),
            };

            string[] targetCleanup =
            {
                "unload:" + SecondSceneID,
                "finalize:" + SecondSceneID,
            };

            switch (failurePoint)
            {
                case FailurePoint.Show:
                    return new[] { "show:" + SecondSceneID, "recover:" + SceneFailureCode.PresenterShowFailed };
                case FailurePoint.Exit:
                    return Concat(new[] { "show:" + SecondSceneID, "activate:persistent", "exit:" + FirstSceneID }, tail);
                case FailurePoint.UnloadCurrent:
                    return Concat(
                        new[]
                        {
                            "show:" + SecondSceneID,
                            "activate:persistent",
                            "exit:" + FirstSceneID,
                            "unload:" + FirstSceneID,
                        },
                        tail);
                case FailurePoint.FinalizeCurrent:
                    return Concat(
                        new[]
                        {
                            "show:" + SecondSceneID,
                            "activate:persistent",
                            "exit:" + FirstSceneID,
                            "unload:" + FirstSceneID,
                            "finalize:" + FirstSceneID,
                        },
                        tail);
                case FailurePoint.Reclaim:
                    return Concat(released, tail);
                case FailurePoint.Load:
                    return Concat(released, new[] { "load:" + SecondSceneID }, tail);
                case FailurePoint.ActivateTarget:
                    return Concat(
                        released,
                        new[] { "load:" + SecondSceneID, "activate:target" },
                        targetCleanup,
                        tail);
                case FailurePoint.Initialize:
                    return Concat(
                        released,
                        new[] { "load:" + SecondSceneID, "activate:target", "initialize:" + SecondSceneID },
                        targetCleanup,
                        tail);
                case FailurePoint.Hide:
                    return Concat(
                        released,
                        new[]
                        {
                            "load:" + SecondSceneID,
                            "activate:target",
                            "initialize:" + SecondSceneID,
                            "frame-gate",
                            "hide",
                        },
                        targetCleanup,
                        tail);
                case FailurePoint.Enter:
                    return Concat(
                        released,
                        new[]
                        {
                            "load:" + SecondSceneID,
                            "activate:target",
                            "initialize:" + SecondSceneID,
                            "frame-gate",
                            "hide",
                            "enter:" + SecondSceneID,
                        },
                        targetCleanup,
                        tail);
                default:
                    throw new ArgumentOutOfRangeException(nameof(failurePoint));
            }
        }

        private static string[] Concat(params string[][] parts)
        {
            int total = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                total += parts[i].Length;
            }

            string[] result = new string[total];
            int offset = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                for (int j = 0; j < parts[i].Length; j++)
                {
                    result[offset++] = parts[i][j];
                }
            }

            return result;
        }

        public enum FailurePoint
        {
            Show,
            Exit,
            UnloadCurrent,
            FinalizeCurrent,
            Reclaim,
            Load,
            ActivateTarget,
            Initialize,
            Hide,
            Enter,
        }

        private sealed class Harness
        {
            private readonly Dictionary<string, FakeLifecycle> lifecycles =
                new Dictionary<string, FakeLifecycle>(StringComparer.Ordinal);

            internal Harness()
            {
                Recorder = new Recorder();
                Diagnostics = new RecordingDiagnostics();
                LeaseProvider = new FakeLeaseProvider(Recorder);
                PersistentScene = new FakePersistentSceneProvider(SceneManager.GetActiveScene());
                Presenter = new FakePresenter(Recorder);
                MemoryReclaim = new FakeMemoryReclaim(Recorder, PersistentScene);
                Registry = new SceneLifecycleRegistry();
                Engine = new RecordingEngine(Recorder, PersistentScene.PersistentScene);
                Flow = new SceneFlow(
                    LeaseProvider,
                    PersistentScene,
                    Registry,
                    Presenter,
                    MemoryReclaim,
                    Diagnostics,
                    new SceneFlowOptions(PersistentSceneMode.RuntimeEmpty, null),
                    Engine);
            }

            internal Recorder Recorder { get; }

            internal RecordingDiagnostics Diagnostics { get; }

            internal FakeLeaseProvider LeaseProvider { get; }

            internal FakePersistentSceneProvider PersistentScene { get; }

            internal FakePresenter Presenter { get; }

            internal FakeMemoryReclaim MemoryReclaim { get; }

            internal SceneLifecycleRegistry Registry { get; }

            internal RecordingEngine Engine { get; }

            internal SceneFlow Flow { get; }

            internal FakeLifecycle AddLifecycle(string sceneID)
            {
                FakeLifecycle lifecycle = new FakeLifecycle(sceneID, Recorder);
                Assert.That(Registry.Register(sceneID, lifecycle), Is.True);
                lifecycles.Add(sceneID, lifecycle);
                return lifecycle;
            }

            internal FakeLifecycle LifecycleOf(string sceneID)
            {
                return lifecycles[sceneID];
            }

            internal SceneTransitionResult Switch(string sceneID)
            {
                return Switch(sceneID, CancellationToken.None);
            }

            internal SceneTransitionResult Switch(string sceneID, CancellationToken cancellationToken)
            {
                return Flow.SwitchToAsync(sceneID, cancellationToken).GetAwaiter().GetResult();
            }

            internal void InjectFailure(FailurePoint failurePoint)
            {
                switch (failurePoint)
                {
                    case FailurePoint.Show:
                        Presenter.ShowFailure = new InvalidOperationException("show failed");
                        break;
                    case FailurePoint.Exit:
                        lifecycles[FirstSceneID].ExitFailure = new InvalidOperationException("exit failed");
                        break;
                    case FailurePoint.UnloadCurrent:
                        LeaseProvider.GetLease(FirstSceneID).UnloadFailure =
                            new InvalidOperationException("unload failed");
                        break;
                    case FailurePoint.FinalizeCurrent:
                        lifecycles[FirstSceneID].FinalizeFailure = new InvalidOperationException("finalize failed");
                        break;
                    case FailurePoint.Reclaim:
                        MemoryReclaim.Failure = new InvalidOperationException("reclaim failed");
                        break;
                    case FailurePoint.Load:
                        LeaseProvider.LoadFailure = new InvalidOperationException("load failed");
                        break;
                    case FailurePoint.ActivateTarget:
                        Engine.TargetActivationFailure = new InvalidOperationException("activate failed");
                        break;
                    case FailurePoint.Initialize:
                        lifecycles[SecondSceneID].InitializeFailure =
                            new InvalidOperationException("initialize failed");
                        break;
                    case FailurePoint.Hide:
                        Presenter.HideFailure = new InvalidOperationException("hide failed");
                        break;
                    case FailurePoint.Enter:
                        lifecycles[SecondSceneID].EnterFailure = new InvalidOperationException("enter failed");
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(failurePoint));
                }
            }
        }

        private sealed class Recorder
        {
            private readonly List<string> entries = new List<string>();

            internal void Add(string entry)
            {
                entries.Add(entry);
            }

            internal void Clear()
            {
                entries.Clear();
            }

            internal string[] ToArray()
            {
                return entries.ToArray();
            }
        }

        private sealed class RecordingEngine : ISceneFlowEngine
        {
            private readonly Recorder recorder;
            private readonly Scene persistentScene;

            internal RecordingEngine(Recorder recorder, Scene persistentScene)
            {
                this.recorder = recorder;
                this.persistentScene = persistentScene;
            }

            internal Exception TargetActivationFailure { get; set; }

            public void Activate(Scene scene)
            {
                if (scene == persistentScene)
                {
                    recorder.Add("activate:persistent");
                    return;
                }

                recorder.Add("activate:target");

                if (TargetActivationFailure != null)
                {
                    throw TargetActivationFailure;
                }
            }

            public UniTask WaitForRenderedFrameAsync(CancellationToken cancellationToken)
            {
                recorder.Add("frame-gate");
                return UniTask.CompletedTask;
            }
        }

        private sealed class FakePersistentSceneProvider : IPersistentSceneProvider
        {
            private readonly Scene scene;

            internal FakePersistentSceneProvider(Scene scene)
            {
                this.scene = scene;
            }

            public bool HasPersistentScene { get; set; } = true;

            internal int ReleaseCount { get; private set; }

            public PersistentSceneMode Mode => PersistentSceneMode.RuntimeEmpty;

            public Scene PersistentScene => HasPersistentScene ? scene : default(Scene);

            public UniTask EnsureAsync(CancellationToken cancellationToken)
            {
                HasPersistentScene = true;
                return UniTask.CompletedTask;
            }

            public UniTask ReplaceAsync(CancellationToken cancellationToken)
            {
                HasPersistentScene = true;
                return UniTask.CompletedTask;
            }

            public UniTask ReleaseAsync(CancellationToken cancellationToken)
            {
                ReleaseCount++;
                HasPersistentScene = false;
                return UniTask.CompletedTask;
            }
        }

        private sealed class FakeMemoryReclaim : ISceneMemoryReclaim
        {
            private readonly Recorder recorder;
            private readonly FakePersistentSceneProvider persistentScene;

            internal FakeMemoryReclaim(Recorder recorder, FakePersistentSceneProvider persistentScene)
            {
                this.recorder = recorder;
                this.persistentScene = persistentScene;
            }

            internal Exception Failure { get; set; }

            internal bool DropPersistentSceneOnExecute { get; set; }

            public UniTask ExecuteAsync(CancellationToken cancellationToken)
            {
                recorder.Add("reclaim");

                if (DropPersistentSceneOnExecute)
                {
                    persistentScene.HasPersistentScene = false;
                }

                if (Failure != null)
                {
                    return UniTask.FromException(Failure);
                }

                return UniTask.CompletedTask;
            }
        }

        private sealed class FakePresenter : ISceneTransitionPresenter
        {
            private readonly Recorder recorder;

            internal FakePresenter(Recorder recorder)
            {
                this.recorder = recorder;
            }

            internal Exception ShowFailure { get; set; }

            internal Exception HideFailure { get; set; }

            internal Exception RecoverFailure { get; set; }

            internal CancellationTokenSource CancelOnShow { get; set; }

            internal UniTaskCompletionSource PendingShow { get; set; }

            internal int ProgressCount { get; private set; }

            internal SceneTransitionProgress LastProgress { get; private set; }

            public UniTask ShowAsync(string targetSceneID, CancellationToken cancellationToken)
            {
                recorder.Add("show:" + targetSceneID);

                if (CancelOnShow != null)
                {
                    CancelOnShow.Cancel();
                }

                if (ShowFailure != null)
                {
                    return UniTask.FromException(ShowFailure);
                }

                if (PendingShow != null)
                {
                    return PendingShow.Task;
                }

                return UniTask.CompletedTask;
            }

            public UniTask HideAsync(CancellationToken cancellationToken)
            {
                recorder.Add("hide");

                if (HideFailure != null)
                {
                    return UniTask.FromException(HideFailure);
                }

                return UniTask.CompletedTask;
            }

            public UniTask RecoverAsync(SceneFailureCode failureCode, CancellationToken cancellationToken)
            {
                recorder.Add("recover:" + failureCode);

                if (RecoverFailure != null)
                {
                    return UniTask.FromException(RecoverFailure);
                }

                return UniTask.CompletedTask;
            }

            public void ReportProgress(in SceneTransitionProgress progress)
            {
                ProgressCount++;
                LastProgress = progress;
            }
        }

        private sealed class FakeLeaseProvider : ISceneLeaseProvider
        {
            private readonly Recorder recorder;
            private readonly Dictionary<string, FakeLease> leases = new Dictionary<string, FakeLease>(StringComparer.Ordinal);
            private readonly Dictionary<string, int> unloadCounts = new Dictionary<string, int>(StringComparer.Ordinal);

            internal FakeLeaseProvider(Recorder recorder)
            {
                this.recorder = recorder;
            }

            internal Exception LoadFailure { get; set; }

            internal Exception TargetUnloadFailure { get; set; }

            internal int LoadCount { get; private set; }

            internal FakeLease GetLease(string sceneID)
            {
                return leases[sceneID];
            }

            internal int GetUnloadCount(string sceneID)
            {
                return unloadCounts.TryGetValue(sceneID, out int count) ? count : 0;
            }

            internal void RecordUnload(string sceneID)
            {
                unloadCounts.TryGetValue(sceneID, out int count);
                unloadCounts[sceneID] = count + 1;
            }

            public UniTask<ISceneLease> LoadAsync(SceneLoadRequest request, CancellationToken cancellationToken)
            {
                LoadCount++;
                recorder.Add("load:" + request.SceneID);

                if (LoadFailure != null)
                {
                    return UniTask.FromException<ISceneLease>(LoadFailure);
                }

                FakeLease lease = new FakeLease(request.SceneID, recorder, this)
                {
                    UnloadFailure = TargetUnloadFailure,
                };

                leases[request.SceneID] = lease;
                return UniTask.FromResult<ISceneLease>(lease);
            }
        }

        private sealed class FakeLease : ISceneLease
        {
            private readonly Recorder recorder;
            private readonly FakeLeaseProvider owner;

            internal FakeLease(string sceneID, Recorder recorder, FakeLeaseProvider owner)
            {
                SceneID = sceneID;
                this.recorder = recorder;
                this.owner = owner;
            }

            internal Exception UnloadFailure { get; set; }

            public string SceneID { get; }

            public Scene Scene => default(Scene);

            public bool IsLoaded => true;

            public UniTask UnloadAsync(CancellationToken cancellationToken)
            {
                recorder.Add("unload:" + SceneID);
                owner.RecordUnload(SceneID);

                if (UnloadFailure != null)
                {
                    return UniTask.FromException(UnloadFailure);
                }

                return UniTask.CompletedTask;
            }
        }

        private sealed class FakeLifecycle : ISceneLifecycle
        {
            private readonly string sceneID;
            private readonly Recorder recorder;

            internal FakeLifecycle(string sceneID, Recorder recorder)
            {
                this.sceneID = sceneID;
                this.recorder = recorder;
            }

            internal Exception ExitFailure { get; set; }

            internal Exception FinalizeFailure { get; set; }

            internal Exception InitializeFailure { get; set; }

            internal Exception EnterFailure { get; set; }

            internal CancellationTokenSource CancelOnExit { get; set; }

            internal bool ReportProgressOnInitialize { get; set; }

            public UniTask OnInitializeAsync(
                ISceneLease lease,
                ISceneTransitionProgressSink progress,
                CancellationToken cancellationToken)
            {
                recorder.Add("initialize:" + sceneID);

                if (InitializeFailure != null)
                {
                    return UniTask.FromException(InitializeFailure);
                }

                if (ReportProgressOnInitialize)
                {
                    progress.Report(new SceneTransitionProgress(sceneID, SceneFlowState.Commit, 0.5f));
                }

                return UniTask.CompletedTask;
            }

            public UniTask OnEnterAsync(ISceneLease lease, CancellationToken cancellationToken)
            {
                recorder.Add("enter:" + sceneID);

                if (EnterFailure != null)
                {
                    return UniTask.FromException(EnterFailure);
                }

                return UniTask.CompletedTask;
            }

            public UniTask OnExitAsync(ISceneLease lease, CancellationToken cancellationToken)
            {
                recorder.Add("exit:" + sceneID);

                if (CancelOnExit != null)
                {
                    CancelOnExit.Cancel();
                }

                if (ExitFailure != null)
                {
                    return UniTask.FromException(ExitFailure);
                }

                return UniTask.CompletedTask;
            }

            public UniTask OnFinalizeAsync(ISceneLease lease, CancellationToken cancellationToken)
            {
                recorder.Add("finalize:" + sceneID);

                if (FinalizeFailure != null)
                {
                    return UniTask.FromException(FinalizeFailure);
                }

                return UniTask.CompletedTask;
            }
        }

        private sealed class RecordingDiagnostics : ISceneFlowDiagnostics
        {
            private readonly List<string> started = new List<string>();
            private readonly List<SceneTransitionResult> finished = new List<SceneTransitionResult>();
            private readonly List<Exception> portExceptions = new List<Exception>();
            private readonly List<SceneFailureCode> portFailureCodes = new List<SceneFailureCode>();

            internal List<string> Started => started;

            internal List<SceneTransitionResult> Finished => finished;

            internal List<Exception> PortExceptions => portExceptions;

            internal List<SceneFailureCode> PortFailureCodes => portFailureCodes;

            internal int CommitPointCount { get; private set; }

            internal void Clear()
            {
                started.Clear();
                finished.Clear();
                portExceptions.Clear();
                portFailureCodes.Clear();
                CommitPointCount = 0;
            }

            public void OnTransitionStarted(string targetSceneID)
            {
                started.Add(targetSceneID);
            }

            public void OnCommitPointReached(string targetSceneID)
            {
                CommitPointCount++;
            }

            public void OnTransitionFinished(in SceneTransitionResult result)
            {
                finished.Add(result);
            }

            public void OnPortException(string sceneID, SceneFailureCode failureCode, Exception exception)
            {
                portExceptions.Add(exception);
                portFailureCodes.Add(failureCode);
            }
        }
    }
}
