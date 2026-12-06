using System;
using System.Collections.Generic;
using CycloneGames.AnimationRuntime.Integrations.AssetManagement;
using CycloneGames.AssetManagement.Runtime;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CycloneGames.AnimationRuntime.Integrations.AssetManagement.Tests
{
    public sealed class AnimationClipAssetScopeTests
    {
        private readonly List<Object> _created = new List<Object>(8);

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
        public void RepeatedRetainsShareOneBackendLease()
        {
            var package = new ControlledAssetPackage();
            AnimationClip clip = CreateClip("SharedLease");
            ControlledAnimationHandle handle = package.Add("Assets/Animations/Shared.anim", clip);
            var scope = new AnimationClipAssetScope(
                package,
                AnimationClipAssetScopeKind.Actor,
                "AnimationRuntime.Actor.7",
                "Animation.Actor.7",
                "Animation.Locomotion");
            var reference = new AssetRef<AnimationClip>(
                "Assets/Animations/Shared.anim",
                "editor-guid-is-not-a-runtime-key");
            var secondReference = new AssetRef<AnimationClip>(
                "Assets/Animations/Shared.anim",
                "different-editor-guid");

            try
            {
                Assert.AreEqual(
                    AnimationClipLeaseStatus.Acquired,
                    scope.TryRetain(in reference, out AnimationClipLease first));
                Assert.AreEqual(
                    AnimationClipLeaseStatus.Reused,
                    scope.TryRetain(in secondReference, out AnimationClipLease second));
                Assert.AreEqual(1, package.LoadCount);
                Assert.AreEqual(reference.Location, package.LastLocation);
                Assert.AreEqual("Animation.Actor.7", package.LastBucket);
                Assert.AreEqual("Animation.Locomotion", package.LastTag);
                Assert.AreEqual("AnimationRuntime.Actor.7", package.LastOwner);

                AnimationClipAssetScopeSnapshot snapshot = scope.GetSnapshot();
                Assert.AreEqual(AnimationClipAssetScopeKind.Actor, snapshot.Kind);
                Assert.AreEqual(2, snapshot.LocalLeaseCount);
                Assert.AreEqual(1, snapshot.DistinctClipCount);
                Assert.AreEqual(1, snapshot.ReadyClipCount);
                Assert.AreEqual(0, snapshot.PendingClipCount);
                Assert.AreEqual(0, snapshot.FailedClipCount);

                var resolver = new AssetManagementAnimationClipResolver(scope);
                Assert.IsTrue(resolver.TryResolve(
                    new AnimationClipReference(reference.Location),
                    out AnimationClip resolved));
                Assert.AreSame(clip, resolved);

                first.Dispose();
                Assert.AreEqual(0, handle.DisposeCount);
                Assert.IsTrue(scope.TryGetClip(in reference, out resolved));

                second.Dispose();
                Assert.AreEqual(1, handle.DisposeCount);
                Assert.IsFalse(scope.TryGetClip(in reference, out resolved));
                Assert.IsFalse(second.IsActive);
            }
            finally
            {
                scope.Dispose();
            }
        }

        [Test]
        public void ResolverRejectsEveryNonPlayableLeaseState()
        {
            var package = new ControlledAssetPackage();
            AnimationClip readyClip = CreateClip("ReadyLease");
            ControlledAnimationHandle pending = package.Add("pending", complete: false);
            ControlledAnimationHandle failed = package.Add("failed");
            failed.Fault("clip import failed");
            ControlledAnimationHandle canceled = package.Add("canceled");
            canceled.Cancel();
            ControlledAnimationHandle nullAsset = package.Add("null");
            nullAsset.Succeed(null);
            ControlledAnimationHandle disposed = package.Add("disposed", readyClip);
            package.Add("ready", readyClip);

            var scope = new AnimationClipAssetScope(
                package,
                AnimationClipAssetScopeKind.Profile,
                "AnimationRuntime.Profile.Hero",
                "Animation.Profile.Hero",
                "Animation.Locomotion");
            var leases = new List<AnimationClipLease>(6);
            var resolver = new AssetManagementAnimationClipResolver(scope);

            try
            {
                Retain(scope, "pending", leases);
                Retain(scope, "failed", leases);
                Retain(scope, "canceled", leases);
                Retain(scope, "null", leases);
                Retain(scope, "disposed", leases);
                Retain(scope, "ready", leases);
                disposed.Dispose();

                Assert.IsFalse(resolver.TryResolve(new AnimationClipReference("pending"), out _));
                Assert.IsFalse(resolver.TryResolve(new AnimationClipReference("failed"), out _));
                Assert.IsFalse(resolver.TryResolve(new AnimationClipReference("canceled"), out _));
                Assert.IsFalse(resolver.TryResolve(new AnimationClipReference("null"), out _));
                Assert.IsFalse(resolver.TryResolve(new AnimationClipReference("disposed"), out _));
                Assert.IsTrue(resolver.TryResolve(new AnimationClipReference("ready"), out AnimationClip ready));
                Assert.AreSame(readyClip, ready);

                AnimationClipAssetScopeSnapshot snapshot = scope.GetSnapshot();
                Assert.AreEqual(1, snapshot.PendingClipCount);
                Assert.AreEqual(4, snapshot.FailedClipCount);
                Assert.AreEqual(1, snapshot.ReadyClipCount);
                Assert.AreEqual(6, snapshot.DistinctClipCount);

                leases[5].Dispose();
                Assert.IsFalse(resolver.TryResolve(new AnimationClipReference("ready"), out _));
            }
            finally
            {
                for (int i = 0; i < leases.Count; i++)
                {
                    leases[i].Dispose();
                }

                scope.Dispose();
            }
        }

        [Test]
        public void ScopeDisposeReleasesAllBackendHandlesExactlyOnce()
        {
            var package = new ControlledAssetPackage();
            AnimationClip firstClip = CreateClip("ScopeFirst");
            AnimationClip secondClip = CreateClip("ScopeSecond");
            ControlledAnimationHandle firstHandle = package.Add("first", firstClip);
            ControlledAnimationHandle secondHandle = package.Add("second", secondClip);
            var scope = new AnimationClipAssetScope(
                package,
                AnimationClipAssetScopeKind.WorldSession,
                "AnimationRuntime.World.12",
                "Animation.World.12",
                "Animation.Session");
            var firstRef = new AssetRef<AnimationClip>("first");
            var secondRef = new AssetRef<AnimationClip>("second");
            Assert.AreEqual(
                AnimationClipLeaseStatus.Acquired,
                scope.TryRetain(in firstRef, out AnimationClipLease firstLease));
            Assert.AreEqual(
                AnimationClipLeaseStatus.Acquired,
                scope.TryRetain(in secondRef, out AnimationClipLease secondLease));

            scope.Dispose();
            scope.Dispose();
            firstLease.Dispose();
            secondLease.Dispose();

            Assert.AreEqual(1, firstHandle.DisposeCount);
            Assert.AreEqual(1, secondHandle.DisposeCount);
            Assert.IsFalse(firstLease.IsActive);
            Assert.IsFalse(secondLease.IsActive);
            Assert.AreEqual(
                AnimationClipLeaseStatus.ScopeUnavailable,
                scope.TryRetain(in firstRef, out _));

            AnimationClipAssetScopeSnapshot snapshot = scope.GetSnapshot();
            Assert.IsTrue(snapshot.IsDisposed);
            Assert.AreEqual(0, snapshot.LocalLeaseCount);
            Assert.AreEqual(0, snapshot.DistinctClipCount);
        }

        [Test]
        public void FailedLastReleaseKeepsTheLeaseRetryable()
        {
            var package = new ControlledAssetPackage();
            AnimationClip clip = CreateClip("RetryRelease");
            ControlledAnimationHandle handle = package.Add("retry", clip);
            handle.DisposeFailuresRemaining = 1;
            var scope = new AnimationClipAssetScope(
                package,
                AnimationClipAssetScopeKind.Actor,
                "AnimationRuntime.Actor.8",
                "Animation.Actor.8",
                "Animation.Ability");
            var reference = new AssetRef<AnimationClip>("retry");
            Assert.AreEqual(
                AnimationClipLeaseStatus.Acquired,
                scope.TryRetain(in reference, out AnimationClipLease lease));

            try
            {
                Assert.Throws<InvalidOperationException>(() => lease.Dispose());
                Assert.IsTrue(lease.IsActive);
                Assert.AreEqual(1, scope.GetSnapshot().LocalLeaseCount);
                Assert.AreEqual(1, scope.GetSnapshot().DistinctClipCount);
                Assert.AreEqual(1, scope.GetSnapshot().ReleaseFailureCount);

                lease.Dispose();
                Assert.IsFalse(lease.IsActive);
                Assert.AreEqual(2, handle.DisposeCount);
                Assert.AreEqual(0, scope.GetSnapshot().LocalLeaseCount);
                Assert.AreEqual(0, scope.GetSnapshot().DistinctClipCount);
            }
            finally
            {
                scope.Dispose();
            }
        }

        [Test]
        public void ScopeDisposeRetriesOnlyTheFailedBackendLease()
        {
            var package = new ControlledAssetPackage();
            AnimationClip firstClip = CreateClip("RetryScopeFirst");
            AnimationClip secondClip = CreateClip("RetryScopeSecond");
            ControlledAnimationHandle firstHandle = package.Add("first", firstClip);
            ControlledAnimationHandle secondHandle = package.Add("second", secondClip);
            firstHandle.DisposeFailuresRemaining = 1;
            var scope = new AnimationClipAssetScope(
                package,
                AnimationClipAssetScopeKind.WorldSession,
                "AnimationRuntime.World.13",
                "Animation.World.13",
                "Animation.Session");
            var firstRef = new AssetRef<AnimationClip>("first");
            var secondRef = new AssetRef<AnimationClip>("second");
            scope.TryRetain(in firstRef, out _);
            scope.TryRetain(in secondRef, out _);

            Assert.Throws<InvalidOperationException>(() => scope.Dispose());
            Assert.AreEqual(1, firstHandle.DisposeCount);
            Assert.AreEqual(1, secondHandle.DisposeCount);
            Assert.IsFalse(scope.GetSnapshot().IsDisposed);

            scope.Dispose();
            Assert.AreEqual(2, firstHandle.DisposeCount);
            Assert.AreEqual(1, secondHandle.DisposeCount);
            Assert.IsTrue(scope.GetSnapshot().IsDisposed);
        }

        [Test]
        public void EmbeddedReferencesBypassAssetManagementUntilScopeCloses()
        {
            var package = new ControlledAssetPackage();
            AnimationClip clip = CreateClip("EmbeddedLease");
            var scope = new AnimationClipAssetScope(
                package,
                AnimationClipAssetScopeKind.Actor,
                "AnimationRuntime.Actor.9",
                "Animation.Actor.9",
                "Animation.Locomotion");
            var resolver = new AssetManagementAnimationClipResolver(scope);

            Assert.IsTrue(resolver.TryResolve(new AnimationClipReference(clip), out AnimationClip resolved));
            Assert.AreSame(clip, resolved);
            Assert.AreEqual(0, package.LoadCount);

            scope.Dispose();
            Assert.IsFalse(resolver.TryResolve(new AnimationClipReference(clip), out _));
        }

        [Test]
        public void InvalidReferenceAndRejectedBackendFailClosed()
        {
            var package = new ControlledAssetPackage();
            var scope = new AnimationClipAssetScope(
                package,
                AnimationClipAssetScopeKind.Profile,
                "AnimationRuntime.Profile.Empty",
                "Animation.Profile.Empty",
                "Animation.Locomotion");
            var invalid = new AssetRef<AnimationClip>(null);

            Assert.AreEqual(
                AnimationClipLeaseStatus.InvalidReference,
                scope.TryRetain(in invalid, out AnimationClipLease invalidLease));
            Assert.IsNull(invalidLease);

            package.ReturnNullHandle = true;
            var missing = new AssetRef<AnimationClip>("missing");
            Assert.AreEqual(
                AnimationClipLeaseStatus.BackendRejected,
                scope.TryRetain(in missing, out AnimationClipLease missingLease));
            Assert.IsNull(missingLease);
            Assert.AreEqual(2, scope.GetSnapshot().RejectedRequestCount);
            scope.Dispose();
        }

        [Test]
        public void ScopeRequiresExplicitOwnershipContext()
        {
            var package = new ControlledAssetPackage();

            Assert.Throws<ArgumentException>(() => new AnimationClipAssetScope(
                package,
                AnimationClipAssetScopeKind.Actor,
                owner: string.Empty,
                bucket: "Animation.Actor",
                tag: "Animation.Locomotion"));
            Assert.Throws<ArgumentException>(() => new AnimationClipAssetScope(
                package,
                AnimationClipAssetScopeKind.Actor,
                owner: "AnimationRuntime.Actor",
                bucket: string.Empty,
                tag: "Animation.Locomotion"));
            Assert.Throws<ArgumentException>(() => new AnimationClipAssetScope(
                package,
                AnimationClipAssetScopeKind.Actor,
                owner: "AnimationRuntime.Actor",
                bucket: "Animation.Actor",
                tag: string.Empty));
        }

        private static void Retain(
            AnimationClipAssetScope scope,
            string location,
            List<AnimationClipLease> leases)
        {
            var reference = new AssetRef<AnimationClip>(location);
            Assert.AreEqual(
                AnimationClipLeaseStatus.Acquired,
                scope.TryRetain(in reference, out AnimationClipLease lease));
            leases.Add(lease);
        }

        private AnimationClip CreateClip(string name)
        {
            var clip = new AnimationClip { name = name };
            var curve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(1f, 1f));
            clip.SetCurve(string.Empty, typeof(Transform), "localPosition.x", curve);
            _created.Add(clip);
            return clip;
        }
    }
}
