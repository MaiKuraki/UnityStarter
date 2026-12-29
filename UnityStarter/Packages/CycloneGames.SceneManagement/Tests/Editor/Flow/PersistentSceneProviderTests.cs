using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;
using NUnit.Framework;
using UnityEngine.SceneManagement;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    public sealed class PersistentSceneProviderTests
    {
        [Test]
        public void Constructor_RejectsMissingPorts()
        {
            SceneFlowOptions options = new SceneFlowOptions(PersistentSceneMode.RuntimeEmpty, null);
            SceneRootHost host = new SceneRootHost();
            ISceneFlowDiagnostics diagnostics = new NullSceneFlowDiagnostics();
            RecordingLeaseProvider leaseProvider = new RecordingLeaseProvider(SceneManager.GetActiveScene());

            Assert.Throws<ArgumentNullException>(
                () => new PersistentSceneProvider(options, null, host, diagnostics));
            Assert.Throws<ArgumentNullException>(
                () => new PersistentSceneProvider(options, leaseProvider, null, diagnostics));
            Assert.Throws<ArgumentNullException>(
                () => new PersistentSceneProvider(options, leaseProvider, host, null));
        }

        [Test]
        public void FreshProvider_HoldsNoPersistentScene()
        {
            PersistentSceneProvider provider = CreateProvider(PersistentSceneMode.RuntimeEmpty, null);

            Assert.That(provider.HasPersistentScene, Is.False);
            Assert.That(provider.PersistentScene.IsValid(), Is.False);
            Assert.That(provider.Mode, Is.EqualTo(PersistentSceneMode.RuntimeEmpty));
        }

        [Test]
        public void AdoptActive_EnsureClaimsTheActiveSceneAndStaysIdempotent()
        {
            Scene active = SceneManager.GetActiveScene();
            PersistentSceneProvider provider = CreateProvider(PersistentSceneMode.AdoptActive, null);

            provider.EnsureAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(provider.HasPersistentScene, Is.True);
            Assert.That(UnitySceneApiCompat.IsSameScene(provider.PersistentScene, active), Is.True);
            Assert.That(provider.Mode, Is.EqualTo(PersistentSceneMode.AdoptActive));

            provider.EnsureAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(UnitySceneApiCompat.IsSameScene(provider.PersistentScene, active), Is.True);
        }

        [Test]
        public void AdoptActive_EnsureRejectsACancelledToken()
        {
            PersistentSceneProvider provider = CreateProvider(PersistentSceneMode.AdoptActive, null);

            Assert.Throws<OperationCanceledException>(
                () => provider.EnsureAsync(new CancellationToken(true)).GetAwaiter().GetResult());
            Assert.That(provider.HasPersistentScene, Is.False);
        }

        [Test]
        public void ProjectScene_LoadsThroughTheProviderAndReleasesAuthoritatively()
        {
            RecordingLeaseProvider leaseProvider = new RecordingLeaseProvider(SceneManager.GetActiveScene());
            PersistentSceneProvider provider = CreateProvider(
                PersistentSceneMode.ProjectScene,
                "persistent-scene",
                leaseProvider);

            provider.EnsureAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(leaseProvider.LoadCount, Is.EqualTo(1));
            Assert.That(leaseProvider.LastRequest.SceneID, Is.EqualTo("persistent-scene"));
            Assert.That(provider.HasPersistentScene, Is.True);
            Assert.That(provider.Mode, Is.EqualTo(PersistentSceneMode.ProjectScene));

            provider.ReplaceAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(leaseProvider.LoadCount, Is.EqualTo(1), "An established target mode must not reload.");
            Assert.That(leaseProvider.UnloadCount, Is.EqualTo(0));

            provider.ReleaseAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(leaseProvider.UnloadCount, Is.EqualTo(1));
            Assert.That(provider.HasPersistentScene, Is.False);

            provider.ReleaseAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(leaseProvider.UnloadCount, Is.EqualTo(1), "Release must stay idempotent.");
        }

        [Test]
        public void ProjectScene_LoadFailureLeavesNoPersistentScene()
        {
            RecordingLeaseProvider leaseProvider = new RecordingLeaseProvider(SceneManager.GetActiveScene());
            leaseProvider.LoadFailure = new InvalidOperationException("address not found");
            PersistentSceneProvider provider = CreateProvider(
                PersistentSceneMode.ProjectScene,
                "persistent-scene",
                leaseProvider);

            Assert.Throws<InvalidOperationException>(
                () => provider.EnsureAsync(CancellationToken.None).GetAwaiter().GetResult());

            Assert.That(provider.HasPersistentScene, Is.False);
            Assert.That(provider.PersistentScene.IsValid(), Is.False);
        }

        [Test]
        public void ProjectScene_NullLeaseIsRejected()
        {
            RecordingLeaseProvider leaseProvider = new RecordingLeaseProvider(SceneManager.GetActiveScene());
            leaseProvider.ReturnNullLease = true;
            PersistentSceneProvider provider = CreateProvider(
                PersistentSceneMode.ProjectScene,
                "persistent-scene",
                leaseProvider);

            Assert.Throws<InvalidOperationException>(
                () => provider.EnsureAsync(CancellationToken.None).GetAwaiter().GetResult());

            Assert.That(provider.HasPersistentScene, Is.False);
        }

        [Test]
        public void Release_WithoutAPersistentSceneCompletesImmediately()
        {
            PersistentSceneProvider provider = CreateProvider(PersistentSceneMode.RuntimeEmpty, null);

            Assert.DoesNotThrow(() => provider.ReleaseAsync(CancellationToken.None).GetAwaiter().GetResult());
            Assert.That(provider.HasPersistentScene, Is.False);
        }

        private static PersistentSceneProvider CreateProvider(
            PersistentSceneMode mode,
            string persistentSceneID)
        {
            return CreateProvider(
                mode,
                persistentSceneID,
                new RecordingLeaseProvider(SceneManager.GetActiveScene()));
        }

        private static PersistentSceneProvider CreateProvider(
            PersistentSceneMode mode,
            string persistentSceneID,
            RecordingLeaseProvider leaseProvider)
        {
            return new PersistentSceneProvider(
                new SceneFlowOptions(mode, persistentSceneID),
                leaseProvider,
                new SceneRootHost(),
                new NullSceneFlowDiagnostics());
        }

        private sealed class RecordingLeaseProvider : ISceneLeaseProvider
        {
            private readonly Scene scene;

            public RecordingLeaseProvider(Scene scene)
            {
                this.scene = scene;
            }

            public int LoadCount { get; private set; }

            public int UnloadCount { get; private set; }

            public SceneLoadRequest LastRequest { get; private set; }

            public Exception LoadFailure { get; set; }

            public bool ReturnNullLease { get; set; }

            public UniTask<ISceneLease> LoadAsync(
                SceneLoadRequest request,
                CancellationToken cancellationToken)
            {
                LoadCount++;
                LastRequest = request;

                if (LoadFailure != null)
                {
                    return UniTask.FromException<ISceneLease>(LoadFailure);
                }

                if (ReturnNullLease)
                {
                    return UniTask.FromResult<ISceneLease>(null);
                }

                return UniTask.FromResult<ISceneLease>(new RecordingLease(request.SceneID, scene, this));
            }

            internal void RecordUnload()
            {
                UnloadCount++;
            }
        }

        private sealed class RecordingLease : ISceneLease
        {
            private readonly Scene scene;
            private readonly RecordingLeaseProvider owner;

            public RecordingLease(string sceneID, Scene scene, RecordingLeaseProvider owner)
            {
                SceneID = sceneID;
                this.scene = scene;
                this.owner = owner;
            }

            public string SceneID { get; }

            public Scene Scene => scene;

            public bool IsLoaded => true;

            public UniTask UnloadAsync(CancellationToken cancellationToken)
            {
                owner.RecordUnload();
                return UniTask.CompletedTask;
            }
        }
    }
}
