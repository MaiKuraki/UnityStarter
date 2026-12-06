using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Tests
{
    public sealed class AnimationClipRangePlayModeTests : LoggedTestBase
    {
        private GameObject _root;
        private Transform _bone;
        private Animator _animator;
        private AnimationRuntimeGraph _graph;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("ClipRangePoseActor");
            _animator = _root.AddComponent<Animator>();
            _animator.fireEvents = false;
            _bone = new GameObject("Bone").transform;
            _bone.SetParent(_root.transform, false);
            _graph = new AnimationRuntimeGraph(_animator, new[] { AnimationLayerDescriptor.Default });
        }

        [TearDown]
        public void TearDown()
        {
            if (_graph != null)
            {
                _graph.Dispose();
            }

            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }
        }

        [Test]
        public void ClampSamplesOnlyTheSelectedSourceSegment()
        {
            AnimationClip clip = CreatePoseClip();
            var range = new AnimationClipRange(0.25f, 0.75f);
            var snapshots = new AnimationPlaybackSnapshot[1];
            var request = new AnimationClipRequest(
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
                range);

            try
            {
                Assert.IsTrue(_graph.BeginPlayback(request).Succeeded);
                _graph.Commit(Tick(0L));
                Assert.AreEqual(2.5f, _bone.localPosition.x, 0.02f);

                Assert.AreEqual(1, _graph.CopyPlaybackSnapshots(0, snapshots));
                double midpoint = snapshots[0].Length * 0.5d;
                Assert.IsTrue(_graph.UpdatePlayback(new AnimationClipRequest(
                    1,
                    0,
                    0,
                    clip,
                    midpoint,
                    1f,
                    false,
                    0,
                    1f,
                    AnimationLoopMode.Clamp,
                    default,
                    AnimationPlaybackTimeMode.External,
                    range)).Succeeded());
                _graph.Commit(Tick(1L));
                Assert.AreEqual(5f, _bone.localPosition.x, 0.03f);

                Assert.IsTrue(_graph.UpdatePlayback(new AnimationClipRequest(
                    1,
                    0,
                    0,
                    clip,
                    10d,
                    1f,
                    false,
                    0,
                    1f,
                    AnimationLoopMode.Clamp,
                    default,
                    AnimationPlaybackTimeMode.External,
                    range)).Succeeded());
                _graph.Commit(Tick(2L));
                Assert.AreEqual(7.5f, _bone.localPosition.x, 0.02f);
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void TransitionValueProducesTheSameRangePoseAsDirectRequest()
        {
            AnimationClip clip = CreatePoseClip();
            var range = new AnimationClipRange(0.2f, 0.6f);
            var transition = new AnimationClipTransition(
                clip,
                new AnimationFade(0f, 1f, 0d),
                range,
                2f,
                AnimationLoopMode.Loop,
                default,
                AnimationPlaybackTimeMode.External);

            try
            {
                AnimationPlaybackResult result = _graph.BeginPlayback(
                    4,
                    5,
                    0,
                    transition,
                    0.25d,
                    1f,
                    2);
                Assert.IsTrue(result.Succeeded);
                _graph.Commit(Tick(0L));

                Assert.AreEqual(4.5f, _bone.localPosition.x, 0.03f);
                Assert.IsTrue(_graph.UpdatePlayback(new AnimationClipRequest(
                    4,
                    5,
                    0,
                    clip,
                    0.25d,
                    1f,
                    false,
                    2,
                    2f,
                    AnimationLoopMode.Loop,
                    default,
                    AnimationPlaybackTimeMode.External,
                    range)).Succeeded());
                _graph.Commit(Tick(1L));
                Assert.AreEqual(4.5f, _bone.localPosition.x, 0.03f);
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }

        private static AnimationTick Tick(long step)
        {
            return new AnimationTick(step * 0.016d, step, AnimationTimeSource.Update);
        }

        private static AnimationClip CreatePoseClip()
        {
            var clip = new AnimationClip { name = "ClipRangePose" };
            var curve = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 10f),
                new Keyframe(1f, 10f, 10f, 0f));
            clip.SetCurve("Bone", typeof(Transform), "localPosition.x", curve);
            return clip;
        }
    }
}
