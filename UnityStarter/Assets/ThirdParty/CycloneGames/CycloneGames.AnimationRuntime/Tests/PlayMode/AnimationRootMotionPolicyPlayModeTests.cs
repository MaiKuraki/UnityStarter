using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace CycloneGames.AnimationRuntime.Tests
{
    public sealed class AnimationRootMotionPolicyPlayModeTests
    {
        [Test]
        public void ActiveProvidersMergeByAxisAndSuppressionWins()
        {
            var actor = new GameObject("RootMotionPolicyActor");
            AnimationClip first = null;
            AnimationClip second = null;
            AnimationRuntimeGraph graph = null;
            try
            {
                Animator animator = actor.AddComponent<Animator>();
                first = CreateClip("PolicyFirst");
                second = CreateClip("PolicySecond");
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

                var horizontal = new AnimationRootMotionPolicy(
                    AnimationRootMotionMode.Provide,
                    RootMotionAxis.Horizontal,
                    0.5f,
                    0f);
                var rotation = new AnimationRootMotionPolicy(
                    AnimationRootMotionMode.Provide,
                    RootMotionAxis.Rotation,
                    0f,
                    0.25f);
                var firstRequest = new AnimationClipRequest(
                    41,
                    0,
                    0,
                    first,
                    0.5d,
                    1f,
                    rootMotionPolicy: horizontal);
                var secondRequest = new AnimationClipRequest(
                    42,
                    0,
                    1,
                    second,
                    0.5d,
                    1f,
                    rootMotionPolicy: rotation);

                Assert.That(graph.BeginPlayback(firstRequest).Succeeded, Is.True);
                Assert.That(graph.BeginPlayback(secondRequest).Succeeded, Is.True);
                graph.Commit(new AnimationTick(0.5d, 0.5d, 1L, AnimationTimeSource.External));

                AnimationRootMotionFilter filter = graph.RootMotionFilter;
                Assert.That(filter.HasOverride, Is.True);
                Assert.That(filter.Axes, Is.EqualTo(RootMotionAxis.Horizontal | RootMotionAxis.Rotation));
                Assert.That(filter.PositionScale, Is.EqualTo(0.5f).Within(0.0001f));
                Assert.That(filter.RotationScale, Is.EqualTo(0.25f).Within(0.0001f));

                var suppressRotation = new AnimationRootMotionPolicy(
                    AnimationRootMotionMode.Suppress,
                    RootMotionAxis.Rotation);
                Assert.That(
                    graph.UpdatePlayback(new AnimationClipRequest(
                        42,
                        0,
                        1,
                        second,
                        0.5d,
                        1f,
                        rootMotionPolicy: suppressRotation)),
                    Is.EqualTo(AnimationOperationStatus.Success));
                graph.Commit(new AnimationTick(0.5d, 0.5d, 2L, AnimationTimeSource.External));

                Assert.That(graph.RootMotionFilter.Axes, Is.EqualTo(RootMotionAxis.Horizontal));
                Assert.That(
                    graph.RootMotionFilter.ApplyRotation(Quaternion.AngleAxis(90f, Vector3.up)),
                    Is.EqualTo(Quaternion.identity));
            }
            finally
            {
                graph?.Dispose();
                if (first != null) Object.DestroyImmediate(first);
                if (second != null) Object.DestroyImmediate(second);
                Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void LayerPolicyIsTheDefaultAndNormalizedRangeLimitsContribution()
        {
            var actor = new GameObject("RootMotionLayerPolicyActor");
            AnimationClip clip = null;
            AnimationRuntimeGraph graph = null;
            try
            {
                Animator animator = actor.AddComponent<Animator>();
                clip = CreateClip("LayerPolicyClip");
                var layerPolicy = new AnimationRootMotionPolicy(
                    AnimationRootMotionMode.Provide,
                    RootMotionAxis.Horizontal | RootMotionAxis.Rotation,
                    0.5f,
                    0.25f,
                    0.25f,
                    0.75f);
                graph = new AnimationRuntimeGraph(
                    animator,
                    new[]
                    {
                        new AnimationLayerDescriptor(
                            null,
                            false,
                            1f,
                            1,
                            rootMotionPolicy: layerPolicy)
                    },
                    diagnostics: null,
                    timePolicy: AnimationTimePolicy.External,
                    dispatchClipEvents: false);

                var request = new AnimationClipRequest(51, 0, 0, clip, 0.5d, 1f);
                Assert.That(graph.BeginPlayback(request).Succeeded, Is.True);
                graph.Commit(new AnimationTick(0.5d, 0.5d, 1L, AnimationTimeSource.External));
                Assert.That(graph.RootMotionFilter.HasOverride, Is.True);
                Assert.That(
                    graph.RootMotionFilter.Axes,
                    Is.EqualTo(RootMotionAxis.Horizontal | RootMotionAxis.Rotation));

                Assert.That(
                    graph.SeekPlayback(request.Key, 0.9d),
                    Is.EqualTo(AnimationOperationStatus.Success));
                graph.Commit(new AnimationTick(0.9d, 0.9d, 2L, AnimationTimeSource.External));
                Assert.That(graph.RootMotionFilter.HasOverride, Is.False);
            }
            finally
            {
                graph?.Dispose();
                if (clip != null) Object.DestroyImmediate(clip);
                Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void ProviderInfluenceUsesPlaybackAndLayerWeight()
        {
            var actor = new GameObject("RootMotionWeightedPolicyActor");
            AnimationClip fullClip = null;
            AnimationClip halfClip = null;
            AnimationRuntimeGraph graph = null;
            try
            {
                Animator animator = actor.AddComponent<Animator>();
                fullClip = CreateClip("RootMotionFullWeight");
                halfClip = CreateClip("RootMotionHalfWeight");
                var fullPolicy = new AnimationRootMotionPolicy(
                    AnimationRootMotionMode.Provide,
                    RootMotionAxis.X,
                    1f,
                    0f);
                var halfPolicy = new AnimationRootMotionPolicy(
                    AnimationRootMotionMode.Provide,
                    RootMotionAxis.X,
                    0f,
                    0f);
                graph = new AnimationRuntimeGraph(
                    animator,
                    new[]
                    {
                        new AnimationLayerDescriptor(null, false, 1f, 1, rootMotionPolicy: fullPolicy),
                        new AnimationLayerDescriptor(null, false, 0.5f, 1, rootMotionPolicy: halfPolicy)
                    },
                    diagnostics: null,
                    timePolicy: AnimationTimePolicy.External,
                    dispatchClipEvents: false);

                Assert.That(graph.BeginPlayback(
                    new AnimationClipRequest(61, 0, 0, fullClip, 0d, 1f)).Succeeded, Is.True);
                Assert.That(graph.BeginPlayback(
                    new AnimationClipRequest(62, 0, 1, halfClip, 0d, 1f)).Succeeded, Is.True);
                graph.Commit(new AnimationTick(0d, 0d, 1L, AnimationTimeSource.External));

                Assert.That(
                    graph.RootMotionFilter.PositionScale,
                    Is.EqualTo(2f / 3f).Within(0.0001f),
                    "policy scale averaging must use the effective playback and layer contribution");
            }
            finally
            {
                graph?.Dispose();
                if (fullClip != null) Object.DestroyImmediate(fullClip);
                if (halfClip != null) Object.DestroyImmediate(halfClip);
                Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void CallerOwnedTreeExposesTheSameRootMotionFilter()
        {
            PlayableGraph host = PlayableGraph.Create("RootMotionPolicyHost");
            AnimationRuntimeTree tree = null;
            AnimationClip clip = null;
            try
            {
                clip = CreateClip("TreeRootMotionPolicy");
                var policy = new AnimationRootMotionPolicy(
                    AnimationRootMotionMode.Provide,
                    RootMotionAxis.Horizontal,
                    0.5f,
                    0f);
                tree = new AnimationRuntimeTree(
                    host,
                    new[]
                    {
                        new AnimationLayerDescriptor(null, false, 1f, 1, rootMotionPolicy: policy)
                    },
                    diagnostics: null,
                    timePolicy: AnimationTimePolicy.External,
                    dispatchClipEvents: false);

                Assert.That(tree.BeginPlayback(
                    new AnimationClipRequest(71, 0, 0, clip, 0d, 1f)).Succeeded, Is.True);
                tree.Commit(new AnimationTick(0d, 0d, 1L, AnimationTimeSource.External));

                Assert.That(tree.RootMotionFilter.HasOverride, Is.True);
                Assert.That(tree.RootMotionFilter.Axes, Is.EqualTo(RootMotionAxis.Horizontal));
                Assert.That(tree.RootMotionFilter.PositionScale, Is.EqualTo(0.5f).Within(0.0001f));
            }
            finally
            {
                tree?.Dispose();
                if (clip != null) Object.DestroyImmediate(clip);
                if (host.IsValid()) host.Destroy();
            }
        }

        private static AnimationClip CreateClip(string name)
        {
            var clip = new AnimationClip { name = name };
            clip.SetCurve(
                string.Empty,
                typeof(Transform),
                "localPosition.x",
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f)));
            return clip;
        }
    }
}
