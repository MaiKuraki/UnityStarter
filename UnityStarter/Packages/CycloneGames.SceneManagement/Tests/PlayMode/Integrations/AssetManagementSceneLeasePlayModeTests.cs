#if CYCLONEGAMES_HAS_ASSETMANAGEMENT
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;

using Cysharp.Threading.Tasks;

using NUnit.Framework;

using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

using CycloneGames.AssetManagement.Runtime;
using CycloneGames.SceneManagement.Runtime;

namespace CycloneGames.SceneManagement.Integrations.AssetManagement.Tests.PlayMode
{
    public sealed class AssetManagementSceneLeasePlayModeTests
    {
        private readonly List<Scene> baselineScenes = new List<Scene>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            baselineScenes.Clear();
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                baselineScenes.Add(SceneManager.GetSceneAt(index));
            }

            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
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
        }

        [UnityTest]
        public IEnumerator LoadAsync_CreatesAnAdditiveSceneAndReturnsALoadedLease()
        {
            return UniTask.ToCoroutine(async () =>
            {
                RuntimeSceneLoader loader = new RuntimeSceneLoader();
                AssetManagementSceneLeaseProvider provider = new AssetManagementSceneLeaseProvider(loader);
                int baselineCount = SceneManager.sceneCount;

                ISceneLease lease = await provider.LoadAsync(
                    new SceneLoadRequest("Scenes/Main", "Gameplay.Level01", "Streaming", "SceneFlow"),
                    CancellationToken.None);

                Assert.That(loader.LastParameters.loadSceneMode, Is.EqualTo(LoadSceneMode.Additive));
                Assert.That(loader.LastBucket, Is.EqualTo("Gameplay.Level01"));
                Assert.That(loader.LastTag, Is.EqualTo("Streaming"));
                Assert.That(loader.LastOwner, Is.EqualTo("SceneFlow"));
                Assert.That(lease.Scene.IsValid(), Is.True);
                Assert.That(lease.IsLoaded, Is.True);
                Assert.That(SceneManager.sceneCount, Is.EqualTo(baselineCount + 1));

                await lease.UnloadAsync(CancellationToken.None);
            });
        }

        [UnityTest]
        public IEnumerator UnloadAsync_UnloadsThroughTheProviderAndReturnsToTheBaseline()
        {
            return UniTask.ToCoroutine(async () =>
            {
                RuntimeSceneLoader loader = new RuntimeSceneLoader();
                AssetManagementSceneLeaseProvider provider = new AssetManagementSceneLeaseProvider(loader);
                int baselineCount = SceneManager.sceneCount;

                ISceneLease lease = await provider.LoadAsync(
                    new SceneLoadRequest("Scenes/Main"),
                    CancellationToken.None);
                RuntimeSceneHandle handle = (RuntimeSceneHandle)loader.LastCreatedHandle;

                await lease.UnloadAsync(CancellationToken.None);

                Assert.That(loader.UnloadCount, Is.EqualTo(1));
                Assert.That(handle.DisposeCount, Is.EqualTo(1));
                Assert.That(lease.IsLoaded, Is.False);
                Assert.That(SceneManager.sceneCount, Is.EqualTo(baselineCount));
            });
        }

        [UnityTest]
        public IEnumerator LoadAsync_CancellationAfterTheLoadStartedReleasesTheScene()
        {
            return UniTask.ToCoroutine(async () =>
            {
                using CancellationTokenSource cancellation = new CancellationTokenSource();
                RuntimeSceneLoader loader = new RuntimeSceneLoader();
                loader.OnLoadStarted = cancellation.Cancel;
                AssetManagementSceneLeaseProvider provider = new AssetManagementSceneLeaseProvider(loader);
                int baselineCount = SceneManager.sceneCount;

                try
                {
                    await provider.LoadAsync(new SceneLoadRequest("Scenes/Main"), cancellation.Token);
                    Assert.Fail("A cancelled acquisition must surface as OperationCanceledException.");
                }
                catch (OperationCanceledException)
                {
                }

                Assert.That(loader.UnloadCount, Is.EqualTo(1));
                Assert.That(((RuntimeSceneHandle)loader.LastUnloadedHandle).DisposeCount, Is.EqualTo(1));
                Assert.That(SceneManager.sceneCount, Is.EqualTo(baselineCount));
            });
        }

        [UnityTest]
        public IEnumerator LoadAsync_ReportsProviderProgressWhileTheLoadIsPending()
        {
            return UniTask.ToCoroutine(async () =>
            {
                UniTaskCompletionSource completion = new UniTaskCompletionSource();
                RuntimeSceneLoader loader = new RuntimeSceneLoader { PendingCompletion = completion };
                RecordingProgressSink sink = new RecordingProgressSink();
                AssetManagementSceneLeaseProvider provider = new AssetManagementSceneLeaseProvider(loader, sink);

                UniTask<ISceneLease> load = provider.LoadAsync(
                    new SceneLoadRequest("Scenes/Main"),
                    CancellationToken.None);

                await UniTask.Yield();
                await UniTask.Yield();
                completion.TrySetResult();

                ISceneLease lease = await load;

                Assert.That(sink.ReportCount, Is.GreaterThan(0));
                Assert.That(sink.LastProgress, Is.EqualTo(1f));
                Assert.That(sink.LastSceneID, Is.EqualTo("Scenes/Main"));

                await lease.UnloadAsync(CancellationToken.None);
            });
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

        private sealed class RecordingProgressSink : ISceneTransitionProgressSink
        {
            internal int ReportCount { get; private set; }

            internal float LastProgress { get; private set; }

            internal string LastSceneID { get; private set; }

            public void Report(in SceneTransitionProgress progress)
            {
                ReportCount++;
                LastProgress = progress.NormalizedProgress;
                LastSceneID = progress.SceneID;
            }
        }

        private sealed class RuntimeSceneHandle : ISceneHandle
        {
            private readonly UniTask task;

            internal RuntimeSceneHandle(Scene scene, UniTask task)
            {
                Scene = scene;
                this.task = task;
            }

            public string ScenePath => Scene.name;

            public Scene Scene { get; }

            public SceneActivationMode ActivationMode => SceneActivationMode.ActivateOnLoad;

            public SceneActivationState ActivationState => SceneActivationState.Activated;

            public bool SupportsManualActivation => true;

            public bool IsDone => task.Status != UniTaskStatus.Pending;

            public float Progress => IsDone ? 1f : 0.4f;

            public string Error => string.Empty;

            public UniTask Task => task;

            internal int DisposeCount { get; private set; }

            public void WaitForAsyncComplete()
            {
            }

            public UniTask ActivateAsync(CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }

            public void Dispose()
            {
                DisposeCount++;
            }
        }

        private sealed class RuntimeSceneLoader : IAssetSceneLoader
        {
            internal UniTaskCompletionSource PendingCompletion;
            internal Action OnLoadStarted;
            internal int LoadCount;
            internal int UnloadCount;
            internal LoadSceneParameters LastParameters;
            internal string LastBucket;
            internal string LastTag;
            internal string LastOwner;
            internal ISceneHandle LastCreatedHandle;
            internal ISceneHandle LastUnloadedHandle;

            public ISceneHandle LoadSceneAsync(
                string sceneLocation,
                LoadSceneParameters loadParameters,
                SceneActivationMode activationMode,
                int priority = 100,
                string bucket = null,
                string tag = null,
                string owner = null)
            {
                LoadCount++;
                LastParameters = loadParameters;
                LastBucket = bucket;
                LastTag = tag;
                LastOwner = owner;
                OnLoadStarted?.Invoke();

                Scene scene = SceneManager.CreateScene(sceneLocation);
                LastCreatedHandle = new RuntimeSceneHandle(
                    scene,
                    PendingCompletion == null ? UniTask.CompletedTask : PendingCompletion.Task);
                return LastCreatedHandle;
            }

            public ISceneHandle LoadSceneAsync(
                string sceneLocation,
                LoadSceneMode loadMode = LoadSceneMode.Single,
                bool activateOnLoad = true,
                int priority = 100,
                string bucket = null,
                string tag = null,
                string owner = null)
            {
                throw new NotSupportedException();
            }

            public async UniTask UnloadSceneAsync(ISceneHandle sceneHandle, CancellationToken cancellationToken = default)
            {
                UnloadCount++;
                LastUnloadedHandle = sceneHandle;

                Scene scene = sceneHandle.Scene;
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    return;
                }

                AsyncOperation operation = SceneManager.UnloadSceneAsync(scene);
                if (operation != null)
                {
                    await operation;
                }
            }
        }
    }
}
#endif
