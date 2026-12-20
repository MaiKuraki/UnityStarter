using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Tests.Evidence
{
    public sealed class EvidenceRootMotionPolicyTests : EvidenceTestBase
    {
        [Test]
        public void PolicyStorageIsOptionalAndRetainedAfterStopAll()
        {
            CreateActor("RootMotionPolicyStorageActor", out Animator animator);
            AnimationClip clip = CreateClip("RootMotionPolicyStorageClip", 1f);
            var graph = new AnimationRuntimeGraph(
                animator,
                new[] { AnimationLayerDescriptor.Default },
                diagnostics: null,
                timePolicy: AnimationTimePolicy.External,
                dispatchClipEvents: false);

            try
            {
                Assert.That(GetPrivateField(graph, "_rootMotionPolicies"), Is.Null,
                    "an all-External graph must not allocate policy storage");

                Assert.That(graph.BeginPlayback(new AnimationClipRequest(
                    1,
                    0,
                    0,
                    clip,
                    0d,
                    1f)).Succeeded, Is.True);
                graph.Commit(Tick(0L, 0d));
                Assert.That(GetPrivateField(graph, "_rootMotionPolicies"), Is.Null);

                var policy = new AnimationRootMotionPolicy(
                    AnimationRootMotionMode.Provide,
                    RootMotionAxis.Horizontal,
                    0.5f,
                    0f);
                Assert.That(graph.BeginPlayback(new AnimationClipRequest(
                    2,
                    0,
                    0,
                    clip,
                    0d,
                    1f,
                    clipChannel: 1,
                    rootMotionPolicy: policy)).Succeeded, Is.True);

                var policies = (AnimationRootMotionPolicy[])GetPrivateField(graph, "_rootMotionPolicies");
                Assert.That(policies, Is.Not.Null);
                Assert.That(policies.Length, Is.EqualTo(AnimationRuntimeLimits.DefaultLayerCapacity));

                graph.StopAll();
                Assert.That(graph.RootMotionFilter.HasOverride, Is.False,
                    "stopping every playback must remove stale binding root motion immediately");
                Assert.That(GetPrivateField(graph, "_rootMotionPolicies"), Is.SameAs(policies),
                    "StopAll retains the fixed high-water policy table");

                NoteEvidence(
                    "RootMotionPolicyStorage",
                    "External-only graph kept policy storage null; first non-External request allocated one "
                    + policies.Length + "-entry table and StopAll retained it");
            }
            finally
            {
                graph.Dispose();
            }
        }
    }
}
