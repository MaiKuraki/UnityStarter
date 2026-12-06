using System;
using System.Collections;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CycloneGames.AnimationRuntime.Tests.Evidence
{
    /// <summary>
    /// Event queue capacity and clip-event cache lifetime. Both are production limits, not micro-optimisations:
    /// a dropped marker is a missed gameplay event, and a retained clip is an asset that cannot unload.
    /// </summary>
    public sealed class EvidenceQueueAndLifetimeTests : EvidenceTestBase
    {
        private sealed class Sink : IAnimationClipEventSink
        {
            public int Total;
            public readonly Dictionary<AnimationPlaybackHandle, int> PerHandle =
                new Dictionary<AnimationPlaybackHandle, int>();

            public void OnClipEvent(in AnimationPlaybackHandle handle, in AnimationClipEvent clipEvent)
            {
                Total++;
                PerHandle.TryGetValue(handle, out int count);
                PerHandle[handle] = count + 1;
            }
        }

        private sealed class CountingSink : IAnimationClipEventSink
        {
            public int Total;

            public void OnClipEvent(in AnimationPlaybackHandle handle, in AnimationClipEvent clipEvent)
            {
                Total++;
            }
        }

        private sealed class MarkerNameSink : IAnimationClipEventSink
        {
            public int Original;
            public int Late;

            public void OnClipEvent(in AnimationPlaybackHandle handle, in AnimationClipEvent clipEvent)
            {
                if (clipEvent.FunctionName == "Original")
                {
                    Original++;
                }
                else if (clipEvent.FunctionName == "Late")
                {
                    Late++;
                }
            }
        }

        private static AnimationTick Tick(long step)
        {
            return new AnimationTick(step * 0.016d, step, AnimationTimeSource.Update);
        }

        private AnimationClip ClipWithMarkers(int markerCount)
        {
            AnimationClip clip = CreateClip("QueueClip_" + markerCount, 1f);
            clip.wrapMode = WrapMode.ClampForever;
            for (int i = 0; i < markerCount; i++)
            {
                clip.AddEvent(new AnimationEvent
                {
                    time = (i + 1f) / (markerCount + 1f),
                    functionName = "Q" + i
                });
            }

            return clip;
        }

        [TestCase(3)]
        [TestCase(4)]
        [TestCase(8)]
        public void EventQueue_MaxDepth_AllMarkersAreDelivered(int markerCount)
        {
            CreateActor("Queue_" + markerCount, out Animator animator);
            AnimationClip clip = ClipWithMarkers(markerCount);
            var descriptors = new AnimationLayerDescriptor[8];
            for (int i = 0; i < 8; i++)
            {
                descriptors[i] = new AnimationLayerDescriptor(null, false, 1f, 8);
            }

            var graph = new AnimationRuntimeGraph(animator, descriptors);
            var sink = new Sink();
            graph.SetClipEventSink(sink);
            var keys = new List<AnimationPlaybackKey>(64);

            try
            {
                for (int layer = 0; layer < 8; layer++)
                {
                    for (int slot = 0; slot < 8; slot++)
                    {
                        int instance = layer * 8 + slot + 1;
                        graph.BeginPlayback(new AnimationClipRequest(instance, 0, layer, clip, 0d, 1f));
                        keys.Add(new AnimationPlaybackKey(instance, 0, layer, 0));
                    }
                }

                graph.Commit(Tick(0L));
                for (int i = 0; i < keys.Count; i++)
                {
                    graph.UpdatePlayback(new AnimationClipRequest(
                        keys[i].InstanceId, keys[i].PlaybackChannel, keys[i].Layer, clip, 1d, 1f));
                }

                graph.Commit(Tick(1L));

                NoteEvidence("queue", "8x8 playbacks x " + markerCount + " markers: total=" + sink.Total
                    + " handles=" + sink.PerHandle.Count);
                Assert.AreEqual(64, sink.PerHandle.Count);
                Assert.AreEqual(64 * markerCount, sink.Total, "no marker may be dropped at max depth");
                foreach (KeyValuePair<AnimationPlaybackHandle, int> pair in sink.PerHandle)
                {
                    Assert.AreEqual(markerCount, pair.Value);
                }
            }
            finally
            {
                graph.Dispose();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference CacheClipAndDispose(AnimationRuntimeGraph graph)
        {
            var clip = new AnimationClip { name = "CacheClip", wrapMode = WrapMode.ClampForever };
            clip.SetCurve(string.Empty, typeof(Transform), "localPosition.x",
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f)));
            clip.AddEvent(new AnimationEvent { time = 0.5f, functionName = "CacheMarker" });

            graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 1f));
            graph.Commit(Tick(0L));
            graph.UpdatePlayback(new AnimationClipRequest(1, 0, 0, clip, 0.6d, 1f));
            graph.Commit(Tick(1L));
            graph.Dispose();

            var weak = new WeakReference(clip);
            UnityEngine.Object.DestroyImmediate(clip);
            return weak;
        }

        [Test]
        public void EventQueue_PeakThenSteady_DoesNotAllocate()
        {
            CreateActor("QueueAlloc", out Animator animator);
            AnimationClip clip = ClipWithMarkers(8);
            var descriptors = new AnimationLayerDescriptor[8];
            for (int i = 0; i < 8; i++)
            {
                descriptors[i] = new AnimationLayerDescriptor(null, false, 1f, 8);
            }

            var graph = new AnimationRuntimeGraph(animator, descriptors);
            var sink = new Sink();
            graph.SetClipEventSink(sink);
            var keys = new List<AnimationPlaybackKey>(64);

            try
            {
                for (int layer = 0; layer < 8; layer++)
                {
                    for (int slot = 0; slot < 8; slot++)
                    {
                        int instance = layer * 8 + slot + 1;
                        graph.BeginPlayback(new AnimationClipRequest(instance, 0, layer, clip, 0d, 1f));
                        keys.Add(new AnimationPlaybackKey(instance, 0, layer, 0));
                    }
                }

                graph.Commit(Tick(0L));
                for (int i = 0; i < keys.Count; i++)
                {
                    graph.UpdatePlayback(new AnimationClipRequest(
                        keys[i].InstanceId, keys[i].PlaybackChannel, keys[i].Layer, clip, 1d, 1f));
                }

                graph.Commit(Tick(1L)); // grows and retains the observed capacity

                long step = 2;
                long heapDelta = MeasureAllocationDelta(100, 2000, () =>
                {
                    for (int i = 0; i < keys.Count; i++)
                    {
                        graph.UpdatePlayback(new AnimationClipRequest(
                            keys[i].InstanceId, keys[i].PlaybackChannel, keys[i].Layer, clip, 0d, 1f));
                    }

                    graph.Commit(new AnimationTick(step * 0.016d, step++, AnimationTimeSource.Update));
                    for (int i = 0; i < keys.Count; i++)
                    {
                        graph.UpdatePlayback(new AnimationClipRequest(
                            keys[i].InstanceId, keys[i].PlaybackChannel, keys[i].Layer, clip, 1d, 1f));
                    }

                    graph.Commit(new AnimationTick(step * 0.016d, step++, AnimationTimeSource.Update));
                });

                NoteEvidence("queue-alloc", "peak 512 then 2000 cycles: heap delta " + FormatBytes(heapDelta));
                Assert.Less(heapDelta, 128L * 1024L, "the grown queue must be reused without steady allocation");
            }
            finally
            {
                graph.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator ClipEventCache_DoesNotKeepDestroyedClipAlive()
        {
            CreateActor("CacheActor", out Animator animator);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });

            WeakReference weak = CacheClipAndDispose(graph);

            yield return Resources.UnloadUnusedAssets();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            NoteEvidence("cache", "destroyed clip alive after GC = " + weak.IsAlive);
            Assert.IsFalse(weak.IsAlive, "the clip-event cache must not keep a destroyed clip alive");
        }

        [Test]
        public void ClipDestroyedMidPlay_TerminatesWithoutEvents()
        {
            CreateActor("DestroyedClipActor", out Animator animator);
            var clip = new AnimationClip { name = "DestroyedClip", wrapMode = WrapMode.ClampForever };
            clip.SetCurve(string.Empty, typeof(Transform), "localPosition.x",
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f)));
            clip.AddEvent(new AnimationEvent { time = 0.5f, functionName = "Gone" });

            var sink = new Sink();
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            graph.SetClipEventSink(sink);

            try
            {
                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 1f));
                graph.Commit(Tick(0L));
                int before = sink.Total;

                UnityEngine.Object.DestroyImmediate(clip);
                clip = null;

                // The development watchdog runs every 30 commits; commit through one full interval.
                for (int i = 0; i < 30; i++)
                {
                    graph.Commit(Tick(1L + i));
                }

                NoteEvidence("destroyed", "events before=" + before + " after=" + sink.Total
                    + " active=" + graph.GetStats().ActivePlaybacks);
                Assert.AreEqual(before, sink.Total, "a destroyed clip must not dispatch markers");
                Assert.AreEqual(0, graph.GetStats().ActivePlaybacks);
            }
            finally
            {
                graph.Dispose();
                if (clip != null)
                {
                    UnityEngine.Object.DestroyImmediate(clip);
                }
            }
        }

        [Test]
        public void SameInstanceTwoClipChannels_EventsAreIsolated()
        {
            CreateActor("ChannelActor", out Animator animator);
            AnimationClip clip = CreateClip("ChannelClip", 1f);
            clip.AddEvent(new AnimationEvent { time = 0.5f, functionName = "ChannelMarker" });
            var sink = new Sink();
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            graph.SetClipEventSink(sink);

            try
            {
                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 1f, false, 0));
                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 1f, false, 1));
                graph.Commit(Tick(0L));
                graph.UpdatePlayback(new AnimationClipRequest(1, 0, 0, clip, 0.6d, 1f, false, 0));
                graph.UpdatePlayback(new AnimationClipRequest(1, 0, 0, clip, 0.6d, 1f, false, 1));
                graph.Commit(Tick(1L));

                NoteEvidence("channels", "events=" + sink.Total + " handles=" + sink.PerHandle.Count);
                Assert.AreEqual(2, sink.Total);
                Assert.AreEqual(2, sink.PerHandle.Count);
                foreach (KeyValuePair<AnimationPlaybackHandle, int> pair in sink.PerHandle)
                {
                    Assert.AreEqual(1, pair.Value);
                }
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void ClipEventQueueStats_TrackReservationAndExplicitTrim()
        {
            CreateActor("QueueStatsActor", out Animator animator);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });

            try
            {
                AnimationRuntimeStats initial = graph.GetStats();
                Assert.AreEqual(0, initial.ClipEventQueueCapacity);
                Assert.AreEqual(0, initial.ClipEventQueueHighWater);
                Assert.AreEqual(0L, initial.ClipEventBufferTrimCount);

                graph.EnsureClipEventCapacity(1024);
                Assert.AreEqual(1024, graph.GetStats().ClipEventQueueCapacity);

                Assert.IsTrue(graph.TrimEventBuffers());
                AnimationRuntimeStats trimmed = graph.GetStats();
                Assert.AreEqual(AnimationRuntimeLimits.InitialClipEventQueueCapacity, trimmed.ClipEventQueueCapacity);
                Assert.AreEqual(1L, trimmed.ClipEventBufferTrimCount);
                Assert.IsFalse(graph.TrimEventBuffers(), "repeated trim at the retained capacity is a no-op");

                graph.EnsureClipEventCapacity(AnimationRuntimeLimits.MaxPendingClipEventsPerCommit + 1000);
                Assert.AreEqual(
                    AnimationRuntimeLimits.MaxPendingClipEventsPerCommit,
                    graph.GetStats().ClipEventQueueCapacity);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void ClipEventQueue_4096PeakRetainsCapacityWithoutSteadyAllocation()
        {
            CreateActor("QueueHighWaterActor", out Animator animator);
            AnimationClip peakClip = ClipWithMarkers(AnimationRuntimeLimits.MaxPendingClipEventsPerCommit);
            AnimationClip steadyClip = ClipWithMarkers(64);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            var sink = new CountingSink();

            try
            {
                graph.SetClipEventSink(sink);
                graph.EnsureClipEventCapacity(AnimationRuntimeLimits.MaxPendingClipEventsPerCommit);
                Assert.IsTrue(graph.PrewarmClipEvents(peakClip));
                Assert.IsTrue(graph.PrewarmClipEvents(steadyClip));

                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, peakClip, 0d, 1f));
                graph.Commit(Tick(0L));
                graph.UpdatePlayback(new AnimationClipRequest(1, 0, 0, peakClip, 1d, 1f));
                graph.Commit(Tick(1L));

                AnimationRuntimeStats peak = graph.GetStats();
                Assert.AreEqual(AnimationRuntimeLimits.MaxPendingClipEventsPerCommit, sink.Total);
                Assert.AreEqual(AnimationRuntimeLimits.MaxPendingClipEventsPerCommit, peak.ClipEventQueueCapacity);
                Assert.AreEqual(AnimationRuntimeLimits.MaxPendingClipEventsPerCommit, peak.ClipEventQueueHighWater);

                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, steadyClip, 0d, 1f));
                graph.Commit(Tick(2L));

                long step = 3L;
                long allocation = MeasureAllocationDeltaExact(
                    10,
                    5000,
                    () =>
                    {
                        graph.UpdatePlayback(new AnimationClipRequest(1, 0, 0, steadyClip, 0d, 1f));
                        graph.Commit(new AnimationTick(0d, step++, AnimationTimeSource.Update));
                        graph.UpdatePlayback(new AnimationClipRequest(1, 0, 0, steadyClip, 1d, 1f));
                        graph.Commit(new AnimationTick(0d, step++, AnimationTimeSource.Update));
                    },
                    out bool exact);

                NoteEvidence(
                    "queue-high-water",
                    "4096 peak: capacity=" + graph.GetStats().ClipEventQueueCapacity
                    + ", highWater=" + graph.GetStats().ClipEventQueueHighWater
                    + ", 10000 steady commits allocation=" + FormatBytes(allocation)
                    + ", exactCounter=" + exact);

                Assert.AreEqual(AnimationRuntimeLimits.MaxPendingClipEventsPerCommit,
                    graph.GetStats().ClipEventQueueCapacity,
                    "draining events must not shrink a reserved queue");
                Assert.Less(allocation, 64L * 1024L,
                    "the retained high-water buffer must be reusable without managed allocation");
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void ClipEventQueue_OverflowIsBoundedAndObservable()
        {
            CreateActor("QueueOverflowActor", out Animator animator);
            int markerCount = AnimationRuntimeLimits.MaxPendingClipEventsPerCommit + 4;
            AnimationClip clip = ClipWithMarkers(markerCount);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            var sink = new CountingSink();

            try
            {
                graph.SetClipEventSink(sink);
                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 1f));
                graph.Commit(Tick(0L));
                graph.UpdatePlayback(new AnimationClipRequest(1, 0, 0, clip, 1d, 1f));
                graph.Commit(Tick(1L));

                AnimationRuntimeStats stats = graph.GetStats();
                NoteEvidence(
                    "queue-overflow",
                    "capacity=" + stats.ClipEventQueueCapacity + ", delivered=" + sink.Total
                    + ", dropped=" + graph.DroppedClipEvents);

                Assert.AreEqual(AnimationRuntimeLimits.MaxPendingClipEventsPerCommit, sink.Total);
                Assert.AreEqual(4L, graph.DroppedClipEvents);
                Assert.AreEqual(AnimationRuntimeLimits.MaxPendingClipEventsPerCommit, stats.ClipEventQueueCapacity);
                Assert.AreEqual(AnimationRuntimeLimits.MaxPendingClipEventsPerCommit, stats.ClipEventQueueHighWater);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void PrewarmClipEvents_UsesTheWarmedSnapshot()
        {
            CreateActor("PrewarmEventsActor", out Animator animator);
            AnimationClip clip = CreateClip("PrewarmEventsClip", 1f);
            clip.AddEvent(new AnimationEvent { time = 0.5f, functionName = "Original" });
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            var sink = new MarkerNameSink();

            try
            {
                Assert.IsTrue(graph.PrewarmClipEvents(clip));
                clip.AddEvent(new AnimationEvent { time = 0.25f, functionName = "Late" });
                graph.SetClipEventSink(sink);

                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 1f));
                graph.Commit(Tick(0L));
                graph.UpdatePlayback(new AnimationClipRequest(1, 0, 0, clip, 1d, 1f));
                graph.Commit(Tick(1L));

                Assert.AreEqual(1, sink.Original);
                Assert.AreEqual(0, sink.Late, "prewarmed playback must use the cached event snapshot");
                NoteEvidence(
                    "prewarm-events",
                    "cached original=" + sink.Original + ", post-prewarm event delivered=" + sink.Late);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void PrewarmClipEvents_InvalidClipDoesNotChangePlaybackState()
        {
            CreateActor("PrewarmInvalidEventActor", out Animator animator);
            AnimationClip clip = CreateClip("PrewarmInvalidEventClip", 1f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });

            try
            {
                AnimationPlaybackHandle handle = graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, clip, 0d, 1f)).Handle;
                graph.Commit(Tick(0L));

                Assert.IsFalse(graph.PrewarmClipEvents(null));
                Assert.IsTrue(graph.IsPlaybackAlive(handle));
                Assert.AreEqual(1, graph.GetStats().ActivePlaybacks);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void PrewarmPlayables_ReusesNativeNodeOnFirstPlayback()
        {
            CreateActor("PrewarmPlayableActor", out Animator animator);
            AnimationClip clip = CreateClip("PrewarmPlayableClip", 1f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });

            try
            {
                int playablesBefore = graph.PlayableCount;
                int prepared = graph.PrewarmPlayables(clip, 0, 1);
                int playablesAfter = graph.PlayableCount;
                long recreatedBefore = graph.GetStats().RecreatedPlayables;

                Assert.AreEqual(1, prepared);
                Assert.Greater(playablesAfter, playablesBefore);
                Assert.AreEqual(0, graph.GetStats().ActivePlaybacks);

                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 1f));
                graph.Commit(Tick(0L));

                Assert.AreEqual(playablesAfter, graph.PlayableCount);
                Assert.AreEqual(recreatedBefore, graph.GetStats().RecreatedPlayables,
                    "the first playback should reuse the warmed native Playable");
                Assert.GreaterOrEqual(graph.GetStats().ReusedPlayables, 1L);
                NoteEvidence(
                    "prewarm-playable",
                    "prepared=" + prepared + ", playables=" + graph.PlayableCount
                    + ", recreated delta=" + (graph.GetStats().RecreatedPlayables - recreatedBefore)
                    + ", reused=" + graph.GetStats().ReusedPlayables);

                Assert.AreEqual(0, graph.PrewarmPlayables(null, 0, 1));
                Assert.AreEqual(0, graph.PrewarmPlayables(clip, -1, 1));
                Assert.AreEqual(0, graph.PrewarmPlayables(clip, 0, 0));
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void ClearCachedPlayables_ReleasesStopAllCacheAndAllowsReplay()
        {
            CreateActor("ClearCacheActor", out Animator animator);
            AnimationClip clip = CreateClip("ClearCacheClip", 1f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });

            try
            {
                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 1f));
                graph.Commit(Tick(0L));
                int playableCount = graph.PlayableCount;

                graph.StopAll();
                Assert.AreEqual(playableCount, graph.PlayableCount,
                    "StopAll retains native clip cache by design");

                int cleared = graph.ClearCachedPlayables();
                Assert.Greater(cleared, 0);
                Assert.AreEqual(playableCount - cleared, graph.PlayableCount);
                Assert.AreEqual(0, graph.ClearCachedPlayables());

                long recreatedBefore = graph.GetStats().RecreatedPlayables;
                Assert.IsTrue(graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, clip, 0d, 1f)).Succeeded);
                graph.Commit(Tick(1L));
                Assert.Greater(graph.GetStats().RecreatedPlayables, recreatedBefore,
                    "playback after cache clear recreates the native clip node");
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void ClearCachedPlayables_PreservesActivePlayback()
        {
            CreateActor("ClearCacheActiveActor", out Animator animator);
            AnimationClip firstClip = CreateClip("ClearCacheFirst", 1f);
            AnimationClip secondClip = CreateClip("ClearCacheSecond", 2f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            var snapshots = new AnimationPlaybackSnapshot[1];

            try
            {
                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, firstClip, 0d, 1f));
                graph.Commit(Tick(0L));
                AnimationPlaybackHandle live = graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, secondClip, 0d, 1f)).Handle;
                graph.Commit(Tick(1L));

                int before = graph.PlayableCount;
                int cleared = graph.ClearCachedPlayables();

                Assert.Greater(cleared, 0);
                Assert.AreEqual(before - cleared, graph.PlayableCount);
                Assert.IsTrue(graph.IsPlaybackAlive(live));
                Assert.AreEqual(1, graph.GetStats().ActivePlaybacks);
                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, snapshots));
                Assert.AreEqual(2f, snapshots[0].Length, 1e-3f);

                graph.Commit(Tick(2L));
                Assert.IsTrue(graph.IsPlaybackAlive(live));
            }
            finally
            {
                graph.Dispose();
            }
        }
    }
}
