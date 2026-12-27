using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using CycloneGames.AssetManagement.Runtime;
using CycloneGames.UIFramework.Runtime;
using CycloneGames.UIFramework.Runtime.Integrations;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.UIFramework.Tests.Editor
{
    public sealed class AssetManagementUIWindowAssetProviderTests
    {
        [Test]
        public async Task AssetLease_AssetAccessAfterDispose_ThrowsObjectDisposed()
        {
            var prefab = new GameObject("FakePrefabAsset");
            try
            {
                var handle = new FakeAssetHandle<GameObject>(prefab);
                handle.Complete();
                var provider = new AssetManagementUIWindowAssetProvider(
                    new FakePackage(handle),
                    new FakePathBuilder());

                IUIAssetLease<GameObject> lease = await provider.AcquirePrefabAsync(
                    new UIAssetReference("UI/FakePrefab"),
                    new UIAssetLoadContext(),
                    CancellationToken.None);

                Assert.That(lease.Asset, Is.SameAs(prefab));

                lease.Dispose();

                Assert.Throws<ObjectDisposedException>(() => _ = lease.Asset);
                Assert.That(handle.DisposeCount, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(prefab);
            }
        }

        [Test]
        public void AcquirePrefabAsync_CancellingPendingLoad_ThrowsAndDisposesHandleExactlyOnce()
        {
            var handle = new FakeAssetHandle<GameObject>(null);
            var provider = new AssetManagementUIWindowAssetProvider(
                new FakePackage(handle),
                new FakePathBuilder());
            using var cts = new CancellationTokenSource();

            UniTask<IUIAssetLease<GameObject>> pending = provider.AcquirePrefabAsync(
                new UIAssetReference("UI/FakePrefab"),
                new UIAssetLoadContext(),
                cts.Token);
            cts.Cancel();

            Assert.CatchAsync<OperationCanceledException>(async () => await pending);
            Assert.That(handle.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void AcquireConfigurationAsync_CancellingPendingLoad_ThrowsAndDisposesHandleExactlyOnce()
        {
            var handle = new FakeAssetHandle<UIWindowConfiguration>(null);
            var provider = new AssetManagementUIWindowAssetProvider(
                new FakePackage(null, handle),
                new FakePathBuilder());
            using var cts = new CancellationTokenSource();

            UniTask<IUIAssetLease<UIWindowConfiguration>> pending = provider.AcquireConfigurationAsync(
                "FakeWindow",
                new UIAssetLoadContext(),
                cts.Token);
            cts.Cancel();

            Assert.CatchAsync<OperationCanceledException>(async () => await pending);
            Assert.That(handle.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public async Task PreloadAndOpen_WithRefCountedCache_KeepIndependentHandlesUntilEachOwnerReleases()
        {
            var rootGo = new GameObject("AssetMgmtPreloadRoot", typeof(RectTransform), typeof(Canvas));
            rootGo.SetActive(false);
            var layerGo = new GameObject("AssetMgmtPreloadLayer", typeof(RectTransform), typeof(Canvas));
            layerGo.transform.SetParent(rootGo.transform, false);
            layerGo.SetActive(false);

            UILayerConfiguration layerConfig = ScriptableObject.CreateInstance<UILayerConfiguration>();
            var layerConfigSo = new UnityEditor.SerializedObject(layerConfig);
            layerConfigSo.FindProperty("layerID").stringValue = "PreloadLayer";
            layerConfigSo.ApplyModifiedPropertiesWithoutUndo();

            UILayer layer = layerGo.AddComponent<UILayer>();
            var layerSo = new UnityEditor.SerializedObject(layer);
            layerSo.FindProperty("configuration").objectReferenceValue = layerConfig;
            layerSo.ApplyModifiedPropertiesWithoutUndo();

            UIRoot root = rootGo.AddComponent<UIRoot>();
            var rootSo = new UnityEditor.SerializedObject(root);
            rootSo.FindProperty("rootCanvas").objectReferenceValue = rootGo.GetComponent<Canvas>();
            var layerList = rootSo.FindProperty("layerList");
            layerList.arraySize = 1;
            layerList.GetArrayElementAtIndex(0).objectReferenceValue = layer;
            rootSo.ApplyModifiedPropertiesWithoutUndo();

            var prefabGo = new GameObject("WarmWindowPrefab", typeof(RectTransform), typeof(CanvasGroup));
            prefabGo.AddComponent<UIWindow>();
            UIWindowConfiguration config = ScriptableObject.CreateInstance<UIWindowConfiguration>();
            var configSo = new UnityEditor.SerializedObject(config);
            configSo.FindProperty("windowId").stringValue = "WarmWindow";
            configSo.FindProperty("source").enumValueIndex =
                (int)UIWindowConfiguration.PrefabSource.PathLocation;
            configSo.FindProperty("prefabLocation").stringValue = "UI/WarmWindow_Prefab";
            configSo.FindProperty("layer").objectReferenceValue = layerConfig;
            configSo.ApplyModifiedPropertiesWithoutUndo();

            layerGo.SetActive(true);
            rootGo.SetActive(true);

            var package = new RefCountedFakePackage(prefabGo, config);
            UIService service = null;
            try
            {
                var provider = new AssetManagementUIWindowAssetProvider(package, new FakePathBuilder());
                service = new UIService(root, provider, new UIServiceOptions { MaxPreloadedWindows = 4 });

                await service.PreloadWindowAsync("WarmWindow");

                Assert.IsTrue(service.IsPreloaded("WarmWindow"));
                Assert.AreEqual(1, package.ConfigEntry.LiveHandleCount);
                Assert.AreEqual(1, package.PrefabEntry.LiveHandleCount);
                Assert.AreEqual(1, package.ConfigEntry.LoadCallCount);
                Assert.AreEqual(1, package.PrefabEntry.LoadCallCount);

                UIWindow opened = await service.OpenAsync("WarmWindow");
                Assert.IsNotNull(opened);
                Assert.AreEqual(2, package.ConfigEntry.LiveHandleCount);
                Assert.AreEqual(2, package.PrefabEntry.LiveHandleCount);

                bool closed = await service.CloseAsync("WarmWindow");
                Assert.IsTrue(closed);
                Assert.AreEqual(0, service.ActiveWindowCount);
                Assert.IsTrue(service.IsPreloaded("WarmWindow"),
                    "Closing a window disposes only its own session handles; preload handles keep cache references alive.");
                Assert.AreEqual(1, package.ConfigEntry.LiveHandleCount);
                Assert.AreEqual(1, package.PrefabEntry.LiveHandleCount);
                Assert.AreEqual(0, package.ConfigEntry.UnderlyingUnloadCount);
                Assert.AreEqual(0, package.PrefabEntry.UnderlyingUnloadCount);

                service.ReleasePreload("WarmWindow");
                Assert.IsFalse(service.IsPreloaded("WarmWindow"));
                Assert.AreEqual(0, package.ConfigEntry.LiveHandleCount);
                Assert.AreEqual(0, package.PrefabEntry.LiveHandleCount);
                Assert.AreEqual(1, package.ConfigEntry.UnderlyingUnloadCount);
                Assert.AreEqual(1, package.PrefabEntry.UnderlyingUnloadCount);
            }
            finally
            {
                service?.Dispose();
                UnityEngine.Object.DestroyImmediate(rootGo);
                UnityEngine.Object.DestroyImmediate(prefabGo);
                UnityEngine.Object.DestroyImmediate(config);
                UnityEngine.Object.DestroyImmediate(layerConfig);
            }
        }

        private sealed class FakePathBuilder : IAssetPathBuilder
        {
            public string GetAssetPath(string key)
            {
                return "Fake/" + key;
            }
        }

        private sealed class CacheEntry<TAsset>
            where TAsset : UnityEngine.Object
        {
            public TAsset Asset;
            public int LoadCallCount;
            public int LiveHandleCount;
            public int UnderlyingUnloadCount;
        }

        private sealed class RefCountedHandle<TAsset> : IAssetHandle<TAsset>
            where TAsset : UnityEngine.Object
        {
            private readonly CacheEntry<TAsset> _entry;

            public RefCountedHandle(CacheEntry<TAsset> entry)
            {
                _entry = entry;
                _entry.LiveHandleCount++;
            }

            public TAsset Asset => _entry.Asset;
            public UnityEngine.Object AssetObject => _entry.Asset;
            public int DisposeCount { get; private set; }
            public bool IsDone => true;
            public float Progress => 1f;
            public string Error => null;
            public UniTask Task => UniTask.CompletedTask;

            public void Complete()
            {
            }

            public void WaitForAsyncComplete()
            {
            }

            public void Dispose()
            {
                // Intentionally non-idempotent so a double release drives LiveHandleCount negative.
                DisposeCount++;
                _entry.LiveHandleCount--;
                if (_entry.LiveHandleCount == 0)
                {
                    _entry.UnderlyingUnloadCount++;
                }
            }
        }

        private sealed class RefCountedFakePackage : IAssetPackage
        {
            public readonly CacheEntry<GameObject> PrefabEntry = new CacheEntry<GameObject>();
            public readonly CacheEntry<UIWindowConfiguration> ConfigEntry = new CacheEntry<UIWindowConfiguration>();

            public RefCountedFakePackage(GameObject prefab, UIWindowConfiguration config)
            {
                PrefabEntry.Asset = prefab;
                ConfigEntry.Asset = config;
            }

            public string Name => "RefCountedFake";

            public IAssetHandle<TAsset> LoadAssetAsync<TAsset>(
                string location,
                string bucket = null,
                string tag = null,
                string owner = null,
                CancellationToken cancellationToken = default)
                where TAsset : UnityEngine.Object
            {
                if (typeof(TAsset) == typeof(GameObject) && location == "UI/WarmWindow_Prefab")
                {
                    PrefabEntry.LoadCallCount++;
                    return (IAssetHandle<TAsset>)(object)new RefCountedHandle<GameObject>(PrefabEntry);
                }

                if (typeof(TAsset) == typeof(UIWindowConfiguration) && location == "Fake/WarmWindow")
                {
                    ConfigEntry.LoadCallCount++;
                    return (IAssetHandle<TAsset>)(object)new RefCountedHandle<UIWindowConfiguration>(ConfigEntry);
                }

                throw new InvalidOperationException("Unexpected asset location requested: " + location);
            }

            public UniTask<bool> InitializeAsync(
                AssetPackageInitOptions options,
                CancellationToken cancellationToken = default)
            {
                throw new NotImplementedException();
            }

            public UniTask DestroyAsync()
            {
                throw new NotImplementedException();
            }

            public IInstantiateHandle InstantiateAsync(
                IAssetHandle<GameObject> handle,
                Transform parent = null,
                bool worldPositionStays = false,
                bool setActive = true)
            {
                throw new NotImplementedException();
            }

            public bool IsAssetCached<TAsset>(string location)
                where TAsset : UnityEngine.Object
            {
                throw new NotImplementedException();
            }

            public void SetCacheIdleMemoryBudget(long maxIdleBytes)
            {
                throw new NotImplementedException();
            }

            public int TrimIdleCache(AssetCacheRetentionPolicy policy)
            {
                throw new NotImplementedException();
            }

            public void ClearBucket(string bucket)
            {
                throw new NotImplementedException();
            }

            public void ClearBucketsByPrefix(string bucketPrefix)
            {
                throw new NotImplementedException();
            }
        }

        private sealed class FakeAssetHandle<TAsset> : IAssetHandle<TAsset>
            where TAsset : UnityEngine.Object
        {
            private readonly UniTaskCompletionSource _completion = new UniTaskCompletionSource();

            public FakeAssetHandle(TAsset asset)
            {
                Asset = asset;
            }

            public TAsset Asset { get; }
            public UnityEngine.Object AssetObject => Asset;
            public int DisposeCount { get; private set; }
            public bool IsDone { get; private set; }
            public float Progress => IsDone ? 1f : 0f;
            public string Error => null;
            public UniTask Task => _completion.Task;

            public void Complete()
            {
                IsDone = true;
                _completion.TrySetResult();
            }

            public void WaitForAsyncComplete()
            {
                _completion.Task.GetAwaiter().GetResult();
            }

            public void Dispose()
            {
                DisposeCount++;
            }
        }

        private sealed class FakePackage : IAssetPackage
        {
            private readonly IAssetHandle<GameObject> _prefabHandle;
            private readonly IAssetHandle<UIWindowConfiguration> _configurationHandle;

            public FakePackage(
                IAssetHandle<GameObject> prefabHandle,
                IAssetHandle<UIWindowConfiguration> configurationHandle = null)
            {
                _prefabHandle = prefabHandle;
                _configurationHandle = configurationHandle;
            }

            public string Name => "Fake";

            public IAssetHandle<TAsset> LoadAssetAsync<TAsset>(
                string location,
                string bucket = null,
                string tag = null,
                string owner = null,
                CancellationToken cancellationToken = default)
                where TAsset : UnityEngine.Object
            {
                if (typeof(TAsset) == typeof(GameObject))
                {
                    return (IAssetHandle<TAsset>)_prefabHandle;
                }

                if (typeof(TAsset) == typeof(UIWindowConfiguration))
                {
                    return (IAssetHandle<TAsset>)_configurationHandle;
                }

                throw new NotSupportedException();
            }

            public UniTask<bool> InitializeAsync(
                AssetPackageInitOptions options,
                CancellationToken cancellationToken = default)
            {
                throw new NotImplementedException();
            }

            public UniTask DestroyAsync()
            {
                throw new NotImplementedException();
            }

            public IInstantiateHandle InstantiateAsync(
                IAssetHandle<GameObject> handle,
                Transform parent = null,
                bool worldPositionStays = false,
                bool setActive = true)
            {
                throw new NotImplementedException();
            }

            public bool IsAssetCached<TAsset>(string location)
                where TAsset : UnityEngine.Object
            {
                throw new NotImplementedException();
            }

            public void SetCacheIdleMemoryBudget(long maxIdleBytes)
            {
                throw new NotImplementedException();
            }

            public int TrimIdleCache(AssetCacheRetentionPolicy policy)
            {
                throw new NotImplementedException();
            }

            public void ClearBucket(string bucket)
            {
                throw new NotImplementedException();
            }

            public void ClearBucketsByPrefix(string bucketPrefix)
            {
                throw new NotImplementedException();
            }
        }
    }
}
