using System;
using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CycloneGames.AnimationRuntime.Tests.Evidence
{
    public sealed class EvidenceSoftMaskLifecycleTests : EvidenceTestBase
    {
        [Test]
        public void GraphsWithoutSoftMasksCreateNoSoftMaskJobsOrNativeStorage()
        {
            CreateActor("NoSoftMaskActor", out Animator animator);
            var graph = new AnimationRuntimeGraph(animator, new[] { AnimationLayerDescriptor.Default });

            try
            {
                AnimationRuntimeStats stats = graph.GetStats();
                Assert.AreEqual(0, stats.SoftMaskLayerCount);
                Assert.AreEqual(0, stats.SoftMaskJobCount);
                Assert.AreEqual(0L, stats.SoftMaskNativeBytes);
            }
            finally
            {
                graph.Dispose();
            }
        }

        [Test]
        public void ExactSoftMaskWarmUpdatesDoNotAllocateManagedMemory()
        {
            CreateActor("SoftMaskAllocationActor", out Animator animator);
            Transform bone = CreateBone(animator.transform);
            WeightedBoneMask mask = CreateMask("Bone", 0.5f);
            AnimationClip baseClip = CreateClip("SoftMaskAllocationBase", 1f);
            AnimationClip upperClip = CreateClip("SoftMaskAllocationUpper", 1f);
            var graph = new AnimationRuntimeGraph(animator, new[]
            {
                new AnimationLayerDescriptor(null, false, 1f, 1),
                new AnimationLayerDescriptor(null, false, 1f, 1, softMask: mask)
            });

            try
            {
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    1, 0, 0, baseClip, 0d, 1f)).Succeeded);
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    2, 0, 1, upperClip, 0d, 1f)).Succeeded);
                graph.Commit(Tick(0L, 0d));

                long step = 1L;
                double time = 0d;
                Action body = () =>
                {
                    time += 0.001d;
                    graph.UpdatePlayback(new AnimationClipRequest(1, 0, 0, baseClip, time, 1f));
                    graph.UpdatePlayback(new AnimationClipRequest(2, 0, 1, upperClip, time, 1f));
                    graph.Commit(Tick(step++, time));
                };

                long delta = MeasureAllocationDeltaExact(2000, 512, body, out bool exact);
                NoteEvidence(
                    "SM1",
                    "exact soft-mask warm update+commit allocation=" + FormatBytes(delta)
                    + " measurement=" + (exact ? "exact counter" : "heap trend")
                    + " nativeBytes=" + graph.GetStats().SoftMaskNativeBytes);
                Assert.AreEqual(0L, delta);
                Assert.AreEqual(1, graph.GetStats().SoftMaskLayerCount);
                Assert.AreEqual(2, graph.GetStats().SoftMaskJobCount);
                Assert.AreEqual(1, graph.GetStats().SoftMaskActiveBoneCount);
                Assert.AreEqual(0, graph.GetStats().SoftMaskOmittedFullWeightBoneCount);
                Assert.Greater(graph.GetStats().SoftMaskNativeBytes, 0L);
            }
            finally
            {
                graph.Dispose();
                Object.DestroyImmediate(mask);
                Object.DestroyImmediate(baseClip);
                Object.DestroyImmediate(upperClip);
                Object.DestroyImmediate(bone.gameObject);
            }
        }

        [Test]
        public void DisposeReleasesSoftMaskNativeBuffers()
        {
            CreateActor("SoftMaskDisposeActor", out Animator animator);
            Transform bone = CreateBone(animator.transform);
            WeightedBoneMask mask = CreateMask("Bone", 0.5f);
            var graph = new AnimationRuntimeGraph(animator, new[]
            {
                new AnimationLayerDescriptor(null, false, 1f, 1),
                new AnimationLayerDescriptor(null, false, 1f, 1, softMask: mask)
            });

            Assert.Greater(graph.GetStats().SoftMaskNativeBytes, 0L);
            graph.Dispose();
            AnimationRuntimeStats stats = graph.GetStats();
            Assert.AreEqual(0, stats.SoftMaskLayerCount);
            Assert.AreEqual(0, stats.SoftMaskJobCount);
            Assert.AreEqual(0, stats.SoftMaskActiveBoneCount);
            Assert.AreEqual(0, stats.SoftMaskOmittedFullWeightBoneCount);
            Assert.AreEqual(0L, stats.SoftMaskNativeBytes);

            Object.DestroyImmediate(mask);
            Object.DestroyImmediate(bone.gameObject);
        }

        [Test]
        public void FullWeightBonesAreExcludedFromNativeSoftMaskStorage()
        {
            CreateActor("CompactSoftMaskActor", out Animator animator);
            Transform bone = CreateBone(animator.transform);
            var weights = new WeightedBoneMask.BoneWeight[64];
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = new WeightedBoneMask.BoneWeight("MissingFull" + i, 1f);
            }

            weights[63] = new WeightedBoneMask.BoneWeight("Bone", 0.5f);
            var mask = ScriptableObject.CreateInstance<WeightedBoneMask>();
            mask.SetWeights(weights);
            var graph = new AnimationRuntimeGraph(animator, new[]
            {
                new AnimationLayerDescriptor(null, false, 1f, 1),
                new AnimationLayerDescriptor(null, false, 1f, 1, softMask: mask)
            });

            try
            {
                AnimationRuntimeStats stats = graph.GetStats();
                NoteEvidence(
                    "SM2",
                    "authored=64 active=" + stats.SoftMaskActiveBoneCount
                    + " omittedFull=" + stats.SoftMaskOmittedFullWeightBoneCount
                    + " nativeBytes=" + stats.SoftMaskNativeBytes);
                Assert.AreEqual(1, stats.SoftMaskActiveBoneCount);
                Assert.AreEqual(63, stats.SoftMaskOmittedFullWeightBoneCount);
                Assert.AreEqual(44L, stats.SoftMaskNativeBytes);
            }
            finally
            {
                graph.Dispose();
                Object.DestroyImmediate(mask);
                Object.DestroyImmediate(bone.gameObject);
            }
        }

        [Test]
        public void MissingSoftMaskTransformMutesOnlyThatLayer()
        {
            CreateActor("MissingSoftMaskActor", out Animator animator);
            WeightedBoneMask mask = CreateMask("MissingBone", 0.5f);
            AnimationClip baseClip = CreateClip("MissingSoftMaskBase", 1f);
            AnimationClip upperClip = CreateClip("MissingSoftMaskUpper", 1f);
            var diagnostics = new CountingDiagnostics(true);
            var graph = new AnimationRuntimeGraph(
                animator,
                new[]
                {
                    new AnimationLayerDescriptor(null, false, 1f, 1),
                    new AnimationLayerDescriptor(null, false, 1f, 1, softMask: mask)
                },
                diagnostics);

            try
            {
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    1, 0, 0, baseClip, 0d, 1f)).Succeeded);
                Assert.IsTrue(graph.BeginPlayback(new AnimationClipRequest(
                    2, 0, 1, upperClip, 0d, 1f)).Succeeded);
                graph.Commit(Tick(0L, 0d));

                Assert.AreEqual(0f, graph.GetLayerWeight(1));
                Assert.AreEqual(0, graph.GetStats().SoftMaskLayerCount);
            Assert.AreEqual(0, graph.GetStats().SoftMaskActiveBoneCount);
            Assert.AreEqual(0, graph.GetStats().SoftMaskOmittedFullWeightBoneCount);
                Assert.GreaterOrEqual(diagnostics.WarningCount, 1);
            }
            finally
            {
                graph.Dispose();
                Object.DestroyImmediate(mask);
                Object.DestroyImmediate(baseClip);
                Object.DestroyImmediate(upperClip);
            }
        }

        private static Transform CreateBone(Transform root)
        {
            Transform bone = new GameObject("Bone").transform;
            bone.SetParent(root, false);
            return bone;
        }

        private static WeightedBoneMask CreateMask(string path, float weight)
        {
            var mask = ScriptableObject.CreateInstance<WeightedBoneMask>();
            mask.SetWeights(new[] { new WeightedBoneMask.BoneWeight(path, weight) });
            return mask;
        }
    }
}
