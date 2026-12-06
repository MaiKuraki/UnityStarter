using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;

namespace CycloneGames.AnimationRuntime.Networking.Tests
{
    public sealed class AnimationNetworkRoleProjectionTests
    {
        private static readonly AnimationNetworkContentCatalog Catalog = CreateCatalog();
        private static readonly AnimationDefinitionId DefinitionId =
            AnimationNetworkContentCatalogBuilder.ComputeDefinitionId(
                AnimationNetworkDefinitionKind.Clip,
                "Character.Attack");

        [Test]
        public void RemoteReplicaDisablesRootMotionAndGameplayEvents()
        {
            var projection = new AnimationNetworkRoleProjection(
                Catalog,
                AnimationNetworkRole.RemoteReplica);
            AnimationNetworkIntent intent = Intent(1u, 1u, AnimationNetworkIntentOperation.Begin);

            AnimationNetworkProjectionStatus status =
                projection.Apply(in intent, out AnimationNetworkProjectedIntent result);

            Assert.That(status, Is.EqualTo(AnimationNetworkProjectionStatus.Accepted));
            Assert.That(result.ShouldPresent, Is.True);
            Assert.That(result.AllowRootMotion, Is.False);
            Assert.That(result.DispatchEvents, Is.False);
            Assert.That(result.IsActive, Is.True);
        }

        [Test]
        public void PredictedOwnerAllowsRootMotionButSuppressesGameplayEvents()
        {
            var projection = new AnimationNetworkRoleProjection(
                Catalog,
                AnimationNetworkRole.OwnerPredicted);
            AnimationNetworkIntent intent = Intent(
                1u,
                1u,
                AnimationNetworkIntentOperation.Begin,
                AnimationNetworkIntentFlags.Predicted);

            Assert.That(
                projection.Apply(in intent, out AnimationNetworkProjectedIntent result),
                Is.EqualTo(AnimationNetworkProjectionStatus.Accepted));
            Assert.That(result.IsPredicted, Is.True);
            Assert.That(result.AllowRootMotion, Is.True);
            Assert.That(result.DispatchEvents, Is.False);
        }

        [Test]
        public void DuplicateIsIdempotentAndConflictingGenerationFailsClosed()
        {
            var projection = new AnimationNetworkRoleProjection(
                Catalog,
                AnimationNetworkRole.Authority);
            AnimationNetworkIntent first = Intent(7u, 10u, AnimationNetworkIntentOperation.Begin);
            Assert.That(
                projection.Apply(in first, out AnimationNetworkProjectedIntent accepted),
                Is.EqualTo(AnimationNetworkProjectionStatus.Accepted));

            Assert.That(
                projection.Apply(in first, out AnimationNetworkProjectedIntent duplicate),
                Is.EqualTo(AnimationNetworkProjectionStatus.Duplicate));
            Assert.That(duplicate.ShouldPresent, Is.False);
            Assert.That(projection.CurrentGeneration, Is.EqualTo(10u));

            AnimationNetworkIntent conflict = first;
            conflict = new AnimationNetworkIntent(
                conflict.StreamEpoch,
                conflict.IntentGeneration,
                conflict.EntityId,
                conflict.DefinitionId,
                conflict.AuthoritativeStartTick + 1,
                conflict.StartTickFractionQ16,
                conflict.SpeedQ16,
                conflict.SourceCommandId,
                conflict.SectionId,
                conflict.WeightQ8,
                conflict.Operation,
                conflict.Loop,
                conflict.Flags);
            Assert.That(
                projection.Apply(in conflict, out _),
                Is.EqualTo(AnimationNetworkProjectionStatus.GenerationConflict));
            Assert.That(projection.CurrentIntent, Is.EqualTo(first));
            Assert.That(accepted.IsActive, Is.True);
        }

