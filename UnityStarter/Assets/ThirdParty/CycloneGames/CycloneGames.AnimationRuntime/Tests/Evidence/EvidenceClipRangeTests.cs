using System.Collections.Generic;
using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Tests.Evidence
{
    public sealed class EvidenceClipRangeTests : EvidenceTestBase
    {
        private sealed class MarkerSink : IAnimationClipEventSink
        {
            public readonly List<string> Names = new List<string>(8);

            public void OnClipEvent(in AnimationPlaybackHandle handle, in AnimationClipEvent clipEvent)
            {
                Names.Add(clipEvent.FunctionName);
            }
        }

        [Test]
        public void ClampUsesLogicalRangeTimeAndHoldStopsAtTheRangeEnd()
        {
            CreateActor("ClipRangeTimeActor", out Animator animator);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            AnimationClip clip = CreateClip("ClipRangeTimeClip", 2f);
            var snapshots = new AnimationPlaybackSnapshot[1];
            var range = new AnimationClipRange(0.25f, 0.75f);

            try
            {
                var request = new AnimationClipRequest(
                    1,
                    0,
                    0,
                    clip,
                    0.3d,
                    1f,
                    false,
                    0,
                    1f,
                    AnimationLoopMode.Clamp,
                    default,
                    AnimationPlaybackTimeMode.External,
                    range);
                Assert.IsTrue(graph.BeginPlayback(request).Succeeded);
                graph.Commit(Tick(0L, 0d));

                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, snapshots));
                Assert.AreEqual(0.3d, snapshots[0].Time, 1e-6d);
                Assert.AreEqual(range.GetLogicalLength(2d), snapshots[0].Length, 1e-6d);

                Assert.IsTrue(graph.UpdatePlayback(new AnimationClipRequest(
                    1,
                    0,
                    0,
                    clip,
                    5d,
                    1f,
                    false,
                    0,
                    1f,
                    AnimationLoopMode.Clamp,
                    default,
                    AnimationPlaybackTimeMode.External,
                    range)).Succeeded());
                graph.Commit(Tick(1L, 0d));

                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, snapshots));
                Assert.AreEqual(snapshots[0].Length, snapshots[0].Time, 1e-6d);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void HoldLastFrameUsesTheRangeEndInsteadOfTheSourceClipEnd()
        {
            CreateActor("ClipRangeHoldActor", out Animator animator);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            AnimationClip clip = CreateClip("ClipRangeHoldClip", 2f);
            var snapshots = new AnimationPlaybackSnapshot[1];
            var range = new AnimationClipRange(0.2f, 0.6f);

            try
            {
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    1,
                    0,
                    0,
                    clip,
                    0d,
                    1f,
                    true,
                    0,
                    1f,
                    AnimationLoopMode.Clamp,
                    default,
                    AnimationPlaybackTimeMode.External,
                    range)).Succeeded);
                graph.Commit(Tick(0L, 0d));

                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, snapshots));
                Assert.AreEqual(range.GetLogicalLength(2d), snapshots[0].Time, 1e-6d);
                Assert.AreEqual(range.GetLogicalLength(2d), snapshots[0].Length, 1e-6d);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void EventsOutsideTheRangeAreIgnoredAndEndpointsRemainInclusive()
        {
            CreateActor("ClipRangeEventActor", out Animator animator);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            AnimationClip clip = CreateClip("ClipRangeEventClip", 1f);
            var sink = new MarkerSink();
            graph.SetClipEventSink(sink);
            var snapshots = new AnimationPlaybackSnapshot[1];
            AddEvent(clip, 0.1f, "outside-before");
            AddEvent(clip, 0.25f, "range-start");
            AddEvent(clip, 0.5f, "inside");
            AddEvent(clip, 0.75f, "range-end");
            AddEvent(clip, 0.9f, "outside-after");
            var range = new AnimationClipRange(0.25f, 0.75f);

            try
            {
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    1,
                    0,
                    0,
                    clip,
                    0d,
                    1f,
                    false,
                    0,
                    1f,
                    AnimationLoopMode.Clamp,
                    default,
                    AnimationPlaybackTimeMode.External,
                    range)).Succeeded);
                graph.Commit(Tick(0L, 0d));
                CollectionAssert.AreEqual(new[] { "range-start" }, sink.Names);

                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, snapshots));
                sink.Names.Clear();
                Assert.IsTrue(graph.UpdatePlayback(new AnimationClipRequest(
                    1,
                    0,
                    0,
                    clip,
                    snapshots[0].Length * 0.5d,
                    1f,
                    false,
                    0,
                    1f,
                    AnimationLoopMode.Clamp,
                    default,
                    AnimationPlaybackTimeMode.External,
                    range)).Succeeded());
                graph.Commit(Tick(1L, 0d));
                CollectionAssert.AreEqual(new[] { "inside" }, sink.Names);

                sink.Names.Clear();
                Assert.IsTrue(graph.UpdatePlayback(new AnimationClipRequest(
                    1,
                    0,
                    0,
                    clip,
                    1d,
                    1f,
                    false,
                    0,
                    1f,
                    AnimationLoopMode.Clamp,
                    default,
                    AnimationPlaybackTimeMode.External,
                    range)).Succeeded());
                graph.Commit(Tick(2L, 0d));
                CollectionAssert.AreEqual(new[] { "range-end" }, sink.Names);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void ExitTimeUsesProgressInsideTheSelectedRange()
        {
            CreateActor("ClipRangeExitActor", out Animator animator);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            AnimationClip clip = CreateClip("ClipRangeExitClip", 2f);
            var snapshots = new AnimationPlaybackSnapshot[1];
            var range = new AnimationClipRange(0.25f, 0.75f);
            int exits = 0;
            graph.TransitionCompleted += (handle, reason) =>
            {
                if (reason == AnimationTransitionReason.ExitTime)
                {
                    exits++;
                }
            };

            try
            {
                var request = new AnimationClipRequest(
                    1, 0, 0, clip, 0d, 1f, false, 0, 1f, AnimationLoopMode.Clamp, default,
                    AnimationPlaybackTimeMode.External, range);
                Assert.IsTrue(graph.BeginPlayback(request).Succeeded);
                Assert.IsTrue(graph.SetExitTime(request.Key, new AnimationExitTime(0.5f)));
                graph.Commit(Tick(0L, 0d));

                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, snapshots));
                double midpoint = snapshots[0].Length * 0.5d;
                Assert.IsTrue(graph.UpdatePlayback(new AnimationClipRequest(
                    1, 0, 0, clip, midpoint, 1f, false, 0, 1f, AnimationLoopMode.Clamp, default,
                    AnimationPlaybackTimeMode.External, range)).Succeeded());
                graph.Commit(Tick(1L, 0d));

                Assert.AreEqual(1, exits);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void LivePlaybackRejectsARangeChange()
        {
            CreateActor("ClipRangeMismatchActor", out Animator animator);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            AnimationClip clip = CreateClip("ClipRangeMismatchClip", 1f);

            try
            {
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    1, 0, 0, clip, 0d, 1f, false, 0, 1f, AnimationLoopMode.Clamp, default,
                    AnimationPlaybackTimeMode.External,
                    new AnimationClipRange(0.2f, 0.8f))).Succeeded);

                Assert.AreEqual(
                    AnimationOperationStatus.RangeMismatch,
                    graph.UpdatePlayback(new AnimationClipRequest(
                        1, 0, 0, clip, 0d, 1f, false, 0, 1f, AnimationLoopMode.Clamp, default,
                        AnimationPlaybackTimeMode.External,
                        new AnimationClipRange(0.3f, 0.7f))));
            }
            finally
            {
                graph.Dispose();
            }
        }

        private static void AddEvent(AnimationClip clip, float time, string name)
        {
            clip.AddEvent(new AnimationEvent
            {
                time = time,
                functionName = name
            });
        }
    }
}
