using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace CycloneGames.AnimationRuntime.Tests
{
    public sealed class AnimationSoftMaskPlayModeTests : LoggedTestBase
    {
        private GameObject _root;
        private Transform _bone;
        private Animator _animator;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("SoftMaskActor");
            _animator = _root.AddComponent<Animator>();
            _animator.fireEvents = false;
            _bone = new GameObject("Bone").transform;
            _bone.SetParent(_root.transform, false);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }
        }

        [Test]
        public void OverrideMaskBlendsEachBoneTowardTheLowerStackPose()
        {
            WeightedBoneMask mask = CreateMask(
                null,
                new WeightedBoneMask.BoneWeight("Bone", 0.5f));
            AnimationClip baseClip = CreateConstantClip("SoftMaskBase", 2f);
            AnimationClip upperClip = CreateConstantClip("SoftMaskUpper", 8f);
            var graph = CreateTwoLayerGraph(false, mask);

            try
            {
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    1, 0, 0, baseClip, 0d, 1f)).Succeeded);
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    2, 0, 1, upperClip, 0d, 1f)).Succeeded);
                graph.Commit(Tick());

                Assert.AreEqual(5f, _bone.localPosition.x, 0.03f);
                Assert.AreEqual(1, graph.GetStats().SoftMaskLayerCount);
                Assert.GreaterOrEqual(graph.GetStats().SoftMaskJobCount, 2);
                Assert.Greater(graph.GetStats().SoftMaskNativeBytes, 0L);
            }
            finally
            {
                graph.Dispose();
                Object.DestroyImmediate(baseClip);
                Object.DestroyImmediate(upperClip);
                Object.DestroyImmediate(mask);
            }
        }

        [Test]
        public void AdditiveMaskScalesTheContributionFromIdentity()
        {
            WeightedBoneMask mask = CreateMask(
                null,
                new WeightedBoneMask.BoneWeight("Bone", 0.5f));
            AnimationClip baseClip = CreateConstantClip("AdditiveBase", 2f);
            AnimationClip additiveClip = CreateAdditiveClip("AdditivePose");
            var graph = CreateTwoLayerGraph(true, mask);

            try
            {
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    1, 0, 0, baseClip, 0d, 1f)).Succeeded);
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    2, 0, 1, additiveClip, 0.5d, 1f)).Succeeded);
                graph.Commit(Tick());

                Assert.AreEqual(2.5f, _bone.localPosition.x, 0.05f);
            }
            finally
            {
                graph.Dispose();
                Object.DestroyImmediate(baseClip);
                Object.DestroyImmediate(additiveClip);
                Object.DestroyImmediate(mask);
            }
        }

        [Test]
        public void BinaryMaskWithCoarseAvatarMaskSkipsTheExactJobPath()
        {
            AvatarMask coarse = CreateCoarseMask();
            WeightedBoneMask mask = CreateMask(
                coarse,
                new WeightedBoneMask.BoneWeight("Bone", 1f));
            AnimationClip baseClip = CreateConstantClip("CoarseBase", 2f);
            AnimationClip upperClip = CreateConstantClip("CoarseUpper", 8f);
            var graph = CreateTwoLayerGraph(false, mask);

            try
            {
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    1, 0, 0, baseClip, 0d, 1f)).Succeeded);
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    2, 0, 1, upperClip, 0d, 1f)).Succeeded);
                graph.Commit(Tick());

                Assert.AreEqual(8f, _bone.localPosition.x, 0.03f);
                Assert.AreEqual(0, graph.GetStats().SoftMaskLayerCount);
                Assert.AreEqual(0, graph.GetStats().SoftMaskJobCount);
                Assert.AreEqual(0L, graph.GetStats().SoftMaskNativeBytes);
                Assert.AreEqual(1, graph.GetStats().SoftMaskOmittedFullWeightBoneCount);
            }
            finally
            {
                graph.Dispose();
                Object.DestroyImmediate(baseClip);
                Object.DestroyImmediate(upperClip);
                Object.DestroyImmediate(mask);
                Object.DestroyImmediate(coarse);
            }
        }

        [Test]
        public void CallerOwnedTreeSupportsExactMasksAndKeepsTheHostGraphAlive()
        {
            PlayableGraph host = PlayableGraph.Create("SoftMaskHostGraph");
            host.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            WeightedBoneMask mask = CreateMask(
                null,
                new WeightedBoneMask.BoneWeight("Bone", 0.5f));
            AnimationClip baseClip = CreateConstantClip("HostSoftMaskBase", 2f);
            AnimationClip upperClip = CreateConstantClip("HostSoftMaskUpper", 8f);
            var tree = new AnimationRuntimeTree(
                host,
                new[]
                {
                    new AnimationLayerDescriptor(null, false, 1f, 1),
                    new AnimationLayerDescriptor(null, false, 1f, 1, softMask: mask)
                },
                animator: _animator);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(host, "HostSoftMask", _animator);
            output.SetSourcePlayable(tree.RootPlayable);

            try
            {
                Assert.IsTrue(tree.BeginPlayback(new AnimationClipRequest(
                    1, 0, 0, baseClip, 0d, 1f)).Succeeded);
                Assert.IsTrue(tree.BeginPlayback(new AnimationClipRequest(
                    2, 0, 1, upperClip, 0d, 1f)).Succeeded);
                tree.Commit(Tick());
                host.Evaluate(0f);

                Assert.AreEqual(5f, _bone.localPosition.x, 0.03f);
                tree.Dispose();
                Assert.IsTrue(host.IsValid());
            }
            finally
            {
                tree.Dispose();
                if (host.IsValid())
                {
                    host.Destroy();
                }

                Object.DestroyImmediate(mask);
                Object.DestroyImmediate(baseClip);
                Object.DestroyImmediate(upperClip);
            }
        }

        [Test]
        public void CoarseQualityUsesTheCoarseMaskForFractionalAuthoringData()
        {
            AvatarMask coarse = CreateCoarseMask();
            WeightedBoneMask mask = CreateMask(
                coarse,
                new WeightedBoneMask.BoneWeight("Bone", 0.5f));
            AnimationClip baseClip = CreateConstantClip("CoarseQualityBase", 2f);
            AnimationClip upperClip = CreateConstantClip("CoarseQualityUpper", 8f);
            var graph = new AnimationRuntimeGraph(_animator, new[]
            {
                new AnimationLayerDescriptor(null, false, 1f, 1),
                new AnimationLayerDescriptor(
                    null,
                    false,
                    1f,
                    1,
                    softMask: mask,
                    softMaskQuality: AnimationSoftMaskQuality.Coarse)
            });

            try
            {
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    1, 0, 0, baseClip, 0d, 1f)).Succeeded);
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    2, 0, 1, upperClip, 0d, 1f)).Succeeded);
                graph.Commit(Tick());

                Assert.AreEqual(8f, _bone.localPosition.x, 0.03f);
                Assert.AreEqual(0, graph.GetStats().SoftMaskJobCount);
                Assert.AreEqual(0L, graph.GetStats().SoftMaskNativeBytes);
            }
            finally
            {
                graph.Dispose();
                Object.DestroyImmediate(baseClip);
                Object.DestroyImmediate(upperClip);
                Object.DestroyImmediate(mask);
                Object.DestroyImmediate(coarse);
            }
        }

        [Test]
        public void FullWeightEntriesDoNotEnterTheExactJob()
        {
            var weights = new WeightedBoneMask.BoneWeight[64];
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = new WeightedBoneMask.BoneWeight("MissingFull" + i, 1f);
            }

            weights[63] = new WeightedBoneMask.BoneWeight("Bone", 0.5f);
            WeightedBoneMask mask = CreateMask(null, weights);
            AnimationClip baseClip = CreateConstantClip("CompactBase", 2f);
            AnimationClip upperClip = CreateConstantClip("CompactUpper", 8f);
            var graph = CreateTwoLayerGraph(false, mask);

            try
            {
                AnimationRuntimeStats stats = graph.GetStats();
                Assert.AreEqual(1, stats.SoftMaskActiveBoneCount);
                Assert.AreEqual(63, stats.SoftMaskOmittedFullWeightBoneCount);

                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    1, 0, 0, baseClip, 0d, 1f)).Succeeded);
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    2, 0, 1, upperClip, 0d, 1f)).Succeeded);
                graph.Commit(Tick());

                Assert.AreEqual(5f, _bone.localPosition.x, 0.03f);
                Assert.AreEqual(1, graph.GetStats().SoftMaskActiveBoneCount);
                Assert.AreEqual(63, graph.GetStats().SoftMaskOmittedFullWeightBoneCount);
            }
            finally
            {
                graph.Dispose();
                Object.DestroyImmediate(baseClip);
                Object.DestroyImmediate(upperClip);
                Object.DestroyImmediate(mask);
            }
        }

        [Test]
        public void AllFullMaskWithoutCoarseDataSkipsExactJobs()
        {
            WeightedBoneMask mask = CreateMask(
                null,
                new WeightedBoneMask.BoneWeight("Bone", 1f));
            AnimationClip baseClip = CreateConstantClip("AllFullBase", 2f);
            AnimationClip upperClip = CreateConstantClip("AllFullUpper", 8f);
            var graph = CreateTwoLayerGraph(false, mask);

            try
            {
                Assert.AreEqual(0, graph.GetStats().SoftMaskJobCount);
                Assert.AreEqual(0L, graph.GetStats().SoftMaskNativeBytes);
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    1, 0, 0, baseClip, 0d, 1f)).Succeeded);
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    2, 0, 1, upperClip, 0d, 1f)).Succeeded);
                graph.Commit(Tick());

                Assert.AreEqual(8f, _bone.localPosition.x, 0.03f);
            }
            finally
            {
                graph.Dispose();
                Object.DestroyImmediate(baseClip);
                Object.DestroyImmediate(upperClip);
                Object.DestroyImmediate(mask);
            }
        }

        [Test]
        public void BinaryGenericMaskWithoutCoarseDataUsesAGeneratedNativeMask()
        {
            WeightedBoneMask mask = CreateMask(
                null,
                new WeightedBoneMask.BoneWeight("Bone", 1f),
                new WeightedBoneMask.BoneWeight("Other", 0f));
            AnimationClip baseClip = CreateConstantClip("GeneratedMaskBase", 2f);
            AnimationClip upperClip = CreateConstantClip("GeneratedMaskUpper", 8f);
            var graph = CreateTwoLayerGraph(false, mask);

            try
            {
                Assert.AreEqual(0, graph.GetStats().SoftMaskJobCount);
                Assert.AreEqual(0L, graph.GetStats().SoftMaskNativeBytes);
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    1, 0, 0, baseClip, 0d, 1f)).Succeeded);
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    2, 0, 1, upperClip, 0d, 1f)).Succeeded);
                graph.Commit(Tick());

                Assert.AreEqual(8f, _bone.localPosition.x, 0.03f);
            }
            finally
            {
                graph.Dispose();
                Object.DestroyImmediate(baseClip);
                Object.DestroyImmediate(upperClip);
                Object.DestroyImmediate(mask);
            }
        }

        [Test]
        public void MissingFullTransformMutesAGeneratedNativeMask()
        {
            WeightedBoneMask mask = CreateMask(
                null,
                new WeightedBoneMask.BoneWeight("MissingBone", 1f),
                new WeightedBoneMask.BoneWeight("Bone", 0f));
            AnimationClip baseClip = CreateConstantClip("GeneratedMissingBase", 2f);
            AnimationClip upperClip = CreateConstantClip("GeneratedMissingUpper", 8f);
            var graph = CreateTwoLayerGraph(false, mask);

            try
            {
                Assert.AreEqual(0f, graph.GetLayerWeight(1));
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    1, 0, 0, baseClip, 0d, 1f)).Succeeded);
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    2, 0, 1, upperClip, 0d, 1f)).Succeeded);
                graph.Commit(Tick());

                Assert.AreEqual(2f, _bone.localPosition.x, 0.03f);
            }
            finally
            {
                graph.Dispose();
                Object.DestroyImmediate(baseClip);
                Object.DestroyImmediate(upperClip);
                Object.DestroyImmediate(mask);
            }
        }

        [Test]
        public void AllZeroGenericMaskUsesAGeneratedEmptyNativeMask()
        {
            WeightedBoneMask mask = CreateMask(
                null,
                new WeightedBoneMask.BoneWeight("Bone", 0f));
            AnimationClip baseClip = CreateConstantClip("AllZeroBase", 2f);
            AnimationClip upperClip = CreateConstantClip("AllZeroUpper", 8f);
            var graph = CreateTwoLayerGraph(false, mask);

            try
            {
                Assert.AreEqual(0, graph.GetStats().SoftMaskJobCount);
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    1, 0, 0, baseClip, 0d, 1f)).Succeeded);
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    2, 0, 1, upperClip, 0d, 1f)).Succeeded);
                graph.Commit(Tick());

                Assert.AreEqual(2f, _bone.localPosition.x, 0.03f);
            }
            finally
            {
                graph.Dispose();
                Object.DestroyImmediate(baseClip);
                Object.DestroyImmediate(upperClip);
                Object.DestroyImmediate(mask);
            }
        }

        [Test]
        public void BaseLayerSoftMaskIsMutedWithoutChangingTheBasePose()
        {
            WeightedBoneMask mask = CreateMask(
                null,
                new WeightedBoneMask.BoneWeight("Bone", 0.5f));
            AnimationClip baseClip = CreateConstantClip("MutedBaseSoftMask", 2f);
            var graph = new AnimationRuntimeGraph(_animator, new[]
            {
                new AnimationLayerDescriptor(null, false, 1f, 1, softMask: mask)
            });

            try
            {
                Assert.AreEqual(0f, graph.GetLayerWeight(0));
                Assert.AreEqual(0, graph.GetStats().SoftMaskLayerCount);
                Assert.AreEqual(0, graph.GetStats().SoftMaskOmittedFullWeightBoneCount);
            }
            finally
            {
                graph.Dispose();
                Object.DestroyImmediate(mask);
                Object.DestroyImmediate(baseClip);
            }
        }

        private AnimationRuntimeGraph CreateTwoLayerGraph(bool additive, WeightedBoneMask mask)
        {
            return new AnimationRuntimeGraph(_animator, new[]
            {
                new AnimationLayerDescriptor(null, false, 1f, 1),
                new AnimationLayerDescriptor(null, additive, 1f, 1, softMask: mask)
            });
        }

        private AvatarMask CreateCoarseMask()
        {
            var mask = new AvatarMask();
            mask.AddTransformPath(_bone, true);
            return mask;
        }

        private static WeightedBoneMask CreateMask(
            AvatarMask coarseMask,
            params WeightedBoneMask.BoneWeight[] weights)
        {
            var mask = ScriptableObject.CreateInstance<WeightedBoneMask>();
            mask.SetCoarseMask(coarseMask);
            mask.SetWeights(weights);
            return mask;
        }

        private static AnimationClip CreateConstantClip(string name, float value)
        {
            var clip = new AnimationClip { name = name };
            clip.SetCurve(
                "Bone",
                typeof(Transform),
                "localPosition.x",
                new AnimationCurve(
                    new Keyframe(0f, value, 0f, 0f),
                    new Keyframe(1f, value, 0f, 0f)));
            return clip;
        }

        private static AnimationClip CreateAdditiveClip(string name)
        {
            var clip = new AnimationClip { name = name };
            clip.SetCurve(
                "Bone",
                typeof(Transform),
                "localPosition.x",
                new AnimationCurve(
                    new Keyframe(0f, 0f, 0f, 2f),
                    new Keyframe(1f, 2f, 2f, 0f)));
            return clip;
        }

        private static AnimationTick Tick()
        {
            return new AnimationTick(0d, 0L, AnimationTimeSource.Update);
        }
    }
}
