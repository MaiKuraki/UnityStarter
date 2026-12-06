using System.Collections;
using System.Collections.Generic;
using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;

namespace CycloneGames.AnimationRuntime.Tests.Evidence
{
    public sealed class EvidencePlaybackTimeModeTests : EvidenceTestBase
    {
        private sealed class RecordingClipEventSink : IAnimationClipEventSink
        {
            internal readonly List<int> Markers = new List<int>(4);

            public void OnClipEvent(in AnimationPlaybackHandle handle, in AnimationClipEvent clipEvent)
            {
                Markers.Add(clipEvent.IntParameter);
            }
        }

        [Test]
        public void MixedClockModesAdvanceIndependently()
        {
            CreateActor("MixedClockEvidenceActor", out Animator animator);
            AnimationClip externalClip = CreateClip("MixedClockExternal", 2f);
            AnimationClip tickDrivenClip = CreateClip("MixedClockTickDriven", 2f);
            var graph = new AnimationRuntimeGraph(
                animator,
                new[]
                {
                    new AnimationLayerDescriptor(null, false, 1f, 1),
                    new AnimationLayerDescriptor(null, false, 1f, 1)
                },
                diagnostics: null,
                timePolicy: AnimationTimePolicy.External,
                dispatchClipEvents: false);
            var snapshots = new AnimationPlaybackSnapshot[2];

            try
            {
                var external = new AnimationClipRequest(
                    101,
                    0,
                    0,
                    externalClip,
                    0d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.External);
                var tickDriven = new AnimationClipRequest(
                    102,
                    0,
                    1,
                    tickDrivenClip,
                    0d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.TickDriven);

                Assert.That(graph.BeginPlayback(external).Succeeded, Is.True);
                Assert.That(graph.BeginPlayback(tickDriven).Succeeded, Is.True);
                graph.Commit(Tick(0L, 0d));
                graph.Commit(Tick(1L, 0.5d));

                AssertSnapshot(snapshots, graph, 101, 0d);
                AssertSnapshot(snapshots, graph, 102, 0.5d);

                Assert.That(graph.UpdatePlayback(new AnimationClipRequest(
                    101,
                    0,
                    0,
                    externalClip,
                    1.0d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.External)), Is.EqualTo(AnimationOperationStatus.Success));
                graph.Commit(Tick(2L, 0.75d));

                AssertSnapshot(snapshots, graph, 101, 1.0d);
                AssertSnapshot(snapshots, graph, 102, 0.75d);

                // External -> TickDriven preserves the current pose on the first commit and then advances.
                Assert.That(graph.UpdatePlayback(new AnimationClipRequest(
                    101,
                    0,
                    0,
                    externalClip,
                    0.2d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.TickDriven)), Is.EqualTo(AnimationOperationStatus.Success));
                graph.Commit(Tick(3L, 1.0d));
                AssertSnapshot(snapshots, graph, 101, 1.0d);
                graph.Commit(Tick(4L, 1.25d));
                AssertSnapshot(snapshots, graph, 101, 1.25d);

                // TickDriven -> External re-anchors immediately to the request's local time.
                Assert.That(graph.UpdatePlayback(new AnimationClipRequest(
                    102,
                    0,
                    1,
                    tickDrivenClip,
                    0.25d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.External)), Is.EqualTo(AnimationOperationStatus.Success));
                graph.Commit(Tick(5L, 1.5d));
                AssertSnapshot(snapshots, graph, 102, 0.25d);

                NoteEvidence(
                    "MixedClock",
                    "External/TickDriven modes advanced independently and switched without a pose discontinuity");
            }
            finally
            {
                graph.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator MixedClockWarmCommitsHaveZeroManagedAllocation()
        {
            CreateActor("MixedClockAllocationActor", out Animator animator);
            AnimationClip externalClip = CreateClip("MixedClockAllocationExternal", 2f);
            AnimationClip tickDrivenClip = CreateClip("MixedClockAllocationTickDriven", 2f);
            var graph = new AnimationRuntimeGraph(
                animator,
                new[]
                {
                    new AnimationLayerDescriptor(null, false, 1f, 1),
                    new AnimationLayerDescriptor(null, false, 1f, 1)
                },
                diagnostics: null,
                timePolicy: AnimationTimePolicy.External,
                dispatchClipEvents: false);
            bool profilerWasEnabled = UnityEngine.Profiling.Profiler.enabled;

            try
            {
                var external = new AnimationClipRequest(
                    111,
                    0,
                    0,
                    externalClip,
                    0d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.External);
                var tickDriven = new AnimationClipRequest(
                    112,
                    0,
                    1,
                    tickDrivenClip,
                    0d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.TickDriven);
                Assert.That(graph.BeginPlayback(external).Succeeded, Is.True);
                Assert.That(graph.BeginPlayback(tickDriven).Succeeded, Is.True);

                long step = 0L;
                double clock = 0d;
                for (int i = 0; i < 2000; i++)
                {
                    clock += 0.001d;
                    graph.UpdatePlayback(new AnimationClipRequest(
                        external.InstanceId,
                        external.PlaybackChannel,
                        external.Layer,
                        externalClip,
                        clock,
                        1f,
                        timeMode: AnimationPlaybackTimeMode.External));
                    graph.Commit(Tick(step++, clock));
                }

                yield return null;

                UnityEngine.Profiling.Profiler.enabled = true;
                using (ProfilerRecorder recorder = ProfilerRecorder.StartNew(
                    ProfilerCategory.Memory,
                    "GC Allocated In Frame"))
                {
                    if (!recorder.Valid)
                    {
                        Assert.Ignore("GC Allocated In Frame is unavailable on this host.");
                    }

                    recorder.Reset();
                    for (int i = 0; i < 1000; i++)
                    {
                        clock += 0.001d;
                        graph.UpdatePlayback(new AnimationClipRequest(
                            external.InstanceId,
                            external.PlaybackChannel,
                            external.Layer,
                            externalClip,
                            clock,
                            1f,
                            timeMode: AnimationPlaybackTimeMode.External));
                        graph.Commit(Tick(step++, clock));
                    }

                    yield return null;
                    long allocated = recorder.LastValue;
                    NoteEvidence(
                        "MixedClockAlloc",
                        "1000 warm mixed-clock commits in one frame allocated " + allocated + " managed bytes");
                    Assert.That(allocated, Is.LessThan(256L),
                        "warm mixed-clock Commit and UpdatePlayback must not allocate managed memory");
                }
            }
            finally
            {
                UnityEngine.Profiling.Profiler.enabled = profilerWasEnabled;
                graph.Dispose();
            }
        }

        [Test]
        public void ClipEventsAndExitTimesUseOnlyTheirPlaybackClock()
        {
            CreateActor("MixedClockEventActor", out Animator animator);
            AnimationClip externalClip = CreateClip("MixedClockEventExternal", 1f);
            AnimationClip tickDrivenClip = CreateClip("MixedClockEventTickDriven", 1f);
            externalClip.AddEvent(new AnimationEvent
            {
                time = 0.5f,
                functionName = "ExternalMarker",
                intParameter = 201
            });
            tickDrivenClip.AddEvent(new AnimationEvent
            {
                time = 0.5f,
                functionName = "TickDrivenMarker",
                intParameter = 202
            });

            var graph = new AnimationRuntimeGraph(
                animator,
                new[]
                {
                    new AnimationLayerDescriptor(null, false, 1f, 1),
                    new AnimationLayerDescriptor(null, false, 1f, 1)
                },
                diagnostics: null,
                timePolicy: AnimationTimePolicy.External,
                dispatchClipEvents: true);
            var sink = new RecordingClipEventSink();
            var completedLayers = new List<int>(2);

            try
            {
                graph.SetClipEventSink(sink);
                graph.TransitionCompleted += (handle, reason) =>
                {
                    if (reason == AnimationTransitionReason.ExitTime)
                    {
                        completedLayers.Add(handle.Layer);
                    }
                };

                var external = new AnimationClipRequest(
                    201,
                    0,
                    0,
                    externalClip,
                    0d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.External);
                var tickDriven = new AnimationClipRequest(
                    202,
                    0,
                    1,
                    tickDrivenClip,
                    0d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.TickDriven);

                Assert.That(graph.BeginPlayback(external).Succeeded, Is.True);
                Assert.That(graph.BeginPlayback(tickDriven).Succeeded, Is.True);
                Assert.That(graph.SetExitTime(external.Key, new AnimationExitTime(0.5f)), Is.True);
                Assert.That(graph.SetExitTime(tickDriven.Key, new AnimationExitTime(0.5f)), Is.True);

                graph.Commit(Tick(0L, 0d));
                graph.Commit(Tick(1L, 0.75d));

                Assert.That(sink.Markers, Is.EquivalentTo(new[] { 202 }),
                    "only the TickDriven playback crossed its event window");
                Assert.That(completedLayers, Is.EquivalentTo(new[] { tickDriven.Layer }),
                    "only the TickDriven playback crossed its exit time");

                Assert.That(graph.UpdatePlayback(new AnimationClipRequest(
                    201,
                    0,
                    0,
                    externalClip,
                    0.75d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.External)), Is.EqualTo(AnimationOperationStatus.Success));
                graph.Commit(Tick(2L, 0.8d));

                Assert.That(sink.Markers, Is.EquivalentTo(new[] { 202, 201 }),
                    "the external request crossed its own marker while TickDriven advanced normally");
                Assert.That(completedLayers, Is.EquivalentTo(new[] { tickDriven.Layer, external.Layer }),
                    "the external request crossed its own exit time");

                NoteEvidence(
                    "MixedClockWindow",
                    "tick-only advancement fired marker 202 and its exit; a later external LocalTime update fired "
                    + "marker 201 and its exit without duplicate deliveries");
            }
            finally
            {
                graph.Dispose();
            }
        }

        private static void AssertSnapshot(
            AnimationPlaybackSnapshot[] buffer,
            AnimationRuntimeGraph graph,
            int instanceId,
            double expectedTime)
        {
            for (int layer = 0; layer < graph.LayerCount; layer++)
            {
                int count = graph.CopyPlaybackSnapshots(layer, buffer);
                for (int i = 0; i < count; i++)
                {
                    if (buffer[i].InstanceId == instanceId)
                    {
                        Assert.That(buffer[i].Time, Is.EqualTo(expectedTime).Within(1e-6d));
                        return;
                    }
                }
            }

            Assert.Fail("playback " + instanceId + " was not found");
        }
    }
}
