using System.Collections.Generic;
using CycloneGames.AnimationRuntime.Core;
using CycloneGames.AnimationRuntime.Integrations.AssetManagement;
using CycloneGames.AssetManagement.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace CycloneGames.AnimationRuntime.Integrations.AssetManagement.Tests
{
    public sealed class AnimationRuntimeAssetManagementPlayModeTests
    {
        private readonly List<Object> _created = new List<Object>(12);

        [TearDown]
        public void DestroyCreatedObjects()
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
        public void ClearsStoppedNativeCacheBeforeReleasingClipLease()
        {
            Animator animator = CreateActor("LeaseCacheActor");
            AnimationClip clip = CreateClip("LeaseCacheClip", 1f);
            var package = new ControlledAssetPackage();
            ControlledAnimationHandle handle = package.Add("Assets/Animations/Cache.anim", clip);
            using var scope = CreateScope(package, "AnimationRuntime.Actor.21");
            var reference = new AssetRef<AnimationClip>("Assets/Animations/Cache.anim");
            Assert.AreEqual(
                AnimationClipLeaseStatus.Acquired,
                scope.TryRetain(in reference, out AnimationClipLease lease));

            var graph = new AnimationRuntimeGraph(
                animator,
                new[] { AnimationLayerDescriptor.Default });
            try
            {
                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 1f));
                graph.Commit(Tick(0L));
                int cachedPlayableCount = graph.PlayableCount;

                graph.StopAll();
                Assert.AreEqual(cachedPlayableCount, graph.PlayableCount);
                Assert.AreEqual(0, handle.DisposeCount);

                int cleared = graph.ClearCachedPlayables();
                Assert.Greater(cleared, 0);
                Assert.AreEqual(cachedPlayableCount - cleared, graph.PlayableCount);

                lease.Dispose();
                Assert.AreEqual(1, handle.DisposeCount);
            }
            finally
            {
                graph.Dispose();
                lease.Dispose();
            }
        }

        [Test]
        public void CacheClearPreservesActiveLeaseAndPlayback()
        {
            Animator animator = CreateActor("ActiveLeaseCacheActor");
            AnimationClip cachedClip = CreateClip("CachedLeaseClip", 1f);
            AnimationClip activeClip = CreateClip("ActiveLeaseClip", 2f);
            var package = new ControlledAssetPackage();
            ControlledAnimationHandle cachedHandle =
                package.Add("cached", cachedClip);
            ControlledAnimationHandle activeHandle =
                package.Add("active", activeClip);
            using var scope = CreateScope(package, "AnimationRuntime.Actor.22");
            var cachedReference = new AssetRef<AnimationClip>("cached");
            var activeReference = new AssetRef<AnimationClip>("active");
            scope.TryRetain(in cachedReference, out AnimationClipLease cachedLease);
            scope.TryRetain(in activeReference, out AnimationClipLease activeLease);
            var snapshots = new AnimationPlaybackSnapshot[1];

            var graph = new AnimationRuntimeGraph(
                animator,
                new[] { AnimationLayerDescriptor.Default });
            try
            {
                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, cachedClip, 0d, 1f));
                graph.Commit(Tick(0L));
                AnimationPlaybackResult active = graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, activeClip, 0d, 1f));
                graph.Commit(Tick(1L));
                Assert.IsTrue(active.Succeeded);

                int cleared = graph.ClearCachedPlayables();
                Assert.Greater(cleared, 0);
                Assert.IsTrue(graph.IsPlaybackAlive(active.Handle));
                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, snapshots));
                Assert.AreEqual(activeClip.length, snapshots[0].Length, 1e-3f);

                cachedLease.Dispose();
                Assert.AreEqual(1, cachedHandle.DisposeCount);
                Assert.AreEqual(0, activeHandle.DisposeCount);
                Assert.IsTrue(graph.IsPlaybackAlive(active.Handle));

                graph.StopAll();
                Assert.Greater(graph.ClearCachedPlayables(), 0);
                activeLease.Dispose();
                Assert.AreEqual(1, activeHandle.DisposeCount);
            }
            finally
            {
                graph.Dispose();
                cachedLease.Dispose();
                activeLease.Dispose();
            }
        }

        [Test]
        public void CallerOwnedTreeClearsOnlyItsRuntimePlayables()
        {
            Animator animator = CreateActor("BorrowedLeaseCacheActor");
            AnimationClip clip = CreateClip("BorrowedLeaseClip", 1f);
            var package = new ControlledAssetPackage();
            ControlledAnimationHandle handle = package.Add("borrowed", clip);
            using var scope = CreateScope(package, "AnimationRuntime.Actor.23");
            var reference = new AssetRef<AnimationClip>("borrowed");
            scope.TryRetain(in reference, out AnimationClipLease lease);
            PlayableGraph host = PlayableGraph.Create("AnimationRuntimeLeaseTest");
            host.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var tree = new AnimationRuntimeTree(
                host,
                new[] { AnimationLayerDescriptor.Default });

            try
            {
                tree.BeginPlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 1f));
                tree.Commit(Tick(0L));
                int beforeStop = tree.PlayableCount;
                tree.StopAll();
                Assert.AreEqual(beforeStop, tree.PlayableCount);

                int cleared = tree.ClearCachedPlayables();
                Assert.Greater(cleared, 0);
                Assert.AreEqual(beforeStop - cleared, tree.PlayableCount);
                Assert.IsTrue(host.IsValid());

                lease.Dispose();
                Assert.AreEqual(1, handle.DisposeCount);
            }
            finally
            {
                tree.Dispose();
                if (host.IsValid())
                {
                    host.Destroy();
                }

                lease.Dispose();
            }
        }

        private static AnimationClipAssetScope CreateScope(
            ControlledAssetPackage package,
            string owner)
        {
            return new AnimationClipAssetScope(
                package,
                AnimationClipAssetScopeKind.Actor,
                owner,
                "Animation.Actor.PlayMode",
                "Animation.Test");
        }

        private static AnimationTick Tick(long step)
        {
            return new AnimationTick(step * 0.016d, step, AnimationTimeSource.Update);
        }

        private Animator CreateActor(string name)
        {
            var gameObject = new GameObject(name);
            _created.Add(gameObject);
            Animator animator = gameObject.AddComponent<Animator>();
            animator.fireEvents = false;
            return animator;
        }

        private AnimationClip CreateClip(string name, float length)
        {
            var clip = new AnimationClip { name = name };
            var curve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(length, 1f));
            clip.SetCurve(string.Empty, typeof(Transform), "localPosition.x", curve);
            _created.Add(clip);
            return clip;
        }
    }
}
