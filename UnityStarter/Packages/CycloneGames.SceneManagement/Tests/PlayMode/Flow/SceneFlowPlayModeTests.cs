using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CycloneGames.SceneManagement.Tests.PlayMode
{
    public sealed class SceneFlowPlayModeTests
    {
        private const string FirstSceneID = "playmode-streaming-a";
        private const string SecondSceneID = "playmode-streaming-b";

        private readonly List<Scene> baselineScenes = new List<Scene>();
        private Scene baselineActiveScene;
        private RuntimeSceneLeaseProvider leaseProvider;
        private SceneRootHost rootHost;
        private PersistentSceneProvider persistentSceneProvider;
        private SceneLifecycleRegistry registry;
        private RecordingDiagnostics diagnostics;
        private SceneFlow flow;
        private RecordingLifecycle firstLifecycle;
        private RecordingLifecycle secondLifecycle;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            baselineScenes.Clear();
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                baselineScenes.Add(SceneManager.GetSceneAt(index));
            }

            baselineActiveScene = SceneManager.GetActiveScene();

            leaseProvider = new RuntimeSceneLeaseProvider();
            rootHost = new SceneRootHost();
            registry = new SceneLifecycleRegistry();
            diagnostics = new RecordingDiagnostics();

            persistentSceneProvider = new PersistentSceneProvider(
                new SceneFlowOptions(PersistentSceneMode.RuntimeEmpty, null),
                leaseProvider,
                rootHost,
                new NullSceneFlowDiagnostics());

            yield return persistentSceneProvider.EnsureAsync(CancellationToken.None).ToCoroutine();

            firstLifecycle = new RecordingLifecycle(FirstSceneID);
            secondLifecycle = new RecordingLifecycle(SecondSceneID);
            Assert.That(registry.Register(FirstSceneID, firstLifecycle), Is.True);
            Assert.That(registry.Register(SecondSceneID, secondLifecycle), Is.True);

            flow = new SceneFlow(
                leaseProvider,
                persistentSceneProvider,
                registry,
                new NullSceneTransitionPresenter(),
                new NullSceneMemoryReclaim(),
                diagnostics,
                new SceneFlowOptions(PersistentSceneMode.RuntimeEmpty, null));

            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return persistentSceneProvider.ReleaseAsync(CancellationToken.None).ToCoroutine();

            bool unloadedAny = true;
            while (unloadedAny)
            {
                unloadedAny = false;
                for (int index = 0; index < SceneManager.sceneCount; index++)
                {
                    Scene scene = SceneManager.GetSceneAt(index);
                    if (IsBaselineScene(scene))
                    {
                        continue;
                    }

                    AsyncOperation operation = SceneManager.UnloadSceneAsync(scene);
                    if (operation == null)
                    {
                        continue;
                    }

                    yield return operation;
                    unloadedAny = true;
                    break;
                }
            }

            if (baselineActiveScene.IsValid() && baselineActiveScene.isLoaded)
            {
                SceneManager.SetActiveScene(baselineActiveScene);
            }

            Assert.That(SceneManager.sceneCount, Is.EqualTo(baselineScenes.Count));
        }

        [UnityTest]
        public IEnumerator SwitchToAsync_ActivatesTheTargetAndKeepsThePersistentSceneLoaded()
        {
            Scene persistent = persistentSceneProvider.PersistentScene;

            SceneTransitionResult result = default(SceneTransitionResult);
            yield return flow.SwitchToAsync(FirstSceneID, CancellationToken.None)
                .ToCoroutine(resultValue => result = resultValue);

            Assert.That(result.Status, Is.EqualTo(SceneTransitionStatus.Succeeded));
            Assert.That(flow.CurrentStreamingSceneID, Is.EqualTo(FirstSceneID));
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(leaseProvider.GetScene(FirstSceneID)));
            Assert.That(persistent.isLoaded, Is.True, "The persistent scene must survive a transition.");
            Assert.That(SceneManager.sceneCount, Is.EqualTo(baselineScenes.Count + 2));
            Assert.That(firstLifecycle.EnterCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator SwitchBetweenStreamingScenes_UnloadsThePreviousBeforeActivatingTheNext()
        {
            yield return flow.SwitchToAsync(FirstSceneID, CancellationToken.None).ToCoroutine();
            Scene firstScene = leaseProvider.GetScene(FirstSceneID);

            SceneTransitionResult result = default(SceneTransitionResult);
            yield return flow.SwitchToAsync(SecondSceneID, CancellationToken.None)
                .ToCoroutine(resultValue => result = resultValue);

            Assert.That(result.Status, Is.EqualTo(SceneTransitionStatus.Succeeded));
            Assert.That(firstScene.isLoaded, Is.False, "The previous streaming scene must be unloaded.");
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(leaseProvider.GetScene(SecondSceneID)));
            Assert.That(flow.CurrentStreamingSceneID, Is.EqualTo(SecondSceneID));
            Assert.That(SceneManager.sceneCount, Is.EqualTo(baselineScenes.Count + 2));
            Assert.That(firstLifecycle.ExitCount, Is.EqualTo(1));
            Assert.That(firstLifecycle.FinalizeCount, Is.EqualTo(1));
            Assert.That(secondLifecycle.EnterCount, Is.EqualTo(1));
            Assert.That(diagnostics.CommitPointCount, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator FailedInitialize_UnloadsTheTargetAndFallsBackToThePersistentScene()
        {
            yield return flow.SwitchToAsync(FirstSceneID, CancellationToken.None).ToCoroutine();
            secondLifecycle.InitializeFailure = new InvalidOperationException("initialize failed");

            SceneTransitionResult result = default(SceneTransitionResult);
            yield return flow.SwitchToAsync(SecondSceneID, CancellationToken.None)
                .ToCoroutine(resultValue => result = resultValue);

            Assert.That(result.Status, Is.EqualTo(SceneTransitionStatus.Failed));
            Assert.That(result.FailureCode, Is.EqualTo(SceneFailureCode.LifecycleInitializeFailed));
            Assert.That(leaseProvider.GetUnloadCount(SecondSceneID), Is.EqualTo(1));
            Assert.That(secondLifecycle.FinalizeCount, Is.EqualTo(1));
            Assert.That(secondLifecycle.EnterCount, Is.Zero);
            Assert.That(flow.CurrentStreamingSceneID, Is.Empty);
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(persistentSceneProvider.PersistentScene));
            Assert.That(SceneManager.sceneCount, Is.EqualTo(baselineScenes.Count + 1));
        }

        [UnityTest]
        public IEnumerator ConcurrentSwitch_IsRejectedWhileTheFrameGateIsPending()
        {
            yield return flow.SwitchToAsync(FirstSceneID, CancellationToken.None).ToCoroutine();

            UniTask<SceneTransitionResult> running = flow.SwitchToAsync(SecondSceneID, CancellationToken.None);
            SceneTransitionResult rejected = flow.SwitchToAsync(FirstSceneID, CancellationToken.None)
                .GetAwaiter()
                .GetResult();

            Assert.That(rejected.Status, Is.EqualTo(SceneTransitionStatus.ConcurrentTransition));

            SceneTransitionResult finished = default(SceneTransitionResult);
            yield return running.ToCoroutine(resultValue => finished = resultValue);

            Assert.That(finished.Status, Is.EqualTo(SceneTransitionStatus.Succeeded));
            Assert.That(flow.CurrentStreamingSceneID, Is.EqualTo(SecondSceneID));
        }

        [UnityTest]
        public IEnumerator ExternalActiveSceneRewrite_IsCorrectedOnTheNextTransition()
        {
            yield return flow.SwitchToAsync(FirstSceneID, CancellationToken.None).ToCoroutine();

            SceneManager.SetActiveScene(baselineActiveScene);
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(baselineActiveScene));

            yield return flow.SwitchToAsync(SecondSceneID, CancellationToken.None).ToCoroutine();

            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(leaseProvider.GetScene(SecondSceneID)));
        }

        private bool IsBaselineScene(Scene scene)
        {
            for (int index = 0; index < baselineScenes.Count; index++)
            {
                if (baselineScenes[index] == scene)
                {
                    return true;
                }
            }

            return false;
        }

        private sealed class RuntimeSceneLeaseProvider : ISceneLeaseProvider
        {
            private readonly Dictionary<string, Scene> scenes = new Dictionary<string, Scene>(StringComparer.Ordinal);
            private readonly Dictionary<string, int> unloadCounts = new Dictionary<string, int>(StringComparer.Ordinal);

            public UniTask<ISceneLease> LoadAsync(SceneLoadRequest request, CancellationToken cancellationToken)
            {
                Scene scene = SceneManager.CreateScene(request.SceneID);
                scenes[request.SceneID] = scene;
                return UniTask.FromResult<ISceneLease>(new RuntimeSceneLease(request.SceneID, scene, this));
            }

            internal Scene GetScene(string sceneID)
            {
                return scenes[sceneID];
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
        }

        private sealed class RuntimeSceneLease : ISceneLease
        {
            private readonly Scene scene;
            private readonly RuntimeSceneLeaseProvider owner;

            internal RuntimeSceneLease(string sceneID, Scene scene, RuntimeSceneLeaseProvider owner)
            {
                SceneID = sceneID;
                this.scene = scene;
                this.owner = owner;
            }

            public string SceneID { get; }

            public Scene Scene => scene;

            public bool IsLoaded => scene.IsValid() && scene.isLoaded;

            public UniTask UnloadAsync(CancellationToken cancellationToken)
            {
                owner.RecordUnload(SceneID);
                return SceneManager.UnloadSceneAsync(scene).ToUniTask(cancellationToken: cancellationToken);
            }
        }

        private sealed class RecordingLifecycle : ISceneLifecycle
        {
            private readonly string sceneID;

            internal RecordingLifecycle(string sceneID)
            {
                this.sceneID = sceneID;
            }

            internal Exception InitializeFailure { get; set; }

            internal int EnterCount { get; private set; }

            internal int ExitCount { get; private set; }

            internal int FinalizeCount { get; private set; }

            public UniTask OnInitializeAsync(
                ISceneLease lease,
                ISceneTransitionProgressSink progress,
                CancellationToken cancellationToken)
            {
                if (InitializeFailure != null)
                {
                    return UniTask.FromException(InitializeFailure);
                }

                progress.Report(new SceneTransitionProgress(sceneID, SceneFlowState.Commit, 1f));
                return UniTask.CompletedTask;
            }

            public UniTask OnEnterAsync(ISceneLease lease, CancellationToken cancellationToken)
            {
                EnterCount++;
                return UniTask.CompletedTask;
            }

            public UniTask OnExitAsync(ISceneLease lease, CancellationToken cancellationToken)
            {
                ExitCount++;
                return UniTask.CompletedTask;
            }

            public UniTask OnFinalizeAsync(ISceneLease lease, CancellationToken cancellationToken)
            {
                FinalizeCount++;
                return UniTask.CompletedTask;
            }
        }

        private sealed class RecordingDiagnostics : ISceneFlowDiagnostics
        {
            internal int CommitPointCount { get; private set; }

            public void OnTransitionStarted(string targetSceneID)
            {
            }

            public void OnCommitPointReached(string targetSceneID)
            {
                CommitPointCount++;
            }

            public void OnTransitionFinished(in SceneTransitionResult result)
            {
            }

            public void OnPortException(string sceneID, SceneFailureCode failureCode, Exception exception)
            {
            }
        }
    }
}
