using System;
using System.Collections.Generic;
using System.Reflection;
using CycloneGames.GameplayTags.Core;
using NUnit.Framework;

namespace CycloneGames.GameplayTags.Tests.Editor
{
    public sealed class GameplayTagCountContainerContractTests : GameplayTagContractTestFixture
    {
        [Test]
        public void CountContainer_IntOverflow_IsRejectedWithoutPartialMutation()
        {
            var counts = new GameplayTagCountContainer();
            counts.AddTag(A, int.MaxValue);
            Exception error = null;
            try
            {
                counts.AddTag(A, 1);
            }
            catch (Exception exception)
            {
                error = exception;
            }

            TestContext.WriteLine(
                $"Count overflow: error={error?.GetType().Name ?? "none"}, " +
                $"explicit={counts.GetExplicitTagCount(A)}, total={counts.GetTagCount(A)}, " +
                $"explicitTags={counts.ExplicitTagCount}");
            Multiple(() =>
            {
                Assert.That(error, Is.TypeOf<OverflowException>(),
                    "int.MaxValue + 1 must be rejected before mutation.");
                Assert.That(counts.GetExplicitTagCount(A), Is.EqualTo(int.MaxValue));
                Assert.That(counts.GetTagCount(A), Is.EqualTo(int.MaxValue));
                Assert.That(counts.ExplicitTagCount, Is.EqualTo(1));
            });
        }

        [Test]
        public void CountContainer_DrainedAndCleared_RetainsBackingArraysForInspection()
        {
            const int tagCount = 512;
            var names = new List<string>(tagCount);
            for (int i = 0; i < tagCount; i++)
            {
                names.Add($"Retained{i:0000}");
            }

            GameplayTagManager.RegisterDynamicTags(names);
            var counts = new GameplayTagCountContainer();
            for (int i = 0; i < tagCount; i++)
            {
                counts.AddTag(GameplayTagManager.Request(names[i]));
            }

            for (int i = 0; i < tagCount; i++)
            {
                counts.RemoveTag(GameplayTagManager.Request(names[i]));
            }

            int drainedExplicit = ArrayLength(counts, "m_ExplicitIndices");
            int drainedImplicit = ArrayLength(counts, "m_ImplicitIndices");
            Assert.That(counts.IsEmpty, Is.True);
            counts.Clear();
            int clearedExplicit = ArrayLength(counts, "m_ExplicitIndices");
            int clearedImplicit = ArrayLength(counts, "m_ImplicitIndices");
            TestContext.WriteLine(
                $"Retained arrays: drainedExplicit={drainedExplicit}, drainedImplicit={drainedImplicit}, " +
                $"afterClearExplicit={clearedExplicit}, afterClearImplicit={clearedImplicit}");

            Multiple(() =>
            {
                Assert.That(drainedExplicit, Is.GreaterThanOrEqualTo(tagCount));
                Assert.That(drainedImplicit, Is.GreaterThanOrEqualTo(tagCount));
                Assert.That(clearedExplicit, Is.EqualTo(drainedExplicit));
                Assert.That(clearedImplicit, Is.EqualTo(drainedImplicit));
            });
        }

        [Test]
        public void CountContainer_SharedParentOverflow_IsAtomicAndDoesNotNotifyOrAdvanceEpoch()
        {
            GameplayTag parent = GameplayTagManager.Request(HierarchyRootName);
            GameplayTag child = GameplayTagManager.Request($"{HierarchyRootName}.Child");
            GameplayTag grand = GameplayTagManager.Request($"{HierarchyRootName}.Child.Grand");
            var counts = new GameplayTagCountContainer();
            counts.AddTag(child, int.MaxValue);
            int epoch = counts.RuntimeIndexEpoch;
            int notifications = 0;
            counts.OnAnyTagCountChange += (tag, count) => notifications++;

            Assert.Throws<OverflowException>(() => counts.AddTag(grand, 1));

            Multiple(() =>
            {
                Assert.That(counts.GetTagCount(parent), Is.EqualTo(int.MaxValue));
                Assert.That(counts.GetTagCount(child), Is.EqualTo(int.MaxValue));
                Assert.That(counts.GetTagCount(grand), Is.Zero);
                Assert.That(counts.GetExplicitTagCount(grand), Is.Zero);
                Assert.That(counts.ExplicitTagCount, Is.EqualTo(1));
                Assert.That(counts.RuntimeIndexEpoch, Is.EqualTo(epoch));
                Assert.That(notifications, Is.Zero);
            });
        }

        [Test]
        public void CountContainer_NegativeRemoval_KeepsExceptionContractAndState()
        {
            var counts = new GameplayTagCountContainer();
            counts.AddTag(A, 2);
            int epoch = counts.RuntimeIndexEpoch;
            int notifications = 0;
            counts.OnAnyTagCountChange += (tag, count) => notifications++;

            Assert.Throws<InvalidOperationException>(() => counts.RemoveTag(A, int.MaxValue));

            Multiple(() =>
            {
                Assert.That(counts.GetExplicitTagCount(A), Is.EqualTo(2));
                Assert.That(counts.GetTagCount(A), Is.EqualTo(2));
                Assert.That(counts.ExplicitTagCount, Is.EqualTo(1));
                Assert.That(counts.RuntimeIndexEpoch, Is.EqualTo(epoch));
                Assert.That(notifications, Is.Zero);
            });
        }

        [Test]
        public void CountContainer_ClearAndReleaseMemory_ReleasesAllBackingArrays()
        {
            var counts = new GameplayTagCountContainer();
            counts.AddTag(A);
            Assert.That(ArrayLength(counts, "m_ExplicitIndices"), Is.GreaterThan(0));
            Assert.That(ArrayLength(counts, "m_ImplicitIndices"), Is.GreaterThan(0));
            Assert.That(ArrayLength(counts, "m_BatchIndices"), Is.GreaterThan(0));

            counts.ClearAndReleaseMemory();

            Multiple(() =>
            {
                Assert.That(counts.IsEmpty, Is.True);
                Assert.That(counts.TagCount, Is.Zero);
                Assert.That(counts.RuntimeIndexEpoch, Is.Zero);
                Assert.That(ArrayLength(counts, "m_ExplicitIndices"), Is.Zero);
                Assert.That(ArrayLength(counts, "m_ExplicitCounts"), Is.Zero);
                Assert.That(ArrayLength(counts, "m_ImplicitIndices"), Is.Zero);
                Assert.That(ArrayLength(counts, "m_ImplicitCounts"), Is.Zero);
                Assert.That(ArrayLength(counts, "m_BatchIndices"), Is.Zero);
                Assert.That(ArrayLength(counts, "m_BatchExplicitDeltas"), Is.Zero);
                Assert.That(ArrayLength(counts, "m_BatchTotalDeltas"), Is.Zero);
            });
        }

        private static int ArrayLength(GameplayTagCountContainer container, string fieldName)
        {
            FieldInfo field = typeof(GameplayTagCountContainer).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            return ((int[])field.GetValue(container)).Length;
        }
    }
}
