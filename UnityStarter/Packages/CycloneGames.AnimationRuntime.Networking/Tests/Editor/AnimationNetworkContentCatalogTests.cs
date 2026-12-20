using System;
using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;

namespace CycloneGames.AnimationRuntime.Networking.Tests
{
    public sealed class AnimationNetworkContentCatalogTests
    {
        [Test]
        public void RegistrationOrderDoesNotChangeIdentityOrManifest()
        {
            AnimationNetworkContentDefinition locomotion = Definition(
                "Character.Locomotion",
                "1",
                layer: 0,
                loop: AnimationLoopMode.Loop,
                speedQ16: 65536u);
            AnimationNetworkContentDefinition attack = Definition(
                "Character.Attack",
                "3",
                layer: 1,
                loop: AnimationLoopMode.Clamp,
                speedQ16: 98304u);

            var firstBuilder = new AnimationNetworkContentCatalogBuilder(2);
            AnimationDefinitionId locomotionId = firstBuilder.Add(in locomotion);
            AnimationDefinitionId attackId = firstBuilder.Add(in attack);
            AnimationNetworkContentCatalog first = firstBuilder.Build();

            var secondBuilder = new AnimationNetworkContentCatalogBuilder(2);
            AnimationDefinitionId reversedAttackId = secondBuilder.Add(in attack);
            AnimationDefinitionId reversedLocomotionId = secondBuilder.Add(in locomotion);
            AnimationNetworkContentCatalog second = secondBuilder.Build();

            Assert.That(reversedAttackId, Is.EqualTo(attackId));
            Assert.That(reversedLocomotionId, Is.EqualTo(locomotionId));
            Assert.That(second.ManifestHash, Is.EqualTo(first.ManifestHash));
            Assert.That(second.GetEntry(0).DefinitionId, Is.EqualTo(first.GetEntry(0).DefinitionId));
            Assert.That(second.GetEntry(1).DefinitionId, Is.EqualTo(first.GetEntry(1).DefinitionId));
        }

        [Test]
        public void RevisionAndCanonicalSemanticsParticipateInManifestHash()
        {
            AnimationNetworkContentDefinition baseline = Definition(
                "Character.Attack",
                "1",
                layer: 1,
                loop: AnimationLoopMode.Clamp,
                speedQ16: 65536u);
            AnimationNetworkContentDefinition revisionChanged = Definition(
                "Character.Attack",
                "2",
                layer: 1,
                loop: AnimationLoopMode.Clamp,
                speedQ16: 65536u);
            AnimationNetworkContentDefinition rootChanged = Definition(
                "Character.Attack",
                "1",
                layer: 1,
                loop: AnimationLoopMode.Clamp,
                speedQ16: 65536u,
                rootMotionMode: 2,
                rootMotionAxes: 1,
                positionScaleQ16: 32768u);

            ulong baselineHash = BuildHash(in baseline);
            Assert.That(BuildHash(in revisionChanged), Is.Not.EqualTo(baselineHash));
            Assert.That(BuildHash(in rootChanged), Is.Not.EqualTo(baselineHash));
        }

        [Test]
        public void DuplicateStableKeyAndDefinitionCollisionFailClosed()
        {
            AnimationNetworkContentDefinition definition = Definition(
                "Character.Idle",
                "1",
                layer: 0,
                loop: AnimationLoopMode.Loop,
                speedQ16: 65536u);
            var builder = new AnimationNetworkContentCatalogBuilder(2);
            builder.Add(in definition);

            Assert.Throws<InvalidOperationException>(() => builder.Add(in definition));
            Assert.Throws<ArgumentException>(() =>
            {
                AnimationNetworkContentDefinition invalid = definition;
                invalid.StableKey = string.Empty;
                builder.Add(in invalid);
            });
        }

        [Test]
        public void LookupReturnsTheSortedContiguousEntry()
        {
            AnimationNetworkContentDefinition one = Definition(
                "Character.B",
                "1",
                layer: 0,
                loop: AnimationLoopMode.Clamp,
                speedQ16: 65536u);
            AnimationNetworkContentDefinition two = Definition(
                "Character.A",
                "1",
                layer: 0,
                loop: AnimationLoopMode.Clamp,
                speedQ16: 65536u);
            var builder = new AnimationNetworkContentCatalogBuilder(2);
            AnimationDefinitionId oneId = builder.Add(in one);
            AnimationDefinitionId twoId = builder.Add(in two);
            AnimationNetworkContentCatalog catalog = builder.Build();

            Assert.That(catalog.Count, Is.EqualTo(2));
            Assert.That(catalog.GetEntry(0).DefinitionId.Value,
                Is.LessThan(catalog.GetEntry(1).DefinitionId.Value));
            Assert.That(catalog.TryGet(oneId, out AnimationNetworkContentEntry found), Is.True);
            Assert.That(found.StableKey, Is.EqualTo("Character.B"));
            Assert.That(catalog.TryGet(twoId, out found), Is.True);
            Assert.That(found.StableKey, Is.EqualTo("Character.A"));
            Assert.That(catalog.TryGet(new AnimationDefinitionId(ulong.MaxValue), out _), Is.False);
        }

        private static ulong BuildHash(in AnimationNetworkContentDefinition definition)
        {
            var builder = new AnimationNetworkContentCatalogBuilder(1);
            builder.Add(in definition);
            return builder.Build().ManifestHash;
        }

        private static AnimationNetworkContentDefinition Definition(
            string stableKey,
            string revision,
            byte layer,
            AnimationLoopMode loop,
            uint speedQ16,
            byte rootMotionMode = 0,
            byte rootMotionAxes = 0,
            uint positionScaleQ16 = 65536u)
        {
            return new AnimationNetworkContentDefinition
            {
                StableKey = stableKey,
                Revision = revision,
                Kind = AnimationNetworkDefinitionKind.Clip,
                GameplayBindingId = 0UL,
                Layer = layer,
                SectionId = 0,
                Loop = loop,
                SpeedQ16 = speedQ16,
                RootMotionMode = rootMotionMode,
                RootMotionAxes = rootMotionAxes,
                PositionScaleQ16 = positionScaleQ16,
                RotationScaleQ16 = ushort.MaxValue,
                RootMotionStartQ16 = 0,
                RootMotionEndQ16 = ushort.MaxValue
            };
        }
    }
}
