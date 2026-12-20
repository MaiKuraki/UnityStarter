using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CycloneGames.AnimationRuntime.Tests
{
    public sealed class AnimationPlaybackTimeModePlayModeTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void MixedClocksKeepIndependentTimesAcrossBackwardAndSeek(bool tickDrivenFirst)
        {
            var actor = new GameObject("MixedPlaybackClockActor");
            AnimationClip externalClip = null;
            AnimationClip tickDrivenClip = null;
            AnimationRuntimeGraph graph = null;
            try
            {
                Animator animator = actor.AddComponent<Animator>();
                externalClip = CreateClip("MixedPlaybackClockExternal");
                tickDrivenClip = CreateClip("MixedPlaybackClockTickDriven");
                int externalLayer = tickDrivenFirst ? 1 : 0;
                int tickDrivenLayer = tickDrivenFirst ? 0 : 1;
                graph = new AnimationRuntimeGraph(
                    animator,
                    new[]
                    {
                        new AnimationLayerDescriptor(null, false, 1f, 1),
                        new AnimationLayerDescriptor(null, false, 1f, 1)
                    },
                    diagnostics: null,
                    timePolicy: AnimationTimePolicy.External,
                    dispatchClipEvents: false);

                var externalKey = new AnimationPlaybackKey(301, 0, externalLayer, 0);
                var tickDrivenKey = new AnimationPlaybackKey(302, 0, tickDrivenLayer, 0);
                Assert.That(graph.BeginPlayback(new AnimationClipRequest(
                    externalKey.InstanceId,
                    externalKey.PlaybackChannel,
                    externalKey.Layer,
                    externalClip,
                    0d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.External)).Succeeded, Is.True);
                Assert.That(graph.BeginPlayback(new AnimationClipRequest(
                    tickDrivenKey.InstanceId,
                    tickDrivenKey.PlaybackChannel,
                    tickDrivenKey.Layer,
                    tickDrivenClip,
                    0d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.TickDriven)).Succeeded, Is.True);

                graph.Commit(ClockTick(0L, 0d, false));
                graph.Commit(ClockTick(1L, 0.5d, false));

                AssertTimes(graph, externalKey, 0d, tickDrivenKey, 0.5d);

                graph.Commit(ClockTick(2L, 0.25d, true));
                AssertTimes(graph, externalKey, 0d, tickDrivenKey, 0.5d);

                graph.Commit(ClockTick(3L, 0.5d, false));
                AssertTimes(graph, externalKey, 0d, tickDrivenKey, 0.75d);

                Assert.That(graph.SeekPlayback(externalKey, 0.4d), Is.EqualTo(AnimationOperationStatus.Success));
                Assert.That(graph.SeekPlayback(tickDrivenKey, 0.1d), Is.EqualTo(AnimationOperationStatus.Success));
                graph.Commit(ClockTick(4L, 0.6d, false));
                AssertTimes(graph, externalKey, 0.4d, tickDrivenKey, 0.1d);

                Assert.That(graph.UpdatePlayback(new AnimationClipRequest(
                    externalKey.InstanceId,
                    externalKey.PlaybackChannel,
                    externalKey.Layer,
                    externalClip,
                    0.8d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.External)), Is.EqualTo(AnimationOperationStatus.Success));
                graph.Commit(ClockTick(5L, 0.7d, false));
                AssertTimes(graph, externalKey, 0.8d, tickDrivenKey, 0.2d);

                Assert.That(graph.UpdatePlayback(new AnimationClipRequest(
                    tickDrivenKey.InstanceId,
                    tickDrivenKey.PlaybackChannel,
                    tickDrivenKey.Layer,
                    tickDrivenClip,
                    0d,
                    1f,
                    speed: 1f,
                    loop: AnimationLoopMode.Loop,
                    timeMode: AnimationPlaybackTimeMode.TickDriven)),
                    Is.EqualTo(AnimationOperationStatus.Success));
                Assert.That(graph.SeekPlayback(tickDrivenKey, 1.5d),
                    Is.EqualTo(AnimationOperationStatus.Success));
                graph.Commit(ClockTick(6L, 0.8d, false));
                AssertTimes(graph, externalKey, 0.8d, tickDrivenKey, 1.5d);
                graph.Commit(ClockTick(7L, 1.0d, false));
                AssertTimes(graph, externalKey, 0.8d, tickDrivenKey, 1.7d);
                graph.Commit(ClockTick(8L, 1.2d, false));
                AssertTimes(graph, externalKey, 0.8d, tickDrivenKey, 1.9d);
                graph.Commit(ClockTick(9L, 1.4d, false));
                AssertTimes(graph, externalKey, 0.8d, tickDrivenKey, 0.1d);
            }
            finally
            {
                graph?.Dispose();
                if (externalClip != null) Object.DestroyImmediate(externalClip);
                if (tickDrivenClip != null) Object.DestroyImmediate(tickDrivenClip);
                Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void ExternalOverrideDoesNotAdvanceWhenTheGraphDefaultsToTickDriven()
        {
            var actor = new GameObject("ExternalOverrideClockActor");
            AnimationClip clip = null;
            AnimationRuntimeGraph graph = null;
            try
            {
                Animator animator = actor.AddComponent<Animator>();
                clip = CreateClip("ExternalOverrideClock");
                graph = new AnimationRuntimeGraph(
                    animator,
                    new[] { AnimationLayerDescriptor.Default },
                    diagnostics: null,
                    timePolicy: AnimationTimePolicy.TickDriven,
                    dispatchClipEvents: false);

                var key = new AnimationPlaybackKey(401, 0, 0, 0);
                Assert.That(graph.BeginPlayback(new AnimationClipRequest(
                    key.InstanceId,
                    key.PlaybackChannel,
                    key.Layer,
                    clip,
                    0.25d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.External)).Succeeded, Is.True);

                graph.Commit(ClockTick(0L, 0d, false));
                long writesBefore = graph.GetStats().NativeWrites;
                long evaluationsBefore = graph.GetStats().Evaluations;
                graph.Commit(ClockTick(1L, 1d, false));

                var snapshot = new AnimationPlaybackSnapshot[1];
                Assert.That(graph.CopyPlaybackSnapshots(0, snapshot), Is.EqualTo(1));
                Assert.That(snapshot[0].Time, Is.EqualTo(0.25d).Within(1e-6d));
                Assert.That(graph.GetStats().NativeWrites, Is.EqualTo(writesBefore),
                    "a static external slot must not receive a new native time");
                Assert.That(graph.GetStats().Evaluations, Is.EqualTo(evaluationsBefore),
                    "the O(1) active-clock count must let the graph skip an all-external commit");
            }
            finally
            {
                graph?.Dispose();
                if (clip != null) Object.DestroyImmediate(clip);
                Object.DestroyImmediate(actor);
            }
        }

        private static AnimationTick ClockTick(long step, double time, bool backward)
        {
            return new AnimationTick(
                time,
                time,
                step,
                AnimationTimeSource.Update,
                backward,
                false);
        }

        private static void AssertTimes(
            AnimationRuntimeGraph graph,
            AnimationPlaybackKey external,
            double expectedExternal,
            AnimationPlaybackKey tickDriven,
            double expectedTickDriven)
        {
            var buffer = new AnimationPlaybackSnapshot[1];
            Assert.That(graph.CopyPlaybackSnapshots(external.Layer, buffer), Is.EqualTo(1));
            Assert.That(buffer[0].Time, Is.EqualTo(expectedExternal).Within(1e-6d));
            Assert.That(graph.CopyPlaybackSnapshots(tickDriven.Layer, buffer), Is.EqualTo(1));
            Assert.That(buffer[0].Time, Is.EqualTo(expectedTickDriven).Within(1e-6d));
        }

        private static AnimationClip CreateClip(string name)
        {
            var clip = new AnimationClip { name = name };
            clip.SetCurve(
                string.Empty,
                typeof(Transform),
                "localPosition.x",
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(2f, 1f)));
            return clip;
        }
    }
}
