using System;
using System.Collections.Generic;
using CycloneGames.GameplayTags.Core;
using NUnit.Framework;

namespace CycloneGames.GameplayTags.Tests.Editor
{
    public sealed class GameplayTagRegistryContractTests : GameplayTagContractTestFixture
    {
        [Test]
        public void ReadOnlySnapshot_UsesSourceRegistry_ForEpochAndHierarchy()
        {
            var registry = new GameplayTagRegistryBuilder().Build();
            registry.RegisterDynamicTag("GameplayTags.Custom.Root.Child");
            registry.Reload(false);
            GameplayTag root = registry.Request("GameplayTags.Custom.Root");
            GameplayTag child = registry.Request("GameplayTags.Custom.Root.Child");
            var source = new GameplayTagContainer(registry);
            source.AddTag(child);

            var snapshot = new ReadOnlyGameplayTagContainer(source);
            var children = new List<GameplayTag>();
            snapshot.GetChildTags(root, children);

            Multiple(() =>
            {
                Assert.That(snapshot.RuntimeIndexEpoch, Is.EqualTo(registry.RuntimeIndexEpoch),
                    "The frozen view must capture the source container's registry.");
                CollectionAssert.AreEqual(new[] { child }, children,
                    "Hierarchy lookup must use the registry that supplied the indices.");
            });
        }

        [Test]
        public void Redirect_OnlyChange_ParticipatesInManifestHash()
        {
            ulong before = GameplayTagManager.ManifestHash;
            GameplayTagRedirector.AddRedirect("GameplayTags.Contract.A", "GameplayTags.Contract.B");
            ulong after = GameplayTagManager.ManifestHash;
            TestContext.WriteLine($"Redirect manifest hash: before={before:X16}, after={after:X16}");
            Assert.That(after, Is.Not.EqualTo(before),
                "Redirect-only manifest drift must be visible to network handshake participants.");
        }

        [Test]
        public void Redirect_Request_ResolvesRegisteredAlias()
        {
            GameplayTagRedirector.AddRedirect("GameplayTags.Contract.A", "GameplayTags.Contract.B");
            Assert.That(
                GameplayTagManager.Request("GameplayTags.Contract.A", logWarningIfNotFound: false).RuntimeIndex,
                Is.EqualTo(B.RuntimeIndex));
        }

        [Test]
        public void Registries_SameNamesDifferentIndexHistory_ShareStableIdentityNotRuntimeIndex()
        {
            var first = new GameplayTagRegistryBuilder().Build();
            first.RegisterDynamicTags(new[] { "GameplayTags.Contract.SharedA", "GameplayTags.Contract.SharedB" });
            var second = new GameplayTagRegistryBuilder().Build();
            second.RegisterDynamicTag("GameplayTags.Contract.SharedB");
            _ = second.Snapshot;
            second.RegisterDynamicTag("GameplayTags.Contract.SharedA");
            _ = second.Snapshot;

            GameplayTag firstA = first.Request("GameplayTags.Contract.SharedA");
            GameplayTag secondA = second.Request("GameplayTags.Contract.SharedA");
            ulong stableA = first.Snapshot.GetStableId(firstA.RuntimeIndex);
            Multiple(() =>
            {
                Assert.That(first.ManifestHash, Is.EqualTo(second.ManifestHash));
                Assert.That(secondA.RuntimeIndex, Is.Not.EqualTo(firstA.RuntimeIndex),
                    "Different registration histories may assign different indices.");
                Assert.That(second.TryGetByStableId(stableA, out GameplayTag resolved), Is.True);
                Assert.That(second.GetName(resolved), Is.EqualTo("GameplayTags.Contract.SharedA"));
            });
        }

