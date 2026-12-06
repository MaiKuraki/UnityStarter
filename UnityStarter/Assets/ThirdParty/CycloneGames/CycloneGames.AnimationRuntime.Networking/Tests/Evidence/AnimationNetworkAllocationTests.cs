using System.Collections;
using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine.TestTools;

namespace CycloneGames.AnimationRuntime.Networking.Tests.Evidence
{
    public sealed class AnimationNetworkAllocationTests
    {
        [UnityTest]
        public IEnumerator WarmCatalogCodecAndProjectionPathsAllocateZeroManagedBytes()
        {
            AnimationNetworkContentCatalog catalog = CreateCatalog();
            AnimationDefinitionId definitionId = AnimationNetworkContentCatalogBuilder.ComputeDefinitionId(
                AnimationNetworkDefinitionKind.Clip,
                "Character.Attack");
            var intent = new AnimationNetworkIntent(
                1u,
                5u,
                77UL,
                definitionId,
                100,
                0x4000,
                65536u,
                5u,
                0,
                255,
                AnimationNetworkIntentOperation.Begin,
                AnimationLoopMode.Loop,
                AnimationNetworkIntentFlags.None);
            var projection = new AnimationNetworkRoleProjection(
                catalog,
                AnimationNetworkRole.RemoteReplica);
            Assert.That(
                projection.Apply(in intent, out _),
                Is.EqualTo(AnimationNetworkProjectionStatus.Accepted));

            byte[] payload = new byte[AnimationNetworkWireCodec.IntentPayloadBytes];
            Assert.That(
                AnimationNetworkWireCodec.TryWriteIntent(in intent, payload, out _),
                Is.EqualTo(AnimationNetworkWireCodecResult.Success));

            for (int i = 0; i < 2000; i++)
            {
                catalog.TryGet(definitionId, out _);
                AnimationNetworkWireCodec.TryReadIntent(payload, out AnimationNetworkIntent decoded);
                projection.Apply(in decoded, out _);
            }

            yield return null;

            bool profilerWasEnabled = UnityEngine.Profiling.Profiler.enabled;
            UnityEngine.Profiling.Profiler.enabled = true;
            using (ProfilerRecorder recorder = ProfilerRecorder.StartNew(
                ProfilerCategory.Memory,
                "GC Allocated In Frame"))
            {
                if (!recorder.Valid)
                    Assert.Ignore("GC Allocated In Frame is unavailable on this host.");

                recorder.Reset();
                bool valid = true;
                for (int i = 0; i < 5000; i++)
                {
                    valid &= catalog.TryGet(definitionId, out AnimationNetworkContentEntry entry)
                             && entry.DefinitionId == definitionId;
                    valid &= AnimationNetworkWireCodec.TryWriteIntent(
                                 in intent,
                                 payload,
                                 out int written) ==
                             AnimationNetworkWireCodecResult.Success;
                    valid &= written == AnimationNetworkWireCodec.IntentPayloadBytes;
                    valid &= AnimationNetworkWireCodec.TryReadIntent(
                                 payload,
                                 out AnimationNetworkIntent decoded) ==
                             AnimationNetworkWireCodecResult.Success;
                    valid &= projection.Apply(
                                 in decoded,
                                 out AnimationNetworkProjectedIntent projected) ==
                             AnimationNetworkProjectionStatus.Duplicate;
                    valid &= !projected.ShouldPresent;
                }

                yield return null;
                long allocated = recorder.LastValue;
                TestContext.WriteLine(
                    "5000 warm catalog + codec + duplicate projection iterations allocated "
                    + allocated + " managed bytes.");
                Assert.That(valid, Is.True);
                Assert.That(allocated, Is.LessThan(256L),
                    "warm animation network core paths must not allocate managed memory");
            }

            UnityEngine.Profiling.Profiler.enabled = profilerWasEnabled;
        }

        private static AnimationNetworkContentCatalog CreateCatalog()
        {
            var builder = new AnimationNetworkContentCatalogBuilder(1);
            var definition = new AnimationNetworkContentDefinition
            {
                StableKey = "Character.Attack",
                Revision = "1",
                Kind = AnimationNetworkDefinitionKind.Clip,
                Layer = 0,
                Loop = AnimationLoopMode.Loop,
                SpeedQ16 = 65536u,
                RotationScaleQ16 = ushort.MaxValue,
                RootMotionEndQ16 = ushort.MaxValue
            };
            builder.Add(in definition);
            return builder.Build();
        }
    }
}
