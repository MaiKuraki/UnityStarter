using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.AnimationRuntime;
using CycloneGames.AssetManagement.Runtime;
using CycloneGames.Choreography.AssetManagement;
using CycloneGames.Choreography.AnimationRuntime;
using CycloneGames.Choreography.Core;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CycloneGames.Choreography.Integration.Tests
{
    public sealed class ChoreographyAnimationRuntimeLeasePlayModeTests
    {
        private sealed class Handle : IAssetHandle<AnimationClip>
        {
            public AnimationClip AssetValue;
            public int DisposeCount;

            public AnimationClip Asset => AssetValue;
            public Object AssetObject => AssetValue;
            public bool IsDone => true;
            public float Progress => 1f;
            public string Error => null;
            public UniTask Task => UniTask.CompletedTask;
            public void WaitForAsyncComplete() { }

            public void Dispose()
            {
                if (DisposeCount == 0)
                {
                    DisposeCount = 1;
                    AssetValue = null;
                }
                else
                {
                    DisposeCount++;
                }
            }
        }

        private sealed class Package : IAssetPackage
        {
            public readonly Handle Handle = new Handle();
            public int LoadCount;
            public string LastBucket;
            public string LastOwner;

            public string Name => "ChoreographyAnimationLeaseTests";

            public UniTask<bool> InitializeAsync(
                AssetPackageInitOptions options,
                CancellationToken cancellationToken = default)
            {
                return UniTask.FromResult(true);
            }

            public UniTask DestroyAsync()
            {
                return UniTask.CompletedTask;
            }

            public IAssetHandle<TAsset> LoadAssetAsync<TAsset>(
                string location,
                string bucket = null,
                string tag = null,
                string owner = null,
                CancellationToken cancellationToken = default)
                where TAsset : Object
            {
                LoadCount++;
                LastBucket = bucket;
                LastOwner = owner;
                return (IAssetHandle<TAsset>)(object)Handle;
            }

            public IInstantiateHandle InstantiateAsync(
                IAssetHandle<GameObject> handle,
                Transform parent = null,
                bool worldPositionStays = false,
                bool setActive = true)
            {
                return null;
            }

            public bool IsAssetCached<TAsset>(string location) where TAsset : Object => false;
            public void SetCacheIdleMemoryBudget(long maxIdleBytes) { }
            public int TrimIdleCache(AssetCacheRetentionPolicy policy) => 0;
            public void ClearBucket(string bucket) { }
            public void ClearBucketsByPrefix(string bucketPrefix) { }
        }

        private sealed class Asset : IChoreographyAsset
        {
            public Asset(string id, params ChoreographySection[] sections)
            {
                Id = id;
                Sections = sections;
                double duration = 0d;
                for (int i = 0; i < sections.Length; i++)
                {
                    duration += sections[i].Duration;
                }

                TotalDuration = duration;
            }

            public string Id { get; }
            public double TotalDuration { get; }
            public IReadOnlyList<ChoreographySection> Sections { get; }

            public int CollectResourceReferences(List<ChoreographyResourceReference> results)
            {
                return 0;
            }
        }

        private sealed class ProviderSet : IChoreographyProviderSet
        {
            public ProviderSet(IAnimationProvider animation, IResourceProvider resources)
            {
                Animation = animation;
                Resources = resources;
            }

            public IAnimationProvider Animation { get; }
            public IAudioProvider Audio => null;
            public IVfxProvider Vfx => null;
            public IResourceProvider Resources { get; }
        }

        private readonly List<Object> _created = new List<Object>(4);

        [TearDown]
        public void TearDown()
        {
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null)
                {
                    Object.DestroyImmediate(_created[i]);
                }
            }

            _created.Clear();
        }

        [Test]
        public void PreloadPlaybackAndReleaseUseOneLeaseGraph()
        {
            var gameObject = new GameObject("ChoreographyLeaseActor");
            _created.Add(gameObject);
            Animator animator = gameObject.AddComponent<Animator>();
            animator.fireEvents = false;
            var clip = new AnimationClip { name = "ChoreographyLeaseClip" };
            clip.SetCurve(
                string.Empty,
                typeof(Transform),
                "localPosition.x",
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f)));
            _created.Add(clip);

            var package = new Package { Handle = { AssetValue = clip } };
            var resourceProvider = new AssetManagementResourceProvider(
                package,
                "Choreography.AnimationRuntime.Tests");
            var animation = new AnimationRuntimeChoreographyProvider(
                animator,
                resourceProvider,
                new[] { new AnimationLayerDescriptor(null, false, 1f, 2) },
                new[] { 0 });
            var scheduler = new ChoreographyScheduler(new ProviderSet(animation, resourceProvider));
            var reference = new ChoreographyResourceReference(
                "Assets/ChoreographyLease.anim",
                ChoreographyResourceKind.Animation,
                tag: "Animation.Lease.Actor");
            IChoreographyResourceHandle lease = null;

            try
            {
                lease = resourceProvider.Load(in reference);
                Assert.IsTrue(lease.IsDone);
                Assert.IsTrue(lease.Succeeded);
                Assert.AreEqual(1, package.LoadCount);
                Assert.AreEqual(reference.Tag, package.LastBucket);
                Assert.AreEqual("Choreography.AnimationRuntime.Tests", package.LastOwner);

                var clipData = new ChoreographyClip("clip", reference, 0d, 1f);
                var track = new ChoreographyTrack(
                    "track",
                    ChoreographyTrackKind.Animation,
                    new[] { clipData });
                var section = new ChoreographySection("section", 1d, new[] { track });
                var asset = new Asset("asset", section);
                int instanceId = scheduler.Play(
                    asset,
                    new ChoreographyPlayRequest(0, 0, ChoreographyPlaybackMode.Priority));
                Assert.AreNotEqual(ChoreographyScheduler.InvalidInstanceId, instanceId);

                scheduler.Tick(0.1d);
                Assert.AreEqual(1, package.LoadCount, "playback must not issue another backend request");
                Assert.AreEqual(1, animation.GetStats().ActivePlaybacks);
                Assert.AreEqual(0, package.Handle.DisposeCount);

                scheduler.Stop(instanceId);
                scheduler.Tick(0.1d);
                Assert.AreEqual(0, animation.GetStats().ActivePlaybacks);
                Assert.Greater(animation.GetStats().ClearedPlayableCount, 0);
                Assert.AreEqual(0, package.Handle.DisposeCount);

                lease.Release();
                Assert.AreEqual(1, package.Handle.DisposeCount);
                lease.Release();
                Assert.AreEqual(1, package.Handle.DisposeCount);
            }
            finally
            {
                animation.StopAll();
                scheduler.StopAll();
                lease?.Release();
                animation.Dispose();
                resourceProvider.ReleaseAll();
            }
        }
    }
}
