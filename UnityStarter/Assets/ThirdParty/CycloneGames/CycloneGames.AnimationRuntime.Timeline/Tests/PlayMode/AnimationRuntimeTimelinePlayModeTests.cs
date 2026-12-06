using System.Collections;
using System.Collections.Generic;
using CycloneGames.AnimationRuntime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CycloneGames.AnimationRuntime.Timeline.Tests
{
    public sealed class AnimationRuntimeTimelinePlayModeTests
    {
        private readonly List<Object> _created = new List<Object>(8);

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
        public void TimelineOwnsTheOnlyAnimationOutputAndDrivesExternalTime()
        {
            CreateTimeline("TimelinePoseActor", 1, out PlayableDirector director, out AnimationRuntimeTrack track);
            AnimationClip clip = CreateClip("TimelinePoseClip", 1f);
            AnimationRuntimeClipPlayableAsset clipAsset = AddClip(track, clip, layer: 0, start: 0d, duration: 1d);
            director.time = 0.4d;

            director.Evaluate();

            Assert.AreEqual(1, CountAnimationOutputs(director.playableGraph));
            Assert.AreEqual(1, track.LastStats.ActivePlaybacks);
            Assert.Greater(track.LastStats.Commits, 0L);
            Assert.AreEqual(0.4d, track.LastStats.LastTimelineTime, 0.000001d);

            director.Pause();
            director.time = 0.2d;
            director.Evaluate();
            Assert.AreEqual(1, CountAnimationOutputs(director.playableGraph));
            Assert.AreEqual(0.2d, track.LastStats.LastTimelineTime, 0.000001d);

            director.Play();
            Assert.AreEqual(1, CountAnimationOutputs(director.playableGraph));
            director.Pause();
        }

        [Test]
        public void CapacityAndInvalidLayerFailuresAreObservable()
        {
            CreateTimeline("TimelineCapacityActor", 1, out PlayableDirector director, out AnimationRuntimeTrack track);
            AnimationClip first = CreateClip("TimelineFirst", 1f);
            AnimationClip second = CreateClip("TimelineSecond", 1f);
            AddClip(track, first, layer: 0, start: 0d, duration: 1f);
            AddClip(track, second, layer: 0, start: 0d, duration: 1f);
            director.time = 0.2d;

            director.Evaluate();

            Assert.GreaterOrEqual(track.LastStats.CapacityRejectedCount, 1L);
            Assert.AreEqual(1, track.LastStats.ActivePlaybacks);

            director.Stop();
            TimelineAsset timeline = (TimelineAsset)director.playableAsset;
            director.playableAsset = null;
            Object.DestroyImmediate(timeline);

            var invalidTimeline = ScriptableObject.CreateInstance<TimelineAsset>();
            _created.Add(invalidTimeline);
            AnimationRuntimeTrack invalidTrack = invalidTimeline.CreateTrack<AnimationRuntimeTrack>(null, "Invalid");
            AnimationClip invalidClip = CreateClip("TimelineInvalidLayer", 1f);
            AddClip(invalidTrack, invalidClip, layer: 2, start: 0d, duration: 1f);
            director.playableAsset = invalidTimeline;
            director.SetGenericBinding(invalidTrack, director.GetComponent<Animator>());
            director.time = 0.2d;
            director.Evaluate();
            Assert.GreaterOrEqual(invalidTrack.LastStats.InvalidLayerCount, 1L);
        }

        [UnityTest]
        public IEnumerator StopAndRestartPreserveSingleOutputOwnership()
        {
            CreateTimeline("TimelineRestartActor", 2, out PlayableDirector director, out AnimationRuntimeTrack track);
            AnimationClip clip = CreateClip("TimelineRestartClip", 1f);
            AddClip(track, clip, layer: 0, start: 0d, duration: 1f);

            director.Play();
            director.Evaluate();
            Assert.AreEqual(1, CountAnimationOutputs(director.playableGraph));
            Assert.AreEqual(1, track.LastStats.ActivePlaybacks);

            director.Stop();
            Assert.IsFalse(director.playableGraph.IsValid());
            yield return null;
            Assert.AreEqual(0, track.LastStats.ActivePlaybacks);
            Assert.AreEqual(0, track.LastStats.PlayableCount);
            Assert.GreaterOrEqual(track.LastStats.NativeCacheClearCount, 1L);

            director.Play();
            director.time = 0.25d;
            director.Evaluate();
            Assert.AreEqual(1, CountAnimationOutputs(director.playableGraph));
            Assert.AreEqual(1, track.LastStats.ActivePlaybacks);
        }

        [UnityTest]
        public IEnumerator GraphStopAndRestartRebindsRuntimeVoices()
        {
            CreateTimeline("TimelineGraphRestartActor", 1, out PlayableDirector director, out AnimationRuntimeTrack track);
            AnimationClip clip = CreateClip("TimelineGraphRestartClip", 1f);
            AddClip(track, clip, layer: 0, start: 0d, duration: 1f);

            director.Play();
            director.Evaluate();
            PlayableGraph graph = director.playableGraph;
            Assert.IsTrue(graph.IsValid());
            Assert.AreEqual(1, CountAnimationOutputs(graph));
            Assert.AreEqual(1, track.LastStats.ActivePlaybacks);

            graph.Stop();
            yield return null;
            Assert.AreEqual(0, track.LastStats.ActivePlaybacks);
            Assert.GreaterOrEqual(track.LastStats.NativeCacheClearCount, 1L);

            graph.Play();
            yield return null;
            director.time = 0.3d;
            director.Evaluate();
            Assert.AreEqual(1, CountAnimationOutputs(graph));
            Assert.AreEqual(1, track.LastStats.ActivePlaybacks);
        }

        [Test]
        public void MultipleRuntimeTracksOnOneAnimatorFailClosed()
        {
            CreateTimeline("TimelineConflictActor", 1, out PlayableDirector director, out AnimationRuntimeTrack firstTrack);
            var timeline = (TimelineAsset)director.playableAsset;
            AnimationRuntimeTrack secondTrack = timeline.CreateTrack<AnimationRuntimeTrack>(null, "Runtime Second");
            Animator animator = director.GetComponent<Animator>();
            director.SetGenericBinding(secondTrack, animator);
            AddClip(firstTrack, CreateClip("TimelineConflictFirst", 1f), layer: 0, start: 0d, duration: 1d);
            AddClip(secondTrack, CreateClip("TimelineConflictSecond", 1f), layer: 0, start: 0d, duration: 1d);
            director.time = 0.2d;

            director.Evaluate();

            Assert.AreEqual(1, CountAnimationOutputs(director.playableGraph));
            Assert.GreaterOrEqual(
                firstTrack.LastStats.OutputConflictCount + secondTrack.LastStats.OutputConflictCount,
                1L);
        }

        [Test]
        public void NativeAnimationTrackAndRuntimeTrackKeepOneAnimationOutput()
        {
            CreateTimeline("TimelineNativeConflictActor", 1, out PlayableDirector director, out AnimationRuntimeTrack runtimeTrack);
            var timeline = (TimelineAsset)director.playableAsset;
            AnimationTrack nativeTrack = timeline.CreateTrack<AnimationTrack>(null, "Native Animation");
            Animator animator = director.GetComponent<Animator>();
            director.SetGenericBinding(nativeTrack, animator);
            AddClip(runtimeTrack, CreateClip("TimelineRuntimeConflict", 1f), layer: 0, start: 0d, duration: 1d);
            nativeTrack.CreateClip(CreateClip("TimelineNativeClip", 1f));
            director.time = 0.2d;

            director.Evaluate();

            Assert.AreEqual(1, CountAnimationOutputs(director.playableGraph));
            Assert.GreaterOrEqual(runtimeTrack.LastStats.OutputConflictCount, 1L);
        }

        private void CreateTimeline(
            string actorName,
            int layerCapacity,
            out PlayableDirector director,
            out AnimationRuntimeTrack track)
        {
            var root = new GameObject(actorName);
            _created.Add(root);
            Animator animator = root.AddComponent<Animator>();
            animator.fireEvents = false;
            director = root.AddComponent<PlayableDirector>();
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            _created.Add(timeline);
            track = timeline.CreateTrack<AnimationRuntimeTrack>(null, "Runtime");
            track.SetDefaultLayerCapacity(layerCapacity);
            director.playableAsset = timeline;
            director.SetGenericBinding(track, animator);
        }

        private AnimationRuntimeClipPlayableAsset AddClip(
            AnimationRuntimeTrack track,
            AnimationClip clip,
            int layer,
            double start,
            double duration)
        {
            TimelineClip timelineClip = track.CreateDefaultClip();
            var asset = ScriptableObject.CreateInstance<AnimationRuntimeClipPlayableAsset>();
            _created.Add(asset);
            asset.Clip = clip;
            asset.Layer = layer;
            timelineClip.asset = asset;
            timelineClip.start = start;
            timelineClip.duration = duration;
            return asset;
        }

        private AnimationClip CreateClip(string name, float length)
        {
            var clip = new AnimationClip { name = name };
            clip.SetCurve(
                string.Empty,
                typeof(Transform),
                "localPosition.x",
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(length, 1f)));
            _created.Add(clip);
            return clip;
        }

        private static int CountAnimationOutputs(PlayableGraph graph)
        {
            if (!graph.IsValid())
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < graph.GetOutputCount(); i++)
            {
                if (graph.GetOutput(i).IsPlayableOutputOfType<AnimationPlayableOutput>())
                {
                    count++;
                }
            }

            return count;
        }
    }
}
