#if CYCLONEGAMES_HAS_ASSETMANAGEMENT
using System;
using System.Threading;

using Cysharp.Threading.Tasks;

using NUnit.Framework;

using UnityEngine.SceneManagement;

using CycloneGames.AssetManagement.Runtime;
using CycloneGames.SceneManagement.Runtime;

namespace CycloneGames.SceneManagement.Integrations.AssetManagement.Tests.Editor
{
    public sealed class AssetManagementSceneLeaseProviderTests
    {
        private const string SceneID = "Scenes/Main";

        [Test]
        public void Constructor_RejectsAMissingSceneLoader()
        {
            Assert.Throws<ArgumentNullException>(() => new AssetManagementSceneLeaseProvider(null));
        }

        [Test]
        public void LoadAsync_LoadsAdditiveAndForwardsBucketTagAndOwner()
        {
            FakeSceneLoader loader = CreateLoader(SceneManager.GetActiveScene());
            AssetManagementSceneLeaseProvider provider = new AssetManagementSceneLeaseProvider(loader);

            ISceneLease lease = Load(provider, new SceneLoadRequest(SceneID, "Gameplay.Level01", "Streaming", "SceneFlow"));

            Assert.That(loader.LoadCount, Is.EqualTo(1));
            Assert.That(loader.LastLocation, Is.EqualTo(SceneID));
            Assert.That(loader.LastParameters.loadSceneMode, Is.EqualTo(LoadSceneMode.Additive));
            Assert.That(loader.LastActivationMode, Is.EqualTo(SceneActivationMode.ActivateOnLoad));
            Assert.That(loader.LastBucket, Is.EqualTo("Gameplay.Level01"));
            Assert.That(loader.LastTag, Is.EqualTo("Streaming"));
            Assert.That(loader.LastOwner, Is.EqualTo("SceneFlow"));
            Assert.That(lease.SceneID, Is.EqualTo(SceneID));
            Assert.That(lease.IsLoaded, Is.True);
        }

        [Test]
        public void LoadAsync_RejectsACancelledTokenBeforeProviderMutation()
        {
            FakeSceneLoader loader = CreateLoader(SceneManager.GetActiveScene());
            AssetManagementSceneLeaseProvider provider = new AssetManagementSceneLeaseProvider(loader);

            Assert.Throws<OperationCanceledException>(
                () => { _ = provider.LoadAsync(new SceneLoadRequest(SceneID), new CancellationToken(true)).GetAwaiter().GetResult(); });
            Assert.That(loader.LoadCount, Is.Zero);
            Assert.That(loader.UnloadCount, Is.Zero);
        }

