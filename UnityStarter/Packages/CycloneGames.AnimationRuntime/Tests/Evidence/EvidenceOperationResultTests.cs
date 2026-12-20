using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Playables;

namespace CycloneGames.AnimationRuntime.Tests.Evidence
{
    public sealed class EvidenceOperationResultTests : EvidenceTestBase
    {
        [Test]
        public void BeginPlayback_ReturnsSpecificFailureReasons()
        {
            CreateActor("OperationResultActor", out Animator animator);
            AnimationClip clip = CreateClip("OperationResultClip", 1f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });

            try
            {
                AnimationPlaybackResult missingClip = graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, null, 0d, 1f));
                AnimationPlaybackResult badLayer = graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 9, clip, 0d, 1f));
                AnimationPlaybackResult success = graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, clip, 0d, 1f));

                Assert.AreEqual(AnimationOperationStatus.InvalidClip, missingClip.Status);
                Assert.IsFalse(missingClip.Handle.IsValid);
                Assert.AreEqual(AnimationOperationStatus.LayerOutOfRange, badLayer.Status);
                Assert.IsFalse(badLayer.Handle.IsValid);
                Assert.AreEqual(AnimationOperationStatus.Success, success.Status);
                Assert.IsTrue(success.Handle.IsValid);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void PlaybackOperations_DistinguishStaleAndInvalidLayer()
        {
            CreateActor("StaleResultActor", out Animator animator);
            AnimationClip clip = CreateClip("StaleResultClip", 1f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            var stale = new AnimationPlaybackKey(99, 0, 0);

            try
            {
                Assert.AreEqual(
                    AnimationOperationStatus.StaleHandle,
                    graph.UpdatePlayback(new AnimationClipRequest(99, 0, 0, clip, 0d, 1f)));
                Assert.AreEqual(AnimationOperationStatus.StaleHandle, graph.SeekPlayback(stale, 0.5d));
                Assert.AreEqual(
                    AnimationOperationStatus.StaleHandle,
                    graph.FadePlayback(stale, new AnimationFade(0.1f, 0f, 0d)));
                Assert.AreEqual(AnimationOperationStatus.StaleHandle, graph.EndPlayback(stale));

                var invalidLayer = new AnimationPlaybackKey(1, 0, 9);
                Assert.AreEqual(
                    AnimationOperationStatus.LayerOutOfRange,
                    graph.FadePlayback(invalidLayer, new AnimationFade(0.1f, 0f, 0d)));
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void BeginPlayback_DistinguishesCapacityAndExternalSource()
        {
            CreateActor("CapacityResultActor", out Animator animator);
            AnimationClip clip = CreateClip("CapacityResultClip", 1f);
            var graph = new AnimationRuntimeGraph(
                animator,
                new[] { new AnimationLayerDescriptor(null, false, 1f, 1) });

            try
            {
                Assert.AreEqual(
                    AnimationOperationStatus.Success,
                    graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 1f)).Status);
                Assert.AreEqual(
                    AnimationOperationStatus.CapacityExceeded,
                    graph.BeginPlayback(new AnimationClipRequest(2, 0, 0, clip, 0d, 1f)).Status);

                graph.StopAll();
                LinearBlendNode source = LinearBlendNode.Create(
                    graph.PlayableGraph,
                    new[] { clip, clip },
                    new[] { 0f, 1f });
                try
                {
                    Assert.AreEqual(
                        AnimationOperationStatus.Success,
                        graph.SetLayerSource(0, source.Playable));
                    Assert.AreEqual(
                        AnimationOperationStatus.ExternallySourced,
                        graph.BeginPlayback(new AnimationClipRequest(3, 0, 0, clip, 0d, 1f)).Status);
                }
                finally
                {
                    source.Dispose();
                }
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void UpdatePlayback_DifferentClipIsRejectedWithoutChangingState()
        {
            CreateActor("ClipMismatchActor", out Animator animator);
            AnimationClip shortClip = CreateClip("ClipMismatchShort", 1f);
            AnimationClip longClip = CreateClip("ClipMismatchLong", 3f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            var snapshots = new AnimationPlaybackSnapshot[1];

            try
            {
                Assert.IsTrue(graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, shortClip, 0.5d, 1f)).Succeeded);
                graph.Commit(new AnimationTick(0d, 0d, 0L, AnimationTimeSource.Update));

                AnimationOperationStatus status = graph.UpdatePlayback(
                    new AnimationClipRequest(1, 0, 0, longClip, 2d, 0.25f));
                graph.Commit(new AnimationTick(1d, 1d, 1L, AnimationTimeSource.Update));

                Assert.AreEqual(AnimationOperationStatus.InvalidClip, status);
                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, snapshots));
                Assert.AreEqual(1f, snapshots[0].Length, 1e-3f);
                Assert.AreEqual(0.5d, snapshots[0].Time, 1e-6d);
                Assert.AreEqual(1f, snapshots[0].Weight, 1e-6f);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void SetLayerSource_ReturnsPlayableAndGraphErrors()
        {
            CreateActor("SourceResultActor", out Animator animator);
            AnimationClip clip = CreateClip("SourceResultClip", 1f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            var foreign = PlayableGraph.Create("ForeignAnimationSourceGraph");

            try
            {
                LinearBlendNode foreignNode = LinearBlendNode.Create(
                    foreign,
                    new[] { clip, clip },
                    new[] { 0f, 1f });
                try
                {
                    Assert.AreEqual(
                        AnimationOperationStatus.InvalidPlayable,
                        graph.SetLayerSource(0, default));
                    Assert.AreEqual(
                        AnimationOperationStatus.GraphMismatch,
                        graph.SetLayerSource(0, foreignNode.Playable));
                }
                finally
                {
                    foreignNode.Dispose();
                }
            }
            finally
            {
                if (foreign.IsValid())
                {
                    foreign.Destroy();
                }

                graph.Dispose();
            }
        }

        [Test]
        public void DisposedGraph_ReturnsNotInitialized()
        {
            var go = new GameObject("DisposedResultActor");
            var animator = go.AddComponent<Animator>();
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            graph.Dispose();

            try
            {
                Assert.AreEqual(
                    AnimationOperationStatus.NotInitialized,
                    graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, null, 0d, 1f)).Status);
                Assert.AreEqual(
                    AnimationOperationStatus.NotInitialized,
                    graph.UpdatePlayback(new AnimationClipRequest(1, 0, 0, null, 0d, 1f)));
                Assert.AreEqual(
                    AnimationOperationStatus.NotInitialized,
                    graph.SetLayerSource(0, default));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void InvalidBeginResult_DoesNotAllocateWhenDiagnosticsAreDisabled()
        {
            CreateActor("ResultAllocationActor", out Animator animator);
            var graph = new AnimationRuntimeGraph(
                animator,
                new[] { AnimationLayerDescriptor.Default },
                NullAnimationDiagnostics.Instance);

            try
            {
                long allocation = MeasureAllocationDeltaExact(
                    100,
                    10000,
                    () => graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, null, 0d, 1f)),
                    out bool exact);

                NoteEvidence(
                    "operation-result-allocation",
                    "10000 invalid BeginPlayback results allocation=" + FormatBytes(allocation)
                    + ", exactCounter=" + exact);
                Assert.Less(allocation, 64L * 1024L);
            }
            finally
            {
                graph.Dispose();
            }
        }
    }
}