        [Test]
        public void OlderGenerationAndStaleEpochAreIgnoredWithoutMutation()
        {
            var projection = new AnimationNetworkRoleProjection(
                Catalog,
                AnimationNetworkRole.RemoteReplica);
            AnimationNetworkIntent newer = Intent(9u, 20u, AnimationNetworkIntentOperation.Begin);
            Assert.That(
                projection.Apply(in newer, out _),
                Is.EqualTo(AnimationNetworkProjectionStatus.Accepted));

            AnimationNetworkIntent older = Intent(9u, 19u, AnimationNetworkIntentOperation.Begin);
            Assert.That(
                projection.Apply(in older, out _),
                Is.EqualTo(AnimationNetworkProjectionStatus.OutOfOrder));
            Assert.That(projection.CurrentIntent, Is.EqualTo(newer));

            projection.ResetEpoch(10u);
            Assert.That(
                projection.Apply(in newer, out _),
                Is.EqualTo(AnimationNetworkProjectionStatus.StaleEpoch));
            Assert.That(projection.CurrentEpoch, Is.EqualTo(10u));
            Assert.That(projection.IsActive, Is.False);
        }

        [Test]
        public void UnknownDefinitionFailsClosed()
        {
            var projection = new AnimationNetworkRoleProjection(
                Catalog,
                AnimationNetworkRole.RemoteReplica);
            AnimationNetworkIntent unknown = Intent(1u, 1u, AnimationNetworkIntentOperation.Begin);
            unknown = new AnimationNetworkIntent(
                unknown.StreamEpoch,
                unknown.IntentGeneration,
                unknown.EntityId,
                new AnimationDefinitionId(ulong.MaxValue),
                unknown.AuthoritativeStartTick,
                unknown.StartTickFractionQ16,
                unknown.SpeedQ16,
                unknown.SourceCommandId,
                unknown.SectionId,
                unknown.WeightQ8,
                unknown.Operation,
                unknown.Loop,
                unknown.Flags);

            Assert.That(
                projection.Apply(in unknown, out _),
                Is.EqualTo(AnimationNetworkProjectionStatus.UnknownDefinition));
            Assert.That(projection.IsActive, Is.False);
        }

        [Test]
        public void DedicatedServerAndResyncDoNotPresentOrReplayEvents()
        {
            var dedicated = new AnimationNetworkRoleProjection(
                Catalog,
                AnimationNetworkRole.DedicatedServer);
            AnimationNetworkIntent begin = Intent(1u, 1u, AnimationNetworkIntentOperation.Begin);
            Assert.That(
                dedicated.Apply(in begin, out AnimationNetworkProjectedIntent serverProjection),
                Is.EqualTo(AnimationNetworkProjectionStatus.Accepted));
            Assert.That(serverProjection.ShouldPresent, Is.False);

            var replica = new AnimationNetworkRoleProjection(
                Catalog,
                AnimationNetworkRole.RemoteReplica);
            AnimationNetworkIntent resync = Intent(
                1u,
                2u,
                AnimationNetworkIntentOperation.Resync,
                AnimationNetworkIntentFlags.Resynchronization);
            Assert.That(
                replica.Apply(in resync, out AnimationNetworkProjectedIntent resyncProjection),
                Is.EqualTo(AnimationNetworkProjectionStatus.Accepted));
            Assert.That(resyncProjection.ShouldPresent, Is.True);
            Assert.That(resyncProjection.DispatchEvents, Is.False);
            Assert.That(resyncProjection.AllowRootMotion, Is.False);
        }

        private static AnimationNetworkIntent Intent(
            uint epoch,
            uint generation,
            AnimationNetworkIntentOperation operation,
            AnimationNetworkIntentFlags flags = AnimationNetworkIntentFlags.None)
        {
            bool stop = operation == AnimationNetworkIntentOperation.Stop;
            return new AnimationNetworkIntent(
                epoch,
                generation,
                123UL,
                stop ? default : DefinitionId,
                50,
                0,
                stop ? 0u : 65536u,
                generation,
                0,
                stop ? (byte)0 : (byte)255,
                operation,
                AnimationLoopMode.Clamp,
                flags);
        }

        private static AnimationNetworkContentCatalog CreateCatalog()
        {
            var builder = new AnimationNetworkContentCatalogBuilder(1);
            var definition = new AnimationNetworkContentDefinition
            {
                StableKey = "Character.Attack",
                Revision = "1",
                Kind = AnimationNetworkDefinitionKind.Clip,
                Layer = 1,
                Loop = AnimationLoopMode.Clamp,
                SpeedQ16 = 65536u,
                RotationScaleQ16 = ushort.MaxValue,
                RootMotionEndQ16 = ushort.MaxValue
            };
            builder.Add(in definition);
            return builder.Build();
        }
    }
}