        [Test]
        public void LoadAsync_CancellationAfterTheLoadStartedWaitsForTheTerminalStateAndReleases()
        {
            using CancellationTokenSource cancellation = new CancellationTokenSource();
            FakeSceneLoader loader = CreateLoader(SceneManager.GetActiveScene());
            loader.OnLoadStarted = cancellation.Cancel;
            AssetManagementSceneLeaseProvider provider = new AssetManagementSceneLeaseProvider(loader);

            Assert.Throws<OperationCanceledException>(
                () => { _ = provider.LoadAsync(new SceneLoadRequest(SceneID), cancellation.Token).GetAwaiter().GetResult(); });

            Assert.That(loader.LoadCount, Is.EqualTo(1));
            Assert.That(loader.UnloadCount, Is.EqualTo(1));
            Assert.That(loader.LastUnloadToken, Is.EqualTo(CancellationToken.None));
            Assert.That(((FakeSceneHandle)loader.LastUnloadedHandle).DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void LoadAsync_ReleasesTheHandleWhenTheProviderLoadFails()
        {
            FakeSceneHandle handle = new FakeSceneHandle(
                UniTask.FromException(new InvalidOperationException("address not found")),
                SceneManager.GetActiveScene());
            FakeSceneLoader loader = new FakeSceneLoader { NextHandle = handle };
            AssetManagementSceneLeaseProvider provider = new AssetManagementSceneLeaseProvider(loader);

            Assert.Throws<InvalidOperationException>(
                () => { _ = provider.LoadAsync(new SceneLoadRequest(SceneID), CancellationToken.None).GetAwaiter().GetResult(); });

            Assert.That(loader.UnloadCount, Is.EqualTo(1));
            Assert.That(handle.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void LoadAsync_AggregatesWhenCleanupAlsoFails()
        {
            FakeSceneLoader loader = CreateLoader(SceneManager.GetActiveScene());
            loader.NextHandle = new FakeSceneHandle(
                UniTask.FromException(new InvalidOperationException("address not found")),
                SceneManager.GetActiveScene());
            loader.UnloadFailure = new InvalidOperationException("unload rejected");
            AssetManagementSceneLeaseProvider provider = new AssetManagementSceneLeaseProvider(loader);

            Assert.Throws<AggregateException>(
                () => { _ = provider.LoadAsync(new SceneLoadRequest(SceneID), CancellationToken.None).GetAwaiter().GetResult(); });
        }

        [Test]
        public void LoadAsync_RejectsASceneThatIsNotLoaded()
        {
            FakeSceneHandle handle = new FakeSceneHandle(UniTask.CompletedTask, default);
            FakeSceneLoader loader = new FakeSceneLoader { NextHandle = handle };
            AssetManagementSceneLeaseProvider provider = new AssetManagementSceneLeaseProvider(loader);

            Assert.Throws<InvalidOperationException>(
                () => { _ = provider.LoadAsync(new SceneLoadRequest(SceneID), CancellationToken.None).GetAwaiter().GetResult(); });

            Assert.That(loader.UnloadCount, Is.EqualTo(1));
            Assert.That(handle.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void LoadAsync_RejectsAMissingHandleWithoutTouchingTheProvider()
        {
            FakeSceneLoader loader = new FakeSceneLoader { NextHandle = null };
            AssetManagementSceneLeaseProvider provider = new AssetManagementSceneLeaseProvider(loader);

            Assert.Throws<InvalidOperationException>(
                () => { _ = provider.LoadAsync(new SceneLoadRequest(SceneID), CancellationToken.None).GetAwaiter().GetResult(); });

            Assert.That(loader.UnloadCount, Is.Zero);
        }

        [Test]
        public void UnloadAsync_UnloadsAuthoritativelyThenReleasesTheWrapper()
        {
            FakeSceneLoader loader = CreateLoader(SceneManager.GetActiveScene());
            FakeSceneHandle handle = (FakeSceneHandle)loader.NextHandle;
            AssetManagementSceneLeaseProvider provider = new AssetManagementSceneLeaseProvider(loader);
            ISceneLease lease = Load(provider, new SceneLoadRequest(SceneID));

            lease.UnloadAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(loader.UnloadCount, Is.EqualTo(1));
            Assert.That(loader.LastUnloadedHandle, Is.SameAs(handle));
            Assert.That(handle.DisposeCount, Is.EqualTo(1));
            Assert.That(lease.IsLoaded, Is.False);
        }

        [Test]
        public void UnloadAsync_KeepsTheHandleForARetryWhenTheAuthoritativeUnloadFails()
        {
            FakeSceneLoader loader = CreateLoader(SceneManager.GetActiveScene());
            FakeSceneHandle handle = (FakeSceneHandle)loader.NextHandle;
            AssetManagementSceneLeaseProvider provider = new AssetManagementSceneLeaseProvider(loader);
            ISceneLease lease = Load(provider, new SceneLoadRequest(SceneID));

            loader.UnloadFailure = new InvalidOperationException("unload rejected");
            Assert.Throws<InvalidOperationException>(
                () => { lease.UnloadAsync(CancellationToken.None).GetAwaiter().GetResult(); });
            Assert.That(handle.DisposeCount, Is.Zero);

            loader.UnloadFailure = null;
            lease.UnloadAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(loader.UnloadCount, Is.EqualTo(2));
            Assert.That(handle.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void UnloadAsync_DoesNotReEnterTheProviderAfterASuccessfulRelease()
        {
            FakeSceneLoader loader = CreateLoader(SceneManager.GetActiveScene());
            AssetManagementSceneLeaseProvider provider = new AssetManagementSceneLeaseProvider(loader);
            ISceneLease lease = Load(provider, new SceneLoadRequest(SceneID));

            lease.UnloadAsync(CancellationToken.None).GetAwaiter().GetResult();
            lease.UnloadAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(loader.UnloadCount, Is.EqualTo(1));
        }

        private static FakeSceneLoader CreateLoader(Scene scene)
        {
            return new FakeSceneLoader { NextHandle = new FakeSceneHandle(UniTask.CompletedTask, scene) };
        }

        private static ISceneLease Load(AssetManagementSceneLeaseProvider provider, SceneLoadRequest request)
        {
            return provider.LoadAsync(request, CancellationToken.None).GetAwaiter().GetResult();
        }

        private sealed class FakeSceneHandle : ISceneHandle
        {
            private readonly UniTask task;

            internal FakeSceneHandle(UniTask task, Scene scene)
            {
                this.task = task;
                Scene = scene;
            }

            public string ScenePath => "Fake/Scene";

            public Scene Scene { get; }

            public SceneActivationMode ActivationMode => SceneActivationMode.ActivateOnLoad;

            public SceneActivationState ActivationState => SceneActivationState.Activated;

            public bool SupportsManualActivation => true;

            public bool IsDone => task.Status != UniTaskStatus.Pending;

            public float Progress => 1f;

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

        private sealed class FakeSceneLoader : IAssetSceneLoader
        {
            internal ISceneHandle NextHandle;
            internal Exception UnloadFailure;
            internal Action OnLoadStarted;
            internal int LoadCount;
            internal int UnloadCount;
            internal string LastLocation;
            internal LoadSceneParameters LastParameters;
            internal SceneActivationMode LastActivationMode;
            internal string LastBucket;
            internal string LastTag;
            internal string LastOwner;
            internal ISceneHandle LastUnloadedHandle;
            internal CancellationToken LastUnloadToken;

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
                LastLocation = sceneLocation;
                LastParameters = loadParameters;
                LastActivationMode = activationMode;
                LastBucket = bucket;
                LastTag = tag;
                LastOwner = owner;
                OnLoadStarted?.Invoke();
                return NextHandle;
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

            public UniTask UnloadSceneAsync(ISceneHandle sceneHandle, CancellationToken cancellationToken = default)
            {
                UnloadCount++;
                LastUnloadedHandle = sceneHandle;
                LastUnloadToken = cancellationToken;
                return UnloadFailure == null ? UniTask.CompletedTask : UniTask.FromException(UnloadFailure);
            }
        }
    }
}
#endif
