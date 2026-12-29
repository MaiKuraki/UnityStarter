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
    public sealed class PersistentSceneProviderPlayModeTests
    {
        private readonly List<Scene> baselineScenes = new List<Scene>();
        private readonly List<GameObject> createdObjects = new List<GameObject>();
        private Scene baselineActiveScene;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            baselineScenes.Clear();
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                baselineScenes.Add(SceneManager.GetSceneAt(index));
            }

            baselineActiveScene = SceneManager.GetActiveScene();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (int index = 0; index < createdObjects.Count; index++)
            {
                if (createdObjects[index] != null)
                {
                    UnityEngine.Object.Destroy(createdObjects[index]);
                }
            }

            createdObjects.Clear();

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
        public IEnumerator RuntimeEmpty_EnsureCreatesALightNeutralPersistentScene()
        {
            SceneRootHost host = new SceneRootHost();
            PersistentSceneProvider provider = CreateProvider(PersistentSceneMode.RuntimeEmpty, null, host);

            yield return provider.EnsureAsync(CancellationToken.None).ToCoroutine();

            Assert.That(provider.HasPersistentScene, Is.True);
            Assert.That(provider.Mode, Is.EqualTo(PersistentSceneMode.RuntimeEmpty));
            Assert.That(SceneManager.sceneCount, Is.EqualTo(baselineScenes.Count + 1));

            Scene persistent = provider.PersistentScene;
            Assert.That(persistent.isLoaded, Is.True);
            AssertLightingNeutral(persistent);

            yield return provider.EnsureAsync(CancellationToken.None).ToCoroutine();

            Assert.That(SceneManager.sceneCount, Is.EqualTo(baselineScenes.Count + 1));
            Assert.That(UnitySceneApiCompat.IsSameScene(provider.PersistentScene, persistent), Is.True);

            yield return provider.ReleaseAsync(CancellationToken.None).ToCoroutine();

            Assert.That(provider.HasPersistentScene, Is.False);
            Assert.That(SceneManager.sceneCount, Is.EqualTo(baselineScenes.Count));
        }

        [UnityTest]
        public IEnumerator AdoptActive_ReplaceCreatesTheSteadySceneAndMigratesRegisteredRoots()
        {
            Scene adopted = SceneManager.CreateScene("AdoptedBootScene");
            SceneManager.SetActiveScene(adopted);

            SceneRootHost host = new SceneRootHost();
            PersistentSceneProvider provider = CreateProvider(PersistentSceneMode.AdoptActive, null, host);

            yield return provider.EnsureAsync(CancellationToken.None).ToCoroutine();

            Assert.That(UnitySceneApiCompat.IsSameScene(provider.PersistentScene, adopted), Is.True);

            GameObject serviceRoot = CreateObject("service-root");
            Assert.That(host.TryRegister(serviceRoot), Is.True);
            Assert.That(UnitySceneApiCompat.IsSameScene(serviceRoot.scene, adopted), Is.True);

            yield return provider.ReplaceAsync(CancellationToken.None).ToCoroutine();

            Scene persistent = provider.PersistentScene;

            Assert.That(UnitySceneApiCompat.IsSameScene(persistent, adopted), Is.False);
            Assert.That(persistent.isLoaded, Is.True);
            Assert.That(provider.Mode, Is.EqualTo(PersistentSceneMode.RuntimeEmpty));
            Assert.That(adopted.isLoaded, Is.False, "The borrowed scene must be unloaded after the replacement.");
            Assert.That(UnitySceneApiCompat.IsSameScene(serviceRoot.scene, persistent), Is.True);
            Assert.That(UnitySceneApiCompat.IsSameScene(host.HostScene, persistent), Is.True);
        }

        [UnityTest]
        public IEnumerator ExternalUnload_TurnsHasPersistentSceneFalse()
        {
            PersistentSceneProvider provider = CreateProvider(
                PersistentSceneMode.RuntimeEmpty,
                null,
                new SceneRootHost());

            yield return provider.EnsureAsync(CancellationToken.None).ToCoroutine();

            Scene persistent = provider.PersistentScene;
            AsyncOperation operation = SceneManager.UnloadSceneAsync(persistent);
            Assert.That(operation, Is.Not.Null);
            yield return operation;

            Assert.That(provider.HasPersistentScene, Is.False);
            Assert.That(provider.PersistentScene.IsValid(), Is.False);
        }

        [Test]
        public void ActiveScenePolicy_ReappliesTheSceneAfterAnExternalRewrite()
        {
            Scene first = SceneManager.CreateScene("PolicyFirst");
            Scene second = SceneManager.CreateScene("PolicySecond");

            SceneActiveScenePolicy.Activate(first);
            Assert.That(SceneActiveScenePolicy.IsActive(first), Is.True);

            SceneManager.SetActiveScene(second);
            Assert.That(SceneActiveScenePolicy.IsActive(first), Is.False);

            SceneActiveScenePolicy.Activate(first);
            Assert.That(SceneActiveScenePolicy.IsActive(first), Is.True);

            Assert.Throws<InvalidOperationException>(() => SceneActiveScenePolicy.Activate(default(Scene)));
        }

        [UnityTest]
        public IEnumerator ProjectScene_LoadsThroughTheProviderAndReleasesAuthoritatively()
        {
            RuntimeSceneLeaseProvider leaseProvider = new RuntimeSceneLeaseProvider("LeasedPersistentScene");
            PersistentSceneProvider provider = CreateProvider(
                PersistentSceneMode.ProjectScene,
                "persistent-scene",
                new SceneRootHost(),
                leaseProvider);

            yield return provider.EnsureAsync(CancellationToken.None).ToCoroutine();

            Assert.That(leaseProvider.LoadCount, Is.EqualTo(1));
            Assert.That(provider.HasPersistentScene, Is.True);
            Assert.That(SceneManager.sceneCount, Is.EqualTo(baselineScenes.Count + 1));

            yield return provider.ReplaceAsync(CancellationToken.None).ToCoroutine();

            Assert.That(leaseProvider.LoadCount, Is.EqualTo(1), "An established target mode must not reload.");

            yield return provider.ReleaseAsync(CancellationToken.None).ToCoroutine();

            Assert.That(leaseProvider.UnloadCount, Is.EqualTo(1));
            Assert.That(provider.HasPersistentScene, Is.False);
            Assert.That(SceneManager.sceneCount, Is.EqualTo(baselineScenes.Count));

            yield return provider.ReleaseAsync(CancellationToken.None).ToCoroutine();

            Assert.That(leaseProvider.UnloadCount, Is.EqualTo(1), "Release must stay idempotent.");
        }

        [UnityTest]
        public IEnumerator ReplaceFailure_KeepsTheBorrowedSceneAndRollsBackTheNewScene()
        {
            Scene adopted = SceneManager.CreateScene("AdoptedBootScene");
            SceneManager.SetActiveScene(adopted);

            SceneRootHost host = new SceneRootHost();
            PersistentSceneProvider provider = CreateProvider(PersistentSceneMode.AdoptActive, null, host);

            yield return provider.EnsureAsync(CancellationToken.None).ToCoroutine();

            GameObject serviceRoot = CreateObject("service-root");
            GameObject serviceParent = CreateObject("service-parent");
            Assert.That(host.TryRegister(serviceRoot), Is.True);
            serviceRoot.transform.SetParent(serviceParent.transform, false);

            int scenesBeforeReplace = SceneManager.sceneCount;
            Exception failure = null;
            yield return provider.ReplaceAsync(CancellationToken.None).ToCoroutine(exception => failure = exception);

            Assert.That(failure, Is.InstanceOf<InvalidOperationException>());
            Assert.That(provider.HasPersistentScene, Is.True);
            Assert.That(UnitySceneApiCompat.IsSameScene(provider.PersistentScene, adopted), Is.True);
            Assert.That(adopted.isLoaded, Is.True);
            Assert.That(UnitySceneApiCompat.IsSameScene(host.HostScene, adopted), Is.True);
            Assert.That(SceneManager.sceneCount, Is.EqualTo(scenesBeforeReplace), "The rolled back scene must be unloaded.");
        }

        [UnityTest]
        public IEnumerator RenderedFrameGate_WaitsForAtLeastOneFrame()
        {
            int startFrame = Time.frameCount;

            yield return UnitySceneApiCompat.WaitForRenderedFrameAsync(CancellationToken.None).ToCoroutine();

            Assert.That(Time.frameCount, Is.GreaterThan(startFrame));
        }

        private static PersistentSceneProvider CreateProvider(
            PersistentSceneMode mode,
            string persistentSceneID,
            SceneRootHost host)
        {
            return CreateProvider(
                mode,
                persistentSceneID,
                host,
                new RuntimeSceneLeaseProvider("UnusedPersistentScene"));
        }

        private static PersistentSceneProvider CreateProvider(
            PersistentSceneMode mode,
            string persistentSceneID,
            SceneRootHost host,
            ISceneLeaseProvider leaseProvider)
        {
            return new PersistentSceneProvider(
                new SceneFlowOptions(mode, persistentSceneID),
                leaseProvider,
                host,
                new NullSceneFlowDiagnostics());
        }

        private static void AssertLightingNeutral(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Component[] components = roots[r].GetComponentsInChildren<Component>(true);
                for (int c = 0; c < components.Length; c++)
                {
                    Component component = components[c];
                    if (component == null)
                    {
                        continue;
                    }

                    Assert.That(component is Light, Is.False, "A persistent scene must stay lighting neutral.");
                    Assert.That(component is LightProbeGroup, Is.False, "A persistent scene must stay lighting neutral.");
                    Assert.That(component is ReflectionProbe, Is.False, "A persistent scene must stay lighting neutral.");
                    Assert.That(component is Renderer, Is.False, "A persistent scene must carry no lit renderer.");
                }
            }
        }

        private GameObject CreateObject(string name)
        {
            GameObject created = new GameObject(name);
            createdObjects.Add(created);
            return created;
        }

        private bool IsBaselineScene(Scene scene)
        {
            for (int index = 0; index < baselineScenes.Count; index++)
            {
                if (UnitySceneApiCompat.IsSameScene(baselineScenes[index], scene))
                {
                    return true;
                }
            }

            return false;
        }

        private sealed class RuntimeSceneLeaseProvider : ISceneLeaseProvider
        {
            private readonly string sceneName;

            public RuntimeSceneLeaseProvider(string sceneName)
            {
                this.sceneName = sceneName;
            }

            public int LoadCount { get; private set; }

            public int UnloadCount { get; private set; }

            public UniTask<ISceneLease> LoadAsync(
                SceneLoadRequest request,
                CancellationToken cancellationToken)
            {
                LoadCount++;
                Scene scene = SceneManager.CreateScene(sceneName);
                return UniTask.FromResult<ISceneLease>(new RuntimeSceneLease(request.SceneID, scene, this));
            }

            internal void RecordUnload()
            {
                UnloadCount++;
            }
        }

        private sealed class RuntimeSceneLease : ISceneLease
        {
            private readonly Scene scene;
            private readonly RuntimeSceneLeaseProvider owner;

            public RuntimeSceneLease(string sceneID, Scene scene, RuntimeSceneLeaseProvider owner)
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
                owner.RecordUnload();
                return SceneManager.UnloadSceneAsync(scene).ToUniTask(cancellationToken: cancellationToken);
            }
        }
    }
}
