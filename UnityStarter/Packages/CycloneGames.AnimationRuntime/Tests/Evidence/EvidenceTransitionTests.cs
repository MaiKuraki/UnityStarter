using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Tests.Evidence
{
    /// <summary>
    /// Weight-fade contract: trajectory, easing, replacement, completion events, release-after-fade and
    /// allocation. Time comes from the absolute <see cref="AnimationTick.TransitionTime"/>, so the tests are independent of
    /// <c>Time.deltaTime</c> and can run in batch mode deterministically.
    /// </summary>
    public sealed class EvidenceTransitionTests : EvidenceTestBase
    {
        private double _transitionClock;

        [SetUp]
        public void ResetTransitionClock()
        {
            _transitionClock = 0d;
        }

        private AnimationTick TickWithDelta(long step, float delta)
        {
            if (step == 0L) _transitionClock = 0d;
            _transitionClock += delta;
            return new AnimationTick(step * 0.016d, _transitionClock, step, AnimationTimeSource.Update);
        }

        [Test]
        public void LinearFade_FollowsTheReferenceTrajectory()
        {
            CreateActor("F1Actor", out Animator animator);
            AnimationClip clip = CreateClip("F1Clip", 10f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            var buffer = new AnimationPlaybackSnapshot[4];

            try
            {
                const float duration = 0.2f;
                const float delta = 0.05f;
                graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, clip, 0d, 1f),
                    new AnimationFade(duration, 1f, 0d, AnimationFadeEasing.Linear));

                for (int step = 1; step <= 4; step++)
                {
                    graph.Commit(TickWithDelta(step, delta));
                    Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, buffer));
                    float expected = AnimationFade.Evaluate(
                        AnimationFadeEasing.Linear,
                        Mathf.Min(1f, (step * delta) / duration));
                    Assert.AreEqual(expected, buffer[0].Weight, 1e-4f, "step " + step);
                }

                Assert.AreEqual(1f, buffer[0].Weight, 1e-4f);
                NoteEvidence("F1", "linear fade over 4 x 50 ms reached weight " + buffer[0].Weight.ToString("0.000"));
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void EasingCurves_AreNormalisedAndMonotonic()
        {
            AnimationFadeEasing[] curves =
            {
                AnimationFadeEasing.Linear,
                AnimationFadeEasing.SmoothStep,
                AnimationFadeEasing.EaseIn,
                AnimationFadeEasing.EaseOut
            };

            for (int i = 0; i < curves.Length; i++)
            {
                AnimationFadeEasing curve = curves[i];
                Assert.AreEqual(0f, AnimationFade.Evaluate(curve, 0f), 1e-6f);
                Assert.AreEqual(1f, AnimationFade.Evaluate(curve, 1f), 1e-6f);

                float previous = 0f;
                for (int step = 1; step <= 10; step++)
                {
                    float value = AnimationFade.Evaluate(curve, step / 10f);
                    Assert.GreaterOrEqual(value, previous - 1e-6f, curve + " must be monotonic");
                    previous = value;
                }
            }

            NoteEvidence("F2", curves.Length + " easing curves: endpoints exact, monotonic over 10 samples");
        }

        [Test]
        public void ReplacementInheritsTheCurrentWeight()
        {
            CreateActor("F3Actor", out Animator animator);
            AnimationClip clip = CreateClip("F3Clip", 10f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            var buffer = new AnimationPlaybackSnapshot[4];

            try
            {
                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 1f));
                graph.Commit(TickWithDelta(0L, 0.016f));

                graph.FadePlayback(
                    new AnimationPlaybackKey(1, 0, 0, 0),
                    new AnimationFade(0.2f, 0.5f, _transitionClock, AnimationFadeEasing.Linear));
                graph.Commit(TickWithDelta(1L, 0.1f));
                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, buffer));
                Assert.AreEqual(0.75f, buffer[0].Weight, 1e-4f);

                graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, clip, 0d, 1f),
                    new AnimationFade(0.2f, 1f, _transitionClock, AnimationFadeEasing.Linear));
                graph.Commit(TickWithDelta(2L, 0.1f));
                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, buffer));
                Assert.AreEqual(0.875f, buffer[0].Weight, 1e-4f,
                    "the new fade starts from the current 0.75, not from 0");

                NoteEvidence("F3", "replacement inherited 0.75 and advanced to " + buffer[0].Weight.ToString("0.000"));
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void CompletionEvent_FiresExactlyOnce()
        {
            CreateActor("F4Actor", out Animator animator);
            AnimationClip clip = CreateClip("F4Clip", 10f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            int events = 0;

            try
            {
                graph.TransitionCompleted += (handle, reason) =>
                {
                    events++;
                    Assert.AreEqual(AnimationTransitionReason.FadeCompleted, reason);
                };

                graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, clip, 0d, 1f),
                    new AnimationFade(0.1f, 1f, _transitionClock, AnimationFadeEasing.Linear));

                graph.Commit(TickWithDelta(1L, 0.05f));
                Assert.AreEqual(0, events);
                graph.Commit(TickWithDelta(2L, 0.05f));
                Assert.AreEqual(1, events);
                graph.Commit(TickWithDelta(3L, 0.5f));
                Assert.AreEqual(1, events, "further commits must not repeat the completion");

                NoteEvidence("F4", "completion events after 3 commits = " + events);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void InstantFade_AppliesImmediatelyWithoutAnEvent()
        {
            CreateActor("F5Actor", out Animator animator);
            AnimationClip clip = CreateClip("F5Clip", 10f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            var buffer = new AnimationPlaybackSnapshot[4];
            int events = 0;

            try
            {
                graph.TransitionCompleted += (handle, reason) => events++;
                graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, clip, 0d, 1f),
                    new AnimationFade(0f, 0.3f, 0d, AnimationFadeEasing.Linear));
                graph.Commit(TickWithDelta(0L, 0.016f));

                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, buffer));
                Assert.AreEqual(0.3f, buffer[0].Weight, 1e-4f);
                Assert.AreEqual(0, events, "a zero-duration fade is not a transition");
                NoteEvidence("F5", "instant fade weight " + buffer[0].Weight.ToString("0.000") + ", events " + events);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void EndPlaybackWithFade_ReleasesOnlyAfterTheRamp()
        {
            CreateActor("F6Actor", out Animator animator);
            AnimationClip clip = CreateClip("F6Clip", 10f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            var buffer = new AnimationPlaybackSnapshot[4];
            int events = 0;

            try
            {
                graph.TransitionCompleted += (handle, reason) => events++;
                var key = new AnimationPlaybackKey(1, 0, 0, 0);
                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 1f));
                graph.Commit(TickWithDelta(0L, 0.016f));

                graph.EndPlayback(key, new AnimationFade(0.1f, 0f, _transitionClock, AnimationFadeEasing.Linear));
                graph.Commit(TickWithDelta(1L, 0.05f));
                Assert.AreEqual(1, graph.GetStats().ActivePlaybacks);
                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, buffer));
                Assert.AreEqual(0.5f, buffer[0].Weight, 1e-4f);

                graph.Commit(TickWithDelta(2L, 0.05f));
                Assert.AreEqual(1, events);
                Assert.AreEqual(1, graph.GetStats().ActivePlaybacks, "release is deferred to the next commit");
                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, buffer));
                Assert.AreEqual(0f, buffer[0].Weight, 1e-4f);

                graph.Commit(TickWithDelta(3L, 0.016f));
                Assert.AreEqual(0, graph.GetStats().ActivePlaybacks);

                NoteEvidence("F6", "fade-out completed, event=" + events + ", playbacks after release="
                    + graph.GetStats().ActivePlaybacks);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void StopAllAndDispose_DoNotRaiseCompletionEvents()
        {
            CreateActor("F7Actor", out Animator animator);
            AnimationClip clip = CreateClip("F7Clip", 10f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            int events = 0;

            try
            {
                graph.TransitionCompleted += (handle, reason) => events++;
                graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, clip, 0d, 1f),
                    new AnimationFade(1f, 1f, 0d, AnimationFadeEasing.Linear));
                graph.Commit(TickWithDelta(0L, 0.1f));
                graph.StopAll();
                graph.Commit(TickWithDelta(1L, 0.1f));

                Assert.AreEqual(0, events);
                Assert.AreEqual(0, graph.GetStats().ActivePlaybacks);
            }
            finally
            {
                graph.Dispose();
            }

            Assert.AreEqual(0, events, "Dispose must not raise completion events");
        }

        [Test]
        public void FadePath_DoesNotAllocate()
        {
            CreateActor("F8Actor", out Animator animator);
            AnimationClip clip = CreateClip("F8Clip", 10f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            int events = 0;
            graph.TransitionCompleted += (handle, reason) => events++;

            try
            {
                long heapDelta = MeasureAllocationDelta(1000, 10000, () =>
                {
                    graph.BeginPlayback(
                        new AnimationClipRequest(1, 0, 0, clip, 0d, 1f),
                        new AnimationFade(1f, 1f, 0d, AnimationFadeEasing.Linear));
                    graph.Commit(TickWithDelta(0L, 0.016f));
                });

                NoteEvidence("F8", "10000 fade starts + commits: heap delta " + FormatBytes(heapDelta)
                    + ", events=" + events);
                Assert.Less(heapDelta, 64L * 1024L, "steady-state fade path must not allocate");
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void FadeMatrix_DurationEasingDelta_AlwaysReachesTheTarget()
        {
            CreateActor("F9Actor", out Animator animator);
            AnimationClip clip = CreateClip("F9Clip", 10f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            var buffer = new AnimationPlaybackSnapshot[4];

            float[] durations = { 0.05f, 0.1f, 0.5f, 1f };
            float[] deltas = { 0.016f, 0.05f, 0.2f };
            AnimationFadeEasing[] curves =
            {
                AnimationFadeEasing.Linear,
                AnimationFadeEasing.SmoothStep,
                AnimationFadeEasing.EaseIn,
                AnimationFadeEasing.EaseOut
            };

            int combinations = 0;
            long step = 0;

            try
            {
                for (int durationIndex = 0; durationIndex < durations.Length; durationIndex++)
                {
                    for (int deltaIndex = 0; deltaIndex < deltas.Length; deltaIndex++)
                    {
                        for (int curveIndex = 0; curveIndex < curves.Length; curveIndex++)
                        {
                            graph.StopAll();
                            graph.Commit(TickWithDelta(step++, 0.016f));

                            graph.BeginPlayback(
                                new AnimationClipRequest(1, 0, 0, clip, 0d, 1f),
                                new AnimationFade(durations[durationIndex], 1f, 0d, curves[curveIndex]));

                            int steps = Mathf.CeilToInt(durations[durationIndex] / deltas[deltaIndex]) + 1;
                            for (int i = 0; i < steps; i++)
                            {
                                graph.Commit(TickWithDelta(step++, deltas[deltaIndex]));
                            }

                            Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, buffer));
                            Assert.AreEqual(1f, buffer[0].Weight, 1e-4f,
                                "duration=" + durations[durationIndex] + " delta=" + deltas[deltaIndex]
                                + " curve=" + curves[curveIndex]);
                            combinations++;
                        }
                    }
                }

                NoteEvidence("F9", "fade matrix: " + combinations + " combinations all reached weight 1");
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void UpdatePlaybackWeight_IsIgnoredWhileAFadeIsActive()
        {
            CreateActor("F10Actor", out Animator animator);
            AnimationClip clip = CreateClip("F10Clip", 10f);
            var diagnostics = new CountingDiagnostics(true);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default }, diagnostics);
            var buffer = new AnimationPlaybackSnapshot[4];

            try
            {
                graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, clip, 0d, 1f),
                    new AnimationFade(1f, 1f, 0d, AnimationFadeEasing.Linear));

                graph.UpdatePlayback(new AnimationClipRequest(1, 0, 0, clip, 0.1d, 0.1f));
                graph.Commit(TickWithDelta(0L, 0.1f));

                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, buffer));
                Assert.AreEqual(0.1f, buffer[0].Weight, 1e-4f, "the fade, not UpdatePlayback, owns the weight");
                Assert.AreEqual(1, diagnostics.WarningCount);

                graph.UpdatePlayback(new AnimationClipRequest(1, 0, 0, clip, 0.2d, 0.2f));
                graph.Commit(TickWithDelta(1L, 0.1f));
                Assert.AreEqual(1, diagnostics.WarningCount, "the conflict warning is reported once per graph");

                NoteEvidence("F10", "weight conflict warnings=" + diagnostics.WarningCount
                    + ", weight=" + buffer[0].Weight.ToString("0.000"));
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void CompletedFade_AllowsDirectWeightUpdate()
        {
            CreateActor("FadeWeightActor", out Animator animator);
            AnimationClip clip = CreateClip("FadeWeightClip", 10f);
            var diagnostics = new CountingDiagnostics(true);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default }, diagnostics);
            var buffer = new AnimationPlaybackSnapshot[4];

            try
            {
                graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, clip, 0d, 1f),
                    new AnimationFade(0.1f, 0.8f, 0d, AnimationFadeEasing.Linear));
                graph.Commit(TickWithDelta(0L, 0.1f));

                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, buffer));
                Assert.AreEqual(0.8f, buffer[0].Weight, 1e-4f);

                graph.UpdatePlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 0.25f));
                graph.Commit(TickWithDelta(1L, 0.1f));

                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, buffer));
                NoteEvidence(
                    "Fade-Weight",
                    "completed fade then direct weight 0.25 produced weight " + buffer[0].Weight.ToString("0.000")
                    + " and " + diagnostics.WarningCount + " weight-conflict warning(s)");
                Assert.AreEqual(0.25f, buffer[0].Weight, 1e-4f,
                    "a completed, rewindable fade must not continue to own the playback weight");
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void CompletedFade_DoesNotEvaluateOnStaticExternalClockAdvance()
        {
            CreateActor("StaticFadeActor", out Animator animator);
            AnimationClip clip = CreateClip("StaticFadeClip", 10f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });

            try
            {
                var key = new AnimationPlaybackKey(1, 0, 0, 0);
                graph.BeginPlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 1f));
                graph.Commit(new AnimationTick(0d, 0d, 0L, AnimationTimeSource.Update));
                graph.FadePlayback(key, new AnimationFade(0.1f, 1f, 0d, AnimationFadeEasing.Linear));
                graph.Commit(new AnimationTick(0d, 0.1d, 1L, AnimationTimeSource.Update));

                long evaluationsBefore = graph.GetStats().Evaluations;
                long writesBefore = graph.GetStats().NativeWrites;
                const int commits = 100;

                for (int i = 0; i < commits; i++)
                {
                    double transitionTime = 0.1d + ((i + 1) * 0.01d);
                    graph.Commit(new AnimationTick(0d, transitionTime, i + 2L, AnimationTimeSource.Update));
                }

                long evaluationDelta = graph.GetStats().Evaluations - evaluationsBefore;
                long writeDelta = graph.GetStats().NativeWrites - writesBefore;
                NoteEvidence(
                    "Fade-Static",
                    commits + " post-completion transition-clock commits with a static external clip produced "
                    + evaluationDelta + " evaluations and " + writeDelta + " native writes");

                Assert.AreEqual(0L, evaluationDelta,
                    "a completed fade must not make a static external playback look dirty");
                Assert.AreEqual(0L, writeDelta,
                    "a completed fade must not rewrite unchanged clip time or weight");
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void TransitionRewind_RecrossesCompletionExactlyOnce()
        {
            CreateActor("FadeRewindActor", out Animator animator);
            AnimationClip clip = CreateClip("FadeRewindClip", 10f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            var buffer = new AnimationPlaybackSnapshot[4];
            int completionEvents = 0;

            try
            {
                graph.TransitionCompleted += (handle, reason) =>
                {
                    if (reason == AnimationTransitionReason.FadeCompleted)
                    {
                        completionEvents++;
                    }
                };

                graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, clip, 0d, 1f),
                    new AnimationFade(1f, 1f, 0d, AnimationFadeEasing.Linear));

                graph.Commit(new AnimationTick(0d, 0.5d, 0L, AnimationTimeSource.Update));
                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, buffer));
                Assert.AreEqual(0.5f, buffer[0].Weight, 1e-4f);

                graph.Commit(new AnimationTick(0d, 1d, 1L, AnimationTimeSource.Update));
                graph.Commit(new AnimationTick(0d, 1.5d, 2L, AnimationTimeSource.Update));
                Assert.AreEqual(1, completionEvents);

                graph.Commit(new AnimationTick(0d, 0.5d, 3L, AnimationTimeSource.Update));
                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, buffer));
                Assert.AreEqual(0.5f, buffer[0].Weight, 1e-4f, "rewinding must recompute the ramp");
                Assert.AreEqual(1, completionEvents, "rewinding alone is not a new completion crossing");

                graph.Commit(new AnimationTick(0d, 1d, 4L, AnimationTimeSource.Update));
                Assert.AreEqual(2, completionEvents, "re-crossing completion emits one new event");
                graph.Commit(new AnimationTick(0d, 1.5d, 5L, AnimationTimeSource.Update));
                Assert.AreEqual(2, completionEvents, "further forward commits do not duplicate completion");

                NoteEvidence(
                    "Fade-Rewind",
                    "completion fired once, rewind restored weight 0.500, recross produced event count "
                    + completionEvents);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void LayerFadeRewind_RestoresIntermediateWeight()
        {
            CreateActor("LayerFadeRewindActor", out Animator animator);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });

            try
            {
                graph.SetLayerWeight(0, 1f);
                graph.Commit(new AnimationTick(0d, 0d, 0L, AnimationTimeSource.Update));
                graph.SetLayerWeight(0, 0f, new AnimationFade(1f, 0f, 0d, AnimationFadeEasing.Linear));

                graph.Commit(new AnimationTick(0d, 0.5d, 1L, AnimationTimeSource.Update));
                Assert.AreEqual(0.5f, graph.GetLayerWeight(0), 1e-4f);

                graph.Commit(new AnimationTick(0d, 1d, 2L, AnimationTimeSource.Update));
                Assert.AreEqual(0f, graph.GetLayerWeight(0), 1e-4f);

                graph.Commit(new AnimationTick(0d, 0.5d, 3L, AnimationTimeSource.Update));
                Assert.AreEqual(0.5f, graph.GetLayerWeight(0), 1e-4f,
                    "rewinding a completed layer fade must restore the ramp result");
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void DirectWeightAfterFadeCompletion_CancelsRewind()
        {
            CreateActor("FadeSupersededActor", out Animator animator);
            AnimationClip clip = CreateClip("FadeSupersededClip", 10f);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });
            var snapshots = new AnimationPlaybackSnapshot[1];

            try
            {
                graph.BeginPlayback(
                    new AnimationClipRequest(1, 0, 0, clip, 0d, 1f),
                    new AnimationFade(1f, 1f, 0d, AnimationFadeEasing.Linear));
                graph.Commit(new AnimationTick(0d, 1d, 0L, AnimationTimeSource.Update));

                graph.UpdatePlayback(new AnimationClipRequest(1, 0, 0, clip, 0d, 0.2f));
                graph.Commit(new AnimationTick(0d, 1.1d, 1L, AnimationTimeSource.Update));

                graph.Commit(new AnimationTick(0d, 0.5d, 2L, AnimationTimeSource.Update));
                Assert.AreEqual(1, graph.CopyPlaybackSnapshots(0, snapshots));
                Assert.AreEqual(0.2f, snapshots[0].Weight, 1e-4f,
                    "a direct weight update must supersede the completed fade");
            }
            finally
            {
                graph.Dispose();
            }
        }
    }
}
