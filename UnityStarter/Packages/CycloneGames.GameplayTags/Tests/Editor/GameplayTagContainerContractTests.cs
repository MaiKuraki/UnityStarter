using System;
using System.Collections.Generic;
using CycloneGames.GameplayTags.Core;
using NUnit.Framework;

namespace CycloneGames.GameplayTags.Tests.Editor
{
    public sealed class GameplayTagContainerContractTests : GameplayTagContractTestFixture
    {
        [Test]
        public void Container_ForeignLargeRuntimeIndex_IsRejectedAtomically()
        {
            var donor = new GameplayTagRegistryBuilder().Build();
            var names = new List<string>(512);
            for (int i = 0; i < 512; i++)
            {
                names.Add($"Foreign{i:0000}");
            }

            donor.RegisterDynamicTags(names);
            GameplayTag foreign = donor.Request("Foreign0511");
            var target = new GameplayTagContainer();
            Exception error = null;
            try
            {
                target.AddTag(foreign);
            }
            catch (Exception exception)
            {
                error = exception;
            }

            TestContext.WriteLine(
                $"Foreign index: index={foreign.RuntimeIndex}, error={error?.GetType().Name ?? "none"}, " +
                $"explicit={target.ExplicitTagCount}, total={target.TagCount}");
            Multiple(() =>
            {
                Assert.That(error, Is.Not.Null, "An index outside the ambient registry must be rejected.");
                Assert.That(target.ExplicitTagCount, Is.Zero,
                    "A rejected AddTag must not retain an explicit insertion.");
                Assert.That(target.TagCount, Is.Zero, "A rejected AddTag must not retain an implicit insertion.");
                Assert.That(target.IsEmpty, Is.True);
            });
        }

        [Test]
        public void Hierarchy_GetChildTags_ReturnsHeldDirectChildrenInAscendingIndexOrder()
        {
            GameplayTag root = GameplayTagManager.Request(HierarchyRootName);
            GameplayTag child = GameplayTagManager.Request($"{HierarchyRootName}.Child");
            GameplayTag grand = GameplayTagManager.Request($"{HierarchyRootName}.Child.Grand");
            GameplayTagContainer container = Tags(child, grand);
            var children = new List<GameplayTag>();
            container.GetChildTags(root, children);

            CollectionAssert.AreEqual(new[] { child }, children,
                "GetChildTags returns held direct children only.");
            children.Clear();
            container.GetChildTags(child, children);
            CollectionAssert.AreEqual(new[] { grand }, children);
        }

        [Test]
        public void Container_CrossRegistrySources_AreRejectedBeforeAnyMutation()
        {
            var firstRegistry = new GameplayTagRegistryBuilder().Build();
            firstRegistry.RegisterDynamicTag("CrossRegistry.First");
            var secondRegistry = new GameplayTagRegistryBuilder().Build();
            secondRegistry.RegisterDynamicTag("CrossRegistry.Second");
            GameplayTag first = firstRegistry.Request("CrossRegistry.First");
            GameplayTag second = secondRegistry.Request("CrossRegistry.Second");
            var source = new GameplayTagContainer(secondRegistry);
            source.AddTag(second);
            var target = new GameplayTagContainer(firstRegistry);
            target.AddTag(first);
            int epoch = target.RuntimeIndexEpoch;
            int tagCount = target.TagCount;

            Assert.Throws<ArgumentException>(() => target.AddTags(source));
            Assert.Throws<ArgumentException>(() => target.RemoveTags(source));
            Assert.Throws<ArgumentException>(() => GameplayTagContainer.Copy(target, source));
            Assert.Throws<ArgumentException>(() => target.AddUnion(target, source));
            Assert.Throws<ArgumentException>(() => target.AddIntersection(target, source));

            Multiple(() =>
            {
                Assert.That(target.ExplicitTagCount, Is.EqualTo(1));
                Assert.That(target.GetExplicitTag(0), Is.EqualTo(first));
                Assert.That(target.TagCount, Is.EqualTo(tagCount));
                Assert.That(target.RuntimeIndexEpoch, Is.EqualTo(epoch));
            });
        }

        [Test]
        public void Container_AddTagsWithLateForeignIndex_DoesNotPartiallyMutate()
        {
            var donor = new GameplayTagRegistryBuilder().Build();
            var names = new List<string>(512);
            for (int i = 0; i < 512; i++)
            {
                names.Add($"LateForeign{i:0000}");
            }

            donor.RegisterDynamicTags(names);
            var source = new ExplicitTagSequence(A, donor.Request("LateForeign0511"));
            GameplayTagContainer target = Tags(B);
            int epoch = target.RuntimeIndexEpoch;

            Assert.Throws<ArgumentException>(() => target.AddTags(source));

            Multiple(() =>
            {
                Assert.That(target.ExplicitTagCount, Is.EqualTo(1));
                Assert.That(target.GetExplicitTag(0), Is.EqualTo(B));
                Assert.That(target.RuntimeIndexEpoch, Is.EqualTo(epoch));
            });
        }

        private sealed class ExplicitTagSequence : IReadOnlyGameplayTagContainer
        {
            private readonly int[] _indices;

            internal ExplicitTagSequence(params GameplayTag[] tags)
            {
                _indices = new int[tags.Length];
                for (int i = 0; i < tags.Length; i++)
                {
                    _indices[i] = tags[i].RuntimeIndex;
                }
            }

            public bool IsEmpty => _indices.Length == 0;
            public int ExplicitTagCount => _indices.Length;
            public int TagCount => _indices.Length;
            public GameplayTag GetTag(int index) => new(_indices[index]);
            public GameplayTag GetExplicitTag(int index) => new(_indices[index]);
            public GameplayTagEnumerator GetTags() => new(_indices, _indices.Length);
            public GameplayTagEnumerator GetExplicitTags() => new(_indices, _indices.Length);
            public void GetParentTags(GameplayTag tag, List<GameplayTag> parentTags) { }
            public void GetChildTags(GameplayTag tag, List<GameplayTag> childTags) { }
            public void GetExplicitParentTags(GameplayTag tag, List<GameplayTag> parentTags) { }
            public void GetExplicitChildTags(GameplayTag tag, List<GameplayTag> childTags) { }
            public bool ContainsRuntimeIndex(int runtimeIndex, bool explicitOnly)
                => Array.BinarySearch(_indices, runtimeIndex) >= 0;
            public GameplayTagEnumerator GetEnumerator() => new(_indices, _indices.Length);
            IEnumerator<GameplayTag> IEnumerable<GameplayTag>.GetEnumerator() => GetEnumerator();
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }
}