        [Test]
        public void Registry_InfiniteDuplicateDynamicInput_StopsAtAttemptBudgetWithoutChangingSnapshot()
        {
            int attemptBudget = GameplayTagRegistrationContext.DefaultMaxRegistrationAttemptCount;
            var registry = new GameplayTagRegistryBuilder().Build();
            registry.RegisterDynamicTag("InputBaseline");
            _ = registry.Snapshot;
            int generation = registry.Generation;
            int epoch = registry.RuntimeIndexEpoch;
            ulong manifest = registry.ManifestHash;
            int yielded = 0;
            int guard = attemptBudget + 10;

            IEnumerable<string> InfiniteDuplicate()
            {
                while (true)
                {
                    yielded++;
                    if (yielded > guard)
                    {
                        throw new InputGuardException("The dynamic input did not stop at the attempt budget.");
                    }

                    yield return "RepeatedInput";
                }
            }

            Exception error = null;
            try
            {
                registry.RegisterDynamicTags(InfiniteDuplicate());
            }
            catch (Exception exception)
            {
                error = exception;
            }

            TestContext.WriteLine(
                $"Duplicate dynamic input: budget={attemptBudget}, yielded={yielded}, " +
                $"error={error?.GetType().Name ?? "none"}");
            Assert.That(registry.Generation, Is.EqualTo(generation));
            Assert.That(registry.RuntimeIndexEpoch, Is.EqualTo(epoch));
            Assert.That(registry.ManifestHash, Is.EqualTo(manifest));
            Assert.That(registry.TagCount, Is.EqualTo(1));
            Assert.That(error, Is.TypeOf<InvalidOperationException>());
            Assert.That(error, Is.Not.TypeOf<InputGuardException>(),
                "Reaching the guard proves the enumerable was materialized without an early budget stop.");
            Assert.That(yielded, Is.LessThanOrEqualTo(attemptBudget + 1));
        }

        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(100)]
        public void Registry_UniqueDynamicInputLimit_StopsAtFirstOverflowWithoutChangingSnapshot(int inputCount)
        {
            var registry = new GameplayTagRegistryBuilder()
                .SetMaxRegisteredTagCount(4)
                .Build();
            registry.RegisterDynamicTag("InputBaseline");
            _ = registry.Snapshot;
            int generation = registry.Generation;
            int epoch = registry.RuntimeIndexEpoch;
            ulong manifest = registry.ManifestHash;
            int yielded = 0;

            IEnumerable<string> FiniteUniqueInput()
            {
                for (int i = 0; i < inputCount; i++)
                {
                    yielded++;
                    yield return $"Dynamic{i:0000}";
                }
            }

            Exception error = null;
            try
            {
                registry.RegisterDynamicTags(FiniteUniqueInput());
            }
            catch (Exception exception)
            {
                error = exception;
            }

            TestContext.WriteLine(
                $"Unique dynamic input: input={inputCount}, yielded={yielded}, " +
                $"error={error?.GetType().Name ?? "none"}, tags={registry.TagCount}");
            if (inputCount <= 3)
            {
                Assert.That(error, Is.Null);
                Assert.That(yielded, Is.EqualTo(inputCount));
                Assert.That(registry.TagCount, Is.EqualTo(1 + inputCount));
                return;
            }

            Assert.That(registry.Generation, Is.EqualTo(generation));
            Assert.That(registry.RuntimeIndexEpoch, Is.EqualTo(epoch));
            Assert.That(registry.ManifestHash, Is.EqualTo(manifest));
            Assert.That(registry.TagCount, Is.EqualTo(1));
            Assert.That(error, Is.TypeOf<InvalidOperationException>());
            Assert.That(yielded, Is.EqualTo(4),
                "With one baseline tag and a cap of four, enumeration must stop on the fourth new candidate.");
        }

        [Test]
        public void DiQueryAndSnapshot_RemainBoundToOwningRegistryAcrossAmbientReload()
        {
            var registry = new GameplayTagRegistryBuilder().Build();
            registry.RegisterDynamicTag("GameplayTags.Custom.Query.Root.Child");
            GameplayTag child = registry.Request("GameplayTags.Custom.Query.Root.Child");
            var required = new GameplayTagContainer(registry);
            required.AddTag(child);
            var subject = new GameplayTagContainer(registry);
            subject.AddTag(child);
            var query = new GameplayTagQuery
            {
                RootExpression = GameplayTagQueryExpression.MatchAll(required)
            };
            var snapshot = new ReadOnlyGameplayTagContainer(subject);
            Assert.That(query.Matches(subject), Is.True);

            GameplayTagManager.Reload(false);

            Multiple(() =>
            {
                Assert.That(query.Matches(subject), Is.True);
                Assert.That(snapshot.IsCompatibleWithCurrentRegistry, Is.True);
                Assert.That(snapshot.RuntimeIndexEpoch, Is.EqualTo(registry.RuntimeIndexEpoch));
            });

            registry.Reload(false);
            Assert.That(snapshot.IsCompatibleWithCurrentRegistry, Is.False);
        }

        private sealed class InputGuardException : Exception
        {
            internal InputGuardException(string message) : base(message) { }
        }
    }
}
